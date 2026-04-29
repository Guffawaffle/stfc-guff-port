#!/usr/bin/env node
//
// SmarterGPT Community Mod (`scmod`) — AXF provider script.
//
// Linux/WSL Node.js entry point invoked by the `scmod` AXF family. Always
// emits a single-line JSON envelope on stdout:
//
//   { ok, command, timestamp, durationMs, data, error?, hints? }
//
// Modeled on /srv/stfc-mod/scripts/axf/stfc-provider.mjs (the C++ Community
// Patch lineage's provider). Differences:
//
//   * Build toolchain is dotnet, not xmake. We invoke Windows `dotnet.exe`
//     directly via PowerShell against a Windows-side rsync mirror of this
//     repo (avoids slow restores over UNC `\\wsl.localhost\...`).
//   * Plugin output is `SmarterGPT.CommunityMod.dll` deployed under
//     `BepInEx/plugins/SmarterGPT.CommunityMod/`, alongside non-BepInEx
//     transitive deps (Tomlyn).
//   * Game stop/start uses the same `prime.exe` PowerShell pattern as the
//     C++ provider's `Stop-AxGameProcess` / `Start-AxGameProcess`.
//
// All paths are env-overridable; defaults match the maintainer's WSL layout.

import { spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import {
    copyFileSync,
    existsSync,
    mkdirSync,
    openSync,
    readSync,
    closeSync,
    readFileSync,
    readdirSync,
    statSync
} from "node:fs";
import { dirname, join, resolve } from "node:path";
import { performance } from "node:perf_hooks";
import { fileURLToPath } from "node:url";

const PROVIDER_VERSION = "0.1.0";
const REPO_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), "../..");

const DEFAULT_GAME_ROOT = "/mnt/c/games/Star Trek Fleet Command/default/game";
const GAME_ROOT = process.env.SCMOD_GAME_ROOT || DEFAULT_GAME_ROOT;

const DEFAULT_WINDOWS_BUILD_ROOT = "/mnt/d/dev/stfc-guff-port-interop";
const WINDOWS_BUILD_ROOT =
    process.env.SCMOD_WINDOWS_BUILD_ROOT || DEFAULT_WINDOWS_BUILD_ROOT;

const DEFAULT_DUMP_CS_CANDIDATES = [
    process.env.SCMOD_DUMP_CS,
    join(REPO_ROOT, "tools", "il2cpp-dump", "dump.cs"),
    "/mnt/d/dev/stfc-mod/tools/il2cpp-dump/dump.cs",
    "/mnt/d/dev/stfc-mod/tools/Il2CppDumper/dump.cs"
].filter(Boolean);

const PLUGIN_ASSEMBLY = "SmarterGPT.CommunityMod";
const CSPROJ_RELATIVE = "src/SmarterGPT.CommunityMod.csproj";
const BUILD_CONFIG = process.env.SCMOD_BUILD_CONFIG || "Release";
const TARGET_FRAMEWORK = "net6.0";
const NATIVE_PROXY_DLL_NAME = "version.dll";

// Within the build mirror, this is the build output folder.
const BUILD_OUTPUT_RELATIVE = `src/bin/${BUILD_CONFIG}/${TARGET_FRAMEWORK}`;
const BUILD_DLL_NAME = `${PLUGIN_ASSEMBLY}.dll`;

// BepInEx-provided assemblies that must NOT be copied into the plugin
// folder (BepInEx supplies its own copies; double-loading these breaks the
// runtime). Tomlyn (and anything else unique to us) ships as-is.
const BEPINEX_PROVIDED_PREFIXES = [
    "BepInEx.",
    "Il2CppInterop.",
    "0Harmony",
    "HarmonyXInterop",
    "Mono.Cecil",
    "MonoMod.",
    "AsmResolver.",
    "AssetRipper.",
    "Iced",
    "Microsoft.Extensions.",
    "Microsoft.Bcl.",
    "Mono.Posix",
    "Newtonsoft.Json",
    "SemanticVersioning",
    "System.Buffers",
    "System.Collections.Immutable",
    "System.Memory",
    "System.Numerics.Vectors",
    "System.Reflection.Metadata",
    "System.Runtime.CompilerServices.Unsafe",
    "System.Text.Encoding.CodePages",
    "System.Text.Json",
    "System.Threading.Tasks.Extensions"
];

const WINDOWS_PWSH_CANDIDATES = [
    process.env.SCMOD_WINDOWS_PWSH,
    "/mnt/c/Program Files/PowerShell/7/pwsh.exe",
    "/mnt/c/Windows/System32/WindowsPowerShell/v1.0/powershell.exe"
].filter(Boolean);
const WINDOWS_DOTNET_CANDIDATES = [
    process.env.SCMOD_WINDOWS_DOTNET,
    "/mnt/c/Program Files/dotnet/dotnet.exe",
    "/mnt/c/Program Files (x86)/dotnet/dotnet.exe"
].filter(Boolean);

const BOOT_BANNER_PATTERN = /SmarterGPT Community Mod/i;

const COMMANDS = {
    help: "Show available scmod AXF provider commands",
    list: "Alias of help",
    status: "One-shot health check: git, build, deploy, game, log",
    doctor: "Check tooling, paths, build outputs, and config files",
    "windows-interop": "Check the Windows PowerShell + dotnet bridge",
    "game-running": "WSL-side check for prime.exe via PowerShell",
    config: "Show settings TOML or runtime vars from the game folder",
    build: "Sync repo to Windows mirror, then `dotnet build` via dotnet.exe",
    deploy: "Build, copy plugin DLLs into BepInEx/plugins, verify hash",
    cycle:
        "Stop prime.exe → deploy → start prime.exe → wait for fresh boot banner",
    "deploy-status": "Compare built and deployed plugin DLL hashes",
    "dump-search": "Search dump.cs with regex + context; options: --pattern --context --max-results --case-sensitive --path",
    log: "Unified community_patch.log entry; modes: --slice/--session/--errors/--boot",
    "log-slice": "Tail/filter community_patch.log",
    "log-errors": "Show error/warning lines from community_patch.log",
    "log-boot": "Show the most recent boot banner sequence",
    "log-session": "Show post-boot lines from the current session",
    preflight: "Aggregate status + boot + recent errors (pre-cycle gate)",
    postflight: "Aggregate deploy-status + boot + recent errors (post-cycle gate)",
    "battle-audit": "Audit battle feed for ghost damage (hull loss not in logged attacks). Scopely-proof mode."
};

// ---------- entrypoint ----------

const started = performance.now();
const { command, options } = parseCli(process.argv.slice(2));

try {
    const result = await dispatch(command, options);
    writeEnvelope(command, result);
} catch (error) {
    writeEnvelope(
        command,
        fail(error?.message ?? String(error), {
            exception: String(error?.stack ?? error)
        })
    );
}

async function dispatch(name, opts) {
    switch (name) {
        case "help":
        case "list":
            return ok({
                providerVersion: PROVIDER_VERSION,
                repoRoot: REPO_ROOT,
                commands: COMMANDS
            });
        case "status":
            return commandStatus(opts);
        case "doctor":
            return commandDoctor();
        case "windows-interop":
            return commandWindowsInterop();
        case "game-running":
            return ok(gameProcessInfo());
        case "config":
            return commandConfig(opts);
        case "build":
            return commandBuild(opts);
        case "deploy":
            return commandDeploy(opts);
        case "cycle":
            return commandCycle(opts);
        case "deploy-status":
            return commandDeployStatus();
        case "dump-search":
            return commandDumpSearch(opts);
        case "log":
            return commandLog(opts);
        case "log-slice":
            return commandLogSlice(opts);
        case "log-errors":
            return commandLogErrors(opts);
        case "log-boot":
            return commandLogBoot(opts);
        case "log-session":
            return commandLogSession(opts);
        case "preflight":
            return commandPreflight(opts);
        case "postflight":
            return commandPostflight(opts);
        case "battle-audit":
            return commandBattleAudit(opts);
        default:
            return unsupported(`Unknown scmod command: ${name}`, {
                available: Object.keys(COMMANDS)
            });
    }
}

// ---------- top-level commands ----------

function commandStatus(options) {
    const paths = getPaths();
    const dirty = gitDirtyFiles();
    const tracking = gitTracking();
    const built = findBuildDll();
    const buildExists = built !== null;
    const buildHash = buildExists ? sha256(built.path) : null;
    const deployedExists = exists(paths.deployedDll);
    const deployedHash = deployedExists ? sha256(paths.deployedDll) : null;
    const hashMatch = Boolean(
        buildHash && deployedHash && buildHash === deployedHash
    );
    const logInfo = logSummary(paths.logFile);

    return ok({
        ok: hashMatch && dirty.length === 0,
        repoRoot: REPO_ROOT,
        git: {
            branch: gitOutput(["rev-parse", "--abbrev-ref", "HEAD"]),
            ahead: tracking.ahead,
            behind: tracking.behind,
            dirty: dirty.length > 0,
            dirtyCount: dirty.length,
            dirtyFiles: bool(options.summary) ? null : dirty
        },
        build: {
            mode: built?.mode ?? null,
            dll: built?.path ?? null,
            dllExists: buildExists,
            dllModified: buildExists ? mtime(built.path) : null
        },
        deploy: {
            deployedDll: paths.deployedDll,
            deployedExists,
            hashMatch
        },
        game: gameProcessInfo(),
        log: logInfo
    });
}

function commandDoctor() {
    const paths = getPaths();
    const interop = windowsInteropInfo({ probe: true });
    const checks = [];
    addToolCheck(checks, "node", "node", ["--version"], true);
    addToolCheck(checks, "rsync", "rsync", ["--version"], true);
    addPathCheck(checks, "repo-root", REPO_ROOT, true);
    addPathCheck(
        checks,
        "csproj",
        join(REPO_ROOT, CSPROJ_RELATIVE),
        true
    );
    addPathCheck(checks, "game-root", GAME_ROOT, false);
    addPathCheck(checks, "bepinex-plugins", paths.pluginsRoot, false);
    addPathCheck(checks, "deployed-plugin-dir", paths.deployedDir, false);
    addPathCheck(checks, "deployed-dll", paths.deployedDll, false);
    addPathCheck(checks, "settings", paths.settingsToml, false);
    addPathCheck(checks, "runtime-vars", paths.runtimeVars, false);
    addPathCheck(checks, "log-file", paths.logFile, false);
    // Legacy plugin folder warning — surfaces stale StfcMod.Managed deploys.
    const legacyDir = join(paths.pluginsRoot, "StfcMod.Managed");
    if (exists(legacyDir)) {
        checks.push({
            name: "legacy-plugin-dir",
            ok: false,
            required: false,
            status: "warning",
            detail: `Stale legacy plugin dir present: ${legacyDir} — remove to avoid double-loading.`
        });
    }
    for (const c of interop.checks) checks.push(c);

    const failedRequired = checks.filter((c) => c.required && !c.ok);
    return ok({
        ok: failedRequired.length === 0,
        providerVersion: PROVIDER_VERSION,
        repoRoot: REPO_ROOT,
        gameRoot: GAME_ROOT,
        windowsBuildRoot: WINDOWS_BUILD_ROOT,
        pluginAssembly: PLUGIN_ASSEMBLY,
        buildConfig: BUILD_CONFIG,
        targetFramework: TARGET_FRAMEWORK,
        windowsInterop: interop.summary,
        checks
    });
}

function commandWindowsInterop() {
    const interop = windowsInteropInfo({ probe: true });
    return interop.ok
        ? ok(interop)
        : fail("Windows interop is not available.", interop);
}

function commandConfig(options) {
    const paths = getPaths();
    const source = bool(options["runtime-vars"]) ? "runtime-vars" : "settings";
    const targetPath =
        source === "runtime-vars" ? paths.runtimeVars : paths.settingsToml;
    if (!exists(targetPath)) {
        return fail("Config file not found.", { source, path: targetPath });
    }
    let content = readText(targetPath);
    if (bool(options.compact)) {
        content = content
            .split(/\r?\n/)
            .filter((line) => !line.trim().startsWith("#") && line.trim() !== "")
            .join("\n");
    }
    return ok({
        source,
        path: targetPath,
        lastWriteTimeUtc: mtime(targetPath),
        content
    });
}

function commandDeployStatus() {
    const paths = getPaths();
    const built = findBuildDll();
    const buildExists = built !== null;
    const buildHash = buildExists ? sha256(built.path) : null;
    const deployedExists = exists(paths.deployedDll);
    const deployedHash = deployedExists ? sha256(paths.deployedDll) : null;
    const hashMatch = Boolean(
        buildHash && deployedHash && buildHash === deployedHash
    );
    const data = {
        repoRoot: REPO_ROOT,
        buildDll: built?.path ?? null,
        buildMode: built?.mode ?? null,
        deployedDll: paths.deployedDll,
        buildExists,
        deployedExists,
        buildHash,
        deployedHash,
        hashMatch,
        buildWriteTimeUtc: buildExists ? mtime(built.path) : null,
        deployedWriteTimeUtc: deployedExists ? mtime(paths.deployedDll) : null
    };
    return hashMatch
        ? ok(data)
        : fail("Built and deployed DLL hashes do not match.", data);
}

function commandDumpSearch(options) {
    const pattern = String(options.pattern ?? "").trim();
    if (!pattern) {
        return fail("Missing required --pattern for dump-search.", {
            example:
                "node scripts/axf/scmod-provider.mjs dump-search --pattern 'class PreScanTargetWidget' --max-results 5"
        });
    }

    const dumpPath = resolveDumpCsPath(options.path);
    if (!dumpPath) {
        return fail("dump.cs not found.", {
            lookedAt: options.path ? [String(options.path)] : DEFAULT_DUMP_CS_CANDIDATES,
            hint: "Set SCMOD_DUMP_CS or pass --path to a valid dump.cs."
        });
    }

    let matcher;
    try {
        matcher = buildMatcher(pattern, bool(options["case-sensitive"]));
    } catch (error) {
        return fail("Invalid regex pattern for dump-search.", {
            pattern,
            exception: error?.message ?? String(error)
        });
    }

    const context = Math.max(0, intOpt(options.context, 3));
    const maxResults = Math.max(1, intOpt(options["max-results"], 30));
    const lines = readText(dumpPath).split(/\r?\n/);
    const matches = [];
    let totalMatches = 0;

    for (let i = 0; i < lines.length; i++) {
        matcher.lastIndex = 0;
        if (!matcher.test(lines[i])) continue;
        totalMatches += 1;
        if (matches.length >= maxResults) continue;

        matches.push({
            lineNumber: i + 1,
            match: lines[i].trim(),
            pre: lines
                .slice(Math.max(0, i - context), i)
                .map((line) => line.trim()),
            post: lines
                .slice(i + 1, Math.min(lines.length, i + 1 + context))
                .map((line) => line.trim())
        });
    }

    return ok({
        path: dumpPath,
        pattern,
        caseSensitive: bool(options["case-sensitive"]),
        context,
        matchCount: totalMatches,
        capped: totalMatches > maxResults,
        matches
    });
}

function commandBuild(options) {
    const interop = windowsInteropInfo({ probe: false });
    if (!interop.ok) return fail("Windows interop unavailable.", interop);
    const sync = syncWindowsBuildRoot();
    if (!sync.ok)
        return fail("Failed to sync repo to Windows build mirror.", sync.data);

    const dotnetWin = toWindowsPath(interop.summary.dotnet);
    if (!dotnetWin)
        return fail("Could not translate dotnet.exe path to Windows form.", {
            dotnet: interop.summary.dotnet
        });
    const csprojWin = `${interop.summary.repoRootWin}\\${CSPROJ_RELATIVE.replace(/\//g, "\\")}`;
    const psCommand = [
        "$ErrorActionPreference = 'Stop'",
        `Set-Location '${escapePsSingle(interop.summary.repoRootWin)}'`,
        `& '${escapePsSingle(dotnetWin)}' build '${escapePsSingle(csprojWin)}' -c ${powerShellSingleQuoted(BUILD_CONFIG)} -nologo -v minimal`,
        "exit $LASTEXITCODE"
    ].join("; ");
    const result = runProcess(
        interop.summary.pwsh,
        ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", psCommand],
        { cwd: REPO_ROOT, maxBuffer: 128 * 1024 * 1024 }
    );
    const tail = intOpt(options.tail, 40);

    // After build, also copy the build output back to the WSL-side repo so
    // findBuildDll() locates it without depending on Windows path translation.
    const mirrorOut = join(WINDOWS_BUILD_ROOT, BUILD_OUTPUT_RELATIVE);
    const wslOut = join(REPO_ROOT, BUILD_OUTPUT_RELATIVE);
    let mirrorBack = { ok: false, copied: 0 };
    if (result.exitCode === 0 && exists(mirrorOut)) {
        mirrorBack = mirrorBackBuildOutput(mirrorOut, wslOut);
    }

    const data = {
        interop: interop.summary,
        sync: sync.data,
        csprojWin,
        buildConfig: BUILD_CONFIG,
        exitCode: result.exitCode,
        signal: result.signal,
        error: result.error,
        stdoutTail: tailLines(result.stdout, tail),
        stderrTail: tailLines(result.stderr, tail),
        mirrorOutput: mirrorOut,
        wslOutput: wslOut,
        mirrorBack
    };
    return result.exitCode === 0 && mirrorBack.ok
        ? ok(data)
        : fail("dotnet build failed.", data);
}

function commandDeploy(options) {
    const game = gameProcessInfo();
    if (game.running) {
        return fail(
            "Game is running; the plugin DLL would be locked. Stop prime.exe first or use `cycle`.",
            { game }
        );
    }

    const buildResult = commandBuild(options);
    if (!buildResult.ok) return buildResult; // already a fail envelope

    const built = findBuildDll();
    if (!built) return fail("Build succeeded but no plugin DLL found.", {});

    const paths = getPaths();
    mkdirSync(paths.deployedDir, { recursive: true });

    const buildOutDir = dirname(built.path);
    const allDlls = readdirSync(buildOutDir).filter((f) => f.endsWith(".dll"));
    const toCopy = allDlls.filter((name) => !isBepInExProvided(name));

    const copies = [];
    for (const name of toCopy) {
        const src = join(buildOutDir, name);
        const dst = join(paths.deployedDir, name);
        try {
            copyFileSync(src, dst);
            copies.push({
                name,
                ok: true,
                srcHash: sha256(src),
                dstHash: sha256(dst)
            });
        } catch (e) {
            copies.push({ name, ok: false, error: e.message });
        }
    }

    const pluginCopy = copies.find((c) => c.name === BUILD_DLL_NAME);
    const hashMatch =
        pluginCopy?.ok && pluginCopy.srcHash === pluginCopy.dstHash;
    const allOk = copies.every((c) => c.ok) && hashMatch;

    const data = {
        buildOutputDir: buildOutDir,
        deployDir: paths.deployedDir,
        deployedDll: paths.deployedDll,
        excludedAsBepInExProvided: allDlls.filter(isBepInExProvided),
        copied: copies,
        pluginDll: pluginCopy ?? null,
        hashMatch
    };
    return allOk
        ? ok(data)
        : fail("Deploy did not complete cleanly.", data);
}

async function commandCycle(options) {
    const stopTimeoutSec = intOpt(options["stop-timeout-sec"], 30);
    const startTimeoutSec = intOpt(options["start-timeout-sec"], 180);
    const bootTimeoutSec = intOpt(options["boot-timeout-sec"], 180);
    const pollMs = intOpt(options["poll-ms"], 1000);
    const errorLast = intOpt(options["error-last"], 50);
    const tail = intOpt(options.tail, 30);
    const paths = getPaths();

    // 1. stop game (if running)
    let stoppedGame = { stopped: false, wasRunning: false };
    const initialGame = gameProcessInfo();
    if (initialGame.running) {
        const stop = stopGame(stopTimeoutSec);
        if (!stop.ok) {
            return fail("Failed to stop the running game before deploy.", {
                phase: "stop-game",
                stoppedGame: stop.data,
                game: initialGame
            });
        }
        stoppedGame = stop.data;
    }

    // 2. build + deploy
    const deployResult = commandDeploy({ tail });
    if (!deployResult.ok) {
        return fail(deployResult.error?.message ?? "Deploy failed.", {
            phase: "deploy",
            stoppedGame,
            deploy: deployResult
        });
    }

    // 3. baseline log mtime, then start game
    const nativeProxyDetected = exists(paths.nativeProxyDll);
    const baselineLogMtime = exists(paths.logFile)
        ? Number(statSync(paths.logFile).mtimeMs)
        : 0;
    const baselineBepInExLogMtime = exists(paths.bepInExLogFile)
        ? Number(statSync(paths.bepInExLogFile).mtimeMs)
        : 0;
    const start = startGame();
    if (!start.ok) {
        return fail("Failed to start prime.exe.", {
            phase: "start-game",
            stoppedGame,
            deploy: deployResult.data,
            launchedGame: start.data
        });
    }

    // 4. wait for game process to be observable
    const procDeadline = Date.now() + startTimeoutSec * 1000;
    let proc = gameProcessInfo();
    while (!proc.running && Date.now() < procDeadline) {
        await sleep(pollMs);
        proc = gameProcessInfo();
    }
    if (!proc.running) {
        return fail("Game process never appeared after start.", {
            phase: "wait-game-running",
            stoppedGame,
            deploy: deployResult.data,
            launchedGame: start.data,
            timeoutSec: startTimeoutSec
        });
    }

    // 5. wait for a fresh managed boot signal. In hybrid mode the native
    // C++ version.dll owns community_patch.log, so use BepInEx LogOutput.log.
    const bootDeadline = Date.now() + bootTimeoutSec * 1000;
    let boot = null;
    while (Date.now() < bootDeadline) {
        if (nativeProxyDetected && exists(paths.bepInExLogFile)) {
            const mt = Number(statSync(paths.bepInExLogFile).mtimeMs);
            if (mt > baselineBepInExLogMtime) {
                const candidate = lastManagedBepInExBoot(paths.bepInExLogFile);
                if (candidate) {
                    boot = candidate;
                    break;
                }
            }
        } else if (exists(paths.logFile)) {
            const mt = Number(statSync(paths.logFile).mtimeMs);
            if (mt > baselineLogMtime) {
                const candidate = lastBootBanner(paths.logFile);
                if (candidate && candidate.startedAtMs >= baselineLogMtime - 1000) {
                    boot = candidate;
                    break;
                }
            }
        }
        await sleep(pollMs);
    }

    const recentErrors = readErrorLines(paths.logFile, errorLast);
    const allOk = boot !== null;
    const data = {
        ok: allOk,
        stoppedGame,
        deploy: deployResult.data,
        launchedGame: start.data,
        game: proc,
        nativeProxyDetected,
        boot,
        bootTimeoutSec,
        recentErrors
    };
    return allOk
        ? ok(data)
        : fail("Boot banner not seen within timeout.", data);
}

// ---------- log commands ----------

function commandLog(options) {
    if (bool(options.boot)) return commandLogBoot(options);
    if (bool(options.errors)) return commandLogErrors(options);
    if (bool(options.session)) return commandLogSession(options);
    return commandLogSlice(options);
}

function commandLogSlice(options) {
    const paths = getPaths();
    if (!exists(paths.logFile))
        return fail("Log file does not exist.", { path: paths.logFile });
    const last = intOpt(options.last, intOpt(options.tail, 100));
    const lines = readLogLines(paths.logFile);
    const matcher = options.pattern
        ? buildMatcher(String(options.pattern), bool(options["case-sensitive"]))
        : null;
    const filtered = matcher ? lines.filter((l) => matcher.test(l)) : lines;
    const slice = filtered.slice(-last);
    return ok({
        path: paths.logFile,
        totalLines: lines.length,
        matchedLines: filtered.length,
        returnedLines: slice.length,
        pattern: options.pattern ?? null,
        lines: bool(options.raw) ? slice : slice.map(formatLogLine)
    });
}

function commandLogErrors(options) {
    const paths = getPaths();
    if (!exists(paths.logFile))
        return fail("Log file does not exist.", { path: paths.logFile });
    const last = intOpt(options.last, 50);
    const errors = readErrorLines(paths.logFile, last);
    return ok({ path: paths.logFile, returnedLines: errors.length, lines: errors });
}

function commandLogBoot(options) {
    const paths = getPaths();
    if (exists(paths.nativeProxyDll)) {
        const managedBoot = lastManagedBepInExBoot(paths.bepInExLogFile);
        if (managedBoot) {
            if (bool(options.summary)) {
                return ok({
                    path: paths.bepInExLogFile,
                    source: managedBoot.source,
                    startedAtUtc: managedBoot.startedAtUtc,
                    lineCount: managedBoot.lines.length,
                    firstLine: managedBoot.lines[0] ?? null
                });
            }
            return ok(managedBoot);
        }
    }

    if (!exists(paths.logFile))
        return fail("Log file does not exist.", { path: paths.logFile });
    const boot = lastBootBanner(paths.logFile);
    if (!boot) return fail("No boot banner found in log.", { path: paths.logFile });
    if (bool(options.summary)) {
        return ok({
            path: paths.logFile,
            startedAtUtc: boot.startedAtUtc,
            lineCount: boot.lines.length,
            firstLine: boot.lines[0] ?? null
        });
    }
    return ok(boot);
}

function commandLogSession(options) {
    const paths = getPaths();
    if (!exists(paths.logFile))
        return fail("Log file does not exist.", { path: paths.logFile });
    const last = intOpt(options.last, 200);
    const lines = readLogLines(paths.logFile);
    const bootIdx = findLastBootIndex(lines);
    const session = bootIdx >= 0 ? lines.slice(bootIdx) : lines;
    const matcher = options.pattern
        ? buildMatcher(String(options.pattern), false)
        : null;
    const filtered = matcher ? session.filter((l) => matcher.test(l)) : session;
    const slice = filtered.slice(-last);
    return ok({
        path: paths.logFile,
        sessionStartLine: bootIdx >= 0 ? bootIdx : null,
        totalSessionLines: session.length,
        returnedLines: slice.length,
        lines: bool(options.raw) ? slice : slice.map(formatLogLine)
    });
}

// ---------- battle audit ----------

// Reads community_patch_battle_feed.jsonl and checks whether hull loss
// matches the sum of logged attack damage. Any gap is "ghost damage" —
// hull that was subtracted by the server but never attributed to an attack
// in the battle log. Useful for proving non-combat-phase damage is real
// and not just a display glitch (looking at you, Scopely).
function commandBattleAudit(options) {
    const feedPath = join(GAME_ROOT, "community_patch_battle_feed.jsonl");
    if (!exists(feedPath))
        return fail("Battle feed not found.", {
            path: feedPath,
            hint: "The C++ community patch or managed battle capture must be running to populate this file."
        });

    // The feed file can grow to hundreds of MB — never readText() the whole thing.
    // Read only the last TAIL_BYTES from the end, then discard the incomplete first line.
    const TAIL_BYTES = 4 * 1024 * 1024; // 4 MiB — enough for hundreds of recent battles
    const rawLines = tailReadJsonlLines(feedPath, TAIL_BYTES);
    const events = rawLines.map((l) => parseJsonMaybe(l)).filter(Boolean);

    // Only battle.report events carry the decoded attackRows we need.
    let reports = events.filter((e) => e.type === "battle.report");

    const typeFilter = intOpt(options.type, null);
    if (typeFilter !== null)
        reports = reports.filter((r) => r.battleType === typeFilter);

    if (options["battle-id"])
        reports = reports.filter((r) => r.battleId === String(options["battle-id"]));

    const last = intOpt(options.last, 1);
    reports = reports.slice(-last);

    if (reports.length === 0)
        return fail("No battles found matching criteria.", {
            feedPath,
            typeFilter,
            last,
            totalReportsInFeed: events.filter((e) => e.type === "battle.report").length
        });

    const audits = reports.map((r) => auditBattle(r));
    const anyGhost = audits.some((a) => a.ghostDamage > 0);

    return ok({
        feedPath,
        battleCount: audits.length,
        verdict: anyGhost ? "GHOST DAMAGE DETECTED" : "CLEAN",
        battles: audits
    });
}

function auditBattle(report) {
    const attackRows = report.report?.attackRows ?? [];

    // Only attacks that hit a player ship (participantKind === "player").
    const playerHits = attackRows
        .filter((r) => r.kind === "attack" && r.target?.participantKind === "player")
        .sort((a, b) => a.segmentIndex - b.segmentIndex);

    if (playerHits.length === 0) {
        return {
            battleId: report.battleId,
            battleType: report.battleType,
            battleTime: report.report?.summary?.battleTime,
            outcome: report.report?.summary?.outcome,
            verdict: "SKIP",
            note: "No attacks targeting a player — armada or entity where player wasn't hit."
        };
    }

    const hullStart = playerHits[0].damage.targetHullRemaining + playerHits[0].damage.hull;
    const hullEnd = playerHits[playerHits.length - 1].damage.targetHullRemaining;
    const totalHullLost = hullStart - hullEnd;
    const totalLoggedDamage = playerHits.reduce((sum, r) => sum + r.damage.hull, 0);
    // Floating-point: round to nearest integer for display; use 1 as epsilon for ghost check.
    const ghostDamage = Math.round(totalHullLost - totalLoggedDamage);

    // Walk consecutive hits and find transitions where hull dropped more than
    // the logged attack explains — each such gap is an unattributed damage event.
    const ghostEvents = [];
    for (let i = 1; i < playerHits.length; i++) {
        const prev = playerHits[i - 1];
        const curr = playerHits[i];
        // Hull remaining right before curr's attack fired:
        const hullBeforeCurr = curr.damage.targetHullRemaining + curr.damage.hull;
        const gap = prev.damage.targetHullRemaining - hullBeforeCurr;
        if (gap > 1) {
            ghostEvents.push({
                afterSegment: prev.segmentIndex,
                afterRound: prev.round,
                afterSubRound: prev.subRound,
                beforeSegment: curr.segmentIndex,
                beforeRound: curr.round,
                beforeSubRound: curr.subRound,
                hullAfterPrevAttack: Math.round(prev.damage.targetHullRemaining),
                hullBeforeNextAttack: Math.round(hullBeforeCurr),
                unexplainedDrop: Math.round(gap),
                crossesRoundBoundary: prev.round !== curr.round
            });
        }
    }

    const betweenRounds = ghostEvents.filter((e) => e.crossesRoundBoundary).length;
    const hasGhost = ghostDamage > 1;

    // Per-round breakdown: hull at start/end, logged damage, ghost damage.
    const roundNums = [...new Set(playerHits.map((h) => h.round))].sort((a, b) => a - b);
    const byRound = roundNums.map((rn) => {
        const hits = playerHits.filter((h) => h.round === rn);
        const roundLogged = hits.reduce((s, h) => s + h.damage.hull, 0);
        const roundHullStart = hits[0].damage.targetHullRemaining + hits[0].damage.hull;
        const roundHullEnd = hits[hits.length - 1].damage.targetHullRemaining;
        const roundHullLost = roundHullStart - roundHullEnd;
        const roundGhost = Math.round(roundHullLost - roundLogged);
        // Ghost events that fired before this round's first logged hit (inter-round DoT ticks)
        const preRoundGhosts = ghostEvents.filter(
            (g) => g.crossesRoundBoundary && g.beforeRound === rn
        );
        const attackers = [...new Set(hits.map((h) => h.attacker?.displayName).filter(Boolean))];
        return {
            round: rn,
            hullAtRoundStart: Math.round(roundHullStart),
            hullAtRoundEnd: Math.round(roundHullEnd),
            hullLost: Math.round(roundHullLost),
            loggedDamage: Math.round(roundLogged),
            ghostDamage: roundGhost,
            attackCount: hits.length,
            attackers,
            preRoundGhostDrop: preRoundGhosts.length > 0
                ? preRoundGhosts.reduce((s, g) => s + g.unexplainedDrop, 0)
                : undefined
        };
    });

    return {
        battleId: report.battleId,
        battleType: report.battleType,
        battleTime: report.report?.summary?.battleTime,
        outcome: report.report?.summary?.outcome,
        target: playerHits[0].target?.displayName,
        rounds: report.report?.summary?.roundCount,
        hullAtStart: Math.round(hullStart),
        hullAtEnd: Math.round(hullEnd),
        totalHullLost: Math.round(totalHullLost),
        totalLoggedHullDamage: Math.round(totalLoggedDamage),
        ghostDamage,
        ghostEventCount: ghostEvents.length,
        betweenRoundGhostEvents: betweenRounds,
        verdict: hasGhost
            ? `GHOST DAMAGE: ${ghostDamage} HP unaccounted for — ${ghostEvents.length} gap(s), ${betweenRounds} between rounds`
            : "CLEAN — all hull loss accounted for by logged attacks",
        byRound,
        ghostEvents: ghostEvents.length > 0 ? ghostEvents : undefined
    };
}

function commandPreflight(options) {
    const status = commandStatus(options);
    const boot = commandLogBoot({ summary: true });
    const errors = commandLogErrors({ last: 20 });
    return ok({
        ok: status.ok && boot.ok,
        status: status.data ?? status.error,
        boot: boot.ok ? boot.data : { error: boot.error?.message ?? null },
        recentErrors: errors.ok ? errors.data : { error: errors.error?.message ?? null }
    });
}

function commandPostflight(options) {
    const ds = commandDeployStatus();
    const boot = commandLogBoot({ summary: true });
    const errors = commandLogErrors({ last: intOpt(options["error-last"], 50) });
    return ok({
        ok: ds.ok && boot.ok,
        deployStatus: ds.ok ? ds.data : ds.error,
        boot: boot.ok ? boot.data : { error: boot.error?.message ?? null },
        recentErrors: errors.ok ? errors.data : { error: errors.error?.message ?? null }
    });
}

// ---------- helpers: paths ----------

function getPaths() {
    const pluginsRoot = join(GAME_ROOT, "BepInEx", "plugins");
    const deployedDir = join(pluginsRoot, PLUGIN_ASSEMBLY);
    return {
        repoRoot: REPO_ROOT,
        gameRoot: GAME_ROOT,
        gameExe: join(GAME_ROOT, "prime.exe"),
        pluginsRoot,
        deployedDir,
        deployedDll: join(deployedDir, BUILD_DLL_NAME),
        nativeProxyDll: join(GAME_ROOT, NATIVE_PROXY_DLL_NAME),
        logFile: join(GAME_ROOT, "community_patch.log"),
        bepInExLogFile: join(GAME_ROOT, "BepInEx", "LogOutput.log"),
        bepInExErrorLogFile: join(GAME_ROOT, "BepInEx", "ErrorLog.log"),
        settingsToml: join(GAME_ROOT, "community_patch_settings.toml"),
        runtimeVars: join(GAME_ROOT, "community_patch_runtime.vars"),
        dumpCs: resolveDumpCsPath()
    };
}

function resolveDumpCsPath(explicitPath = null) {
    const candidates = explicitPath
        ? [String(explicitPath)]
        : DEFAULT_DUMP_CS_CANDIDATES;

    for (const candidate of candidates) {
        if (candidate && exists(candidate)) return candidate;
    }

    return null;
}

function findBuildDll() {
    if (process.env.SCMOD_BUILD_DLL) {
        return { path: process.env.SCMOD_BUILD_DLL, mode: "env" };
    }
    // Prefer the WSL-side mirror-back location (commandBuild copies it there
    // for parity with C++ provider expectations).
    const wslPath = join(REPO_ROOT, BUILD_OUTPUT_RELATIVE, BUILD_DLL_NAME);
    if (exists(wslPath)) return { path: wslPath, mode: BUILD_CONFIG };
    // Fall back to the Windows mirror.
    const winPath = join(WINDOWS_BUILD_ROOT, BUILD_OUTPUT_RELATIVE, BUILD_DLL_NAME);
    if (exists(winPath)) return { path: winPath, mode: `${BUILD_CONFIG}@mirror` };
    return null;
}

function isBepInExProvided(dllName) {
    return BEPINEX_PROVIDED_PREFIXES.some((prefix) => dllName.startsWith(prefix));
}

// ---------- helpers: Windows interop ----------

function windowsInteropInfo({ probe = false } = {}) {
    const pwsh = WINDOWS_PWSH_CANDIDATES.find((c) => exists(c)) ?? null;
    const dotnet = WINDOWS_DOTNET_CANDIDATES.find((c) => exists(c)) ?? null;
    const sourceRepoRootWin = toWindowsPath(REPO_ROOT);
    const repoRootWin = toWindowsPath(WINDOWS_BUILD_ROOT);
    const checks = [];
    checks.push({
        name: "windows-pwsh",
        ok: Boolean(pwsh),
        required: true,
        status: pwsh ? "ok" : "missing",
        detail: pwsh ?? "No Windows PowerShell executable found under /mnt/c"
    });
    checks.push({
        name: "windows-dotnet",
        ok: Boolean(dotnet),
        required: true,
        status: dotnet ? "ok" : "missing",
        detail: dotnet ?? "dotnet.exe not found under /mnt/c/Program Files/dotnet/"
    });
    checks.push({
        name: "windows-source-repo-root",
        ok: Boolean(sourceRepoRootWin),
        required: false,
        status: sourceRepoRootWin ? "ok" : "missing",
        detail: sourceRepoRootWin ?? `Unable to convert ${REPO_ROOT} with wslpath`
    });
    checks.push({
        name: "windows-build-mirror-root",
        ok: Boolean(repoRootWin),
        required: false,
        status: repoRootWin
            ? exists(WINDOWS_BUILD_ROOT)
                ? "ok"
                : "not-created"
            : "missing",
        detail:
            repoRootWin ?? `Unable to convert ${WINDOWS_BUILD_ROOT} with wslpath`
    });

    const summary = {
        available: Boolean(pwsh && dotnet && repoRootWin),
        pwsh,
        dotnet,
        sourceRepoRootWin,
        repoRootWin,
        buildMirrorRoot: WINDOWS_BUILD_ROOT
    };

    if (probe && summary.available) {
        const dotnetWin = toWindowsPath(dotnet);
        summary.dotnetWin = dotnetWin;
        const dotnetVer = runWindowsPowershellInline(
            pwsh,
            `& '${escapePsSingle(dotnetWin ?? dotnet)}' --version`
        );
        summary.dotnetVersion =
            dotnetVer.exitCode === 0 ? firstLine(dotnetVer.stdout) : null;
        checks.push({
            name: "windows-dotnet-version",
            ok: Boolean(summary.dotnetVersion),
            required: false,
            status: summary.dotnetVersion ? "ok" : "missing",
            detail: summary.dotnetVersion ?? firstLine(dotnetVer.stderr) ?? "n/a"
        });
    }

    return { ok: summary.available, summary, checks };
}

function syncWindowsBuildRoot() {
    mkdirSync(WINDOWS_BUILD_ROOT, { recursive: true });
    const excludes = [
        ".git/",
        "node_modules/",
        ".cache/",
        ".DS_Store",
        "obj/",
        // Don't blow away Windows-side bin/ during sync — we read it back after build.
        "src/bin/",
        "tools/harness/bin/",
        "tools/harness/obj/"
    ];
    const args = [
        "-a",
        "--delete",
        "--delete-excluded",
        ...excludes.flatMap((e) => ["--exclude", e]),
        `${REPO_ROOT}/`,
        `${WINDOWS_BUILD_ROOT}/`
    ];
    const result = runProcess("rsync", args, {
        cwd: REPO_ROOT,
        maxBuffer: 64 * 1024 * 1024
    });
    const data = {
        source: REPO_ROOT,
        destination: WINDOWS_BUILD_ROOT,
        destinationWin: toWindowsPath(WINDOWS_BUILD_ROOT),
        exitCode: result.exitCode,
        stdoutTail: tailLines(result.stdout, 20),
        stderrTail: tailLines(result.stderr, 20)
    };
    return result.exitCode === 0 ? ok(data) : fail("rsync failed.", data);
}

function mirrorBackBuildOutput(srcDir, dstDir) {
    mkdirSync(dstDir, { recursive: true });
    const result = runProcess(
        "rsync",
        ["-a", "--delete", `${srcDir}/`, `${dstDir}/`],
        { cwd: REPO_ROOT, maxBuffer: 64 * 1024 * 1024 }
    );
    return {
        ok: result.exitCode === 0,
        src: srcDir,
        dst: dstDir,
        exitCode: result.exitCode,
        stderr: firstLine(result.stderr)
    };
}

// ---------- helpers: game process via PowerShell ----------

function gameProcessInfo() {
    const pwsh = WINDOWS_PWSH_CANDIDATES.find((c) => exists(c)) ?? null;
    if (!pwsh)
        return { running: false, source: "no-pwsh", error: "PowerShell missing" };
    const result = runWindowsPowershellInline(
        pwsh,
        "Get-Process -Name 'prime*' -ErrorAction SilentlyContinue | Select-Object -First 1 Id,ProcessName,StartTime | ConvertTo-Json -Compress"
    );
    if (result.exitCode !== 0)
        return {
            running: false,
            source: "pwsh",
            error: firstLine(result.stderr) || `exit ${result.exitCode}`
        };
    const parsed = parseJsonMaybe(result.stdout);
    if (!parsed || !parsed.Id) return { running: false, source: "pwsh" };
    return {
        running: true,
        source: "pwsh",
        pid: parsed.Id,
        name: parsed.ProcessName,
        startTime: parsed.StartTime ?? null
    };
}

function stopGame(timeoutSec) {
    const pwsh = WINDOWS_PWSH_CANDIDATES.find((c) => exists(c)) ?? null;
    if (!pwsh) return fail("PowerShell missing.", { stopped: false });
    const ps = [
        "$ErrorActionPreference = 'Stop'",
        "$initial = Get-Process -Name 'prime*' -ErrorAction SilentlyContinue | Select-Object -First 1",
        "if (-not $initial) { Write-Output (@{ stopped=$false; wasRunning=$false } | ConvertTo-Json -Compress); exit 0 }",
        "Stop-Process -Id $initial.Id -Force -ErrorAction Stop",
        `$deadline = (Get-Date).AddSeconds(${timeoutSec})`,
        "while ((Get-Date) -lt $deadline) {",
        "  $remaining = @(Get-Process -Name 'prime*' -ErrorAction SilentlyContinue)",
        "  if ($remaining.Count -eq 0) { Write-Output (@{ stopped=$true; wasRunning=$true; pid=$initial.Id } | ConvertTo-Json -Compress); exit 0 }",
        "  Start-Sleep -Milliseconds 500",
        "}",
        "Write-Output (@{ stopped=$false; wasRunning=$true; pid=$initial.Id; timeout=$true } | ConvertTo-Json -Compress); exit 1"
    ].join("; ");
    const result = runWindowsPowershellInline(pwsh, ps);
    const parsed = parseJsonMaybe(result.stdout) ?? {};
    parsed.exitCode = result.exitCode;
    parsed.stderr = firstLine(result.stderr);
    return result.exitCode === 0
        ? ok(parsed)
        : fail("Stop-Process did not complete.", parsed);
}

function startGame() {
    const pwsh = WINDOWS_PWSH_CANDIDATES.find((c) => exists(c)) ?? null;
    if (!pwsh) return fail("PowerShell missing.", { started: false });
    const exeWin = toWindowsPath(join(GAME_ROOT, "prime.exe"));
    const cwdWin = toWindowsPath(GAME_ROOT);
    if (!exeWin || !cwdWin)
        return fail("Could not translate game paths to Windows.", {
            gameRoot: GAME_ROOT
        });
    const ps = [
        "$ErrorActionPreference = 'Stop'",
        `$proc = Start-Process -FilePath '${escapePsSingle(exeWin)}' -WorkingDirectory '${escapePsSingle(cwdWin)}' -PassThru`,
        "Write-Output (@{ started=$true; pid=$proc.Id; filePath=$proc.Path } | ConvertTo-Json -Compress)"
    ].join("; ");
    const result = runWindowsPowershellInline(pwsh, ps);
    const parsed = parseJsonMaybe(result.stdout) ?? {};
    parsed.exitCode = result.exitCode;
    if (result.exitCode !== 0) parsed.stderr = firstLine(result.stderr);
    return result.exitCode === 0
        ? ok(parsed)
        : fail("Start-Process failed.", parsed);
}

// ---------- helpers: log parsing ----------

function readLogLines(logPath) {
    return readText(logPath).split(/\r?\n/);
}

function logSummary(logPath) {
    if (!exists(logPath)) return { exists: false, path: logPath };
    const lines = readLogLines(logPath);
    const sizeBytes = statSync(logPath).size;
    const boot = lastBootBanner(logPath);
    return {
        exists: true,
        path: logPath,
        sizeBytes,
        lineCount: lines.length,
        lastModifiedUtc: mtime(logPath),
        bootStartedAtUtc: boot?.startedAtUtc ?? null,
        bootLineCount: boot?.lines.length ?? 0
    };
}

function findLastBootIndex(lines) {
    for (let i = lines.length - 1; i >= 0; i--) {
        if (BOOT_BANNER_PATTERN.test(lines[i])) return i;
    }
    return -1;
}

function lastBootBanner(logPath) {
    if (!exists(logPath)) return null;
    const lines = readLogLines(logPath);
    const idx = findLastBootIndex(lines);
    if (idx < 0) return null;
    // Banner is multi-line — capture from the matched line through the next ~12 lines.
    const window = lines.slice(idx, Math.min(lines.length, idx + 12));
    const ts = parseLogTimestamp(window[0]) ?? null;
    return {
        path: logPath,
        startLine: idx,
        startedAtUtc: ts,
        startedAtMs: ts ? Date.parse(ts) : Number(statSync(logPath).mtimeMs),
        lines: window.map(formatLogLine)
    };
}

function lastManagedBepInExBoot(logPath) {
    if (!exists(logPath)) return null;
    const lines = readLogLines(logPath);
    let idx = -1;
    for (let i = lines.length - 1; i >= 0; i--) {
        if (/Loading \[SmarterGPT Community Mod/i.test(lines[i]) || /SmarterGPT Community Mod \(scmod\)/i.test(lines[i])) {
            idx = i;
            break;
        }
    }
    if (idx < 0) return null;

    const session = lines.slice(idx);
    const ready = session.some((line) =>
        /Managed companion loaded without installing Harmony patches|Installed \d+ of \d+ features|Chainloader startup complete/i.test(line)
    );
    if (!ready) return null;

    const item = statSync(logPath);
    return {
        path: logPath,
        source: "BepInEx/LogOutput.log",
        startLine: idx,
        startedAtUtc: mtime(logPath),
        startedAtMs: Number(item.mtimeMs),
        lines: session.map(formatLogLine)
    };
}

function readErrorLines(logPath, last) {
    if (!exists(logPath)) return [];
    const lines = readLogLines(logPath);
    const matched = lines.filter((l) => /\b(error|warn(ing)?|fail|fatal)\b/i.test(l));
    return matched.slice(-last).map(formatLogLine);
}

function formatLogLine(line) {
    return line; // no transformation — community_patch.log is human-readable already
}

function parseLogTimestamp(line) {
    // Accepts e.g. "[2026-04-28T04:30:11.123Z] ..." or
    // "[2026-04-28 04:30:11] ..." — falls back to null.
    const m = String(line ?? "").match(
        /\[(\d{4}-\d{2}-\d{2}[T ]\d{2}:\d{2}:\d{2}(?:\.\d+)?Z?)\]/
    );
    return m ? m[1].replace(" ", "T") : null;
}

// ---------- helpers: git ----------

function gitOutput(args) {
    const result = spawnSync("git", args, {
        cwd: REPO_ROOT,
        encoding: "utf8",
        stdio: ["ignore", "pipe", "pipe"]
    });
    return result.status === 0 ? (result.stdout ?? "").trim() : "";
}

function gitDirtyFiles() {
    const text = gitOutput(["status", "--porcelain"]);
    if (!text) return [];
    return text
        .split(/\r?\n/)
        .map((l) => l.trim())
        .filter(Boolean);
}

function gitTracking() {
    const text = gitOutput(["rev-list", "--left-right", "--count", "@{u}...HEAD"]);
    if (!text) return { ahead: null, behind: null };
    const [behind, ahead] = text.split(/\s+/).map((n) => Number(n));
    return { ahead: Number.isFinite(ahead) ? ahead : null, behind: Number.isFinite(behind) ? behind : null };
}

// ---------- helpers: process / fs ----------

function runProcess(commandPath, args = [], options = {}) {
    const result = spawnSync(commandPath, args, {
        cwd: options.cwd ?? REPO_ROOT,
        encoding: "utf8",
        stdio: ["ignore", "pipe", "pipe"],
        env: options.env ?? process.env,
        maxBuffer: options.maxBuffer ?? 32 * 1024 * 1024
    });
    return {
        filePath: commandPath,
        argumentList: args,
        workingDirectory: options.cwd ?? REPO_ROOT,
        exitCode: result.status,
        signal: result.signal,
        stdout: result.stdout ?? "",
        stderr: result.stderr ?? "",
        error: result.error ? result.error.message : null
    };
}

function runWindowsPowershellInline(pwsh, commandText) {
    return runProcess(
        pwsh,
        ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", commandText],
        { cwd: REPO_ROOT, maxBuffer: 32 * 1024 * 1024 }
    );
}

function toWindowsPath(p) {
    const result = spawnSync("wslpath", ["-w", p], {
        encoding: "utf8",
        stdio: ["ignore", "pipe", "pipe"]
    });
    return result.status === 0 ? (result.stdout ?? "").trim() : null;
}

function exists(p) {
    try {
        return existsSync(p);
    } catch {
        return false;
    }
}

function readText(p) {
    return readFileSync(p, "utf8");
}

// Read the last `maxBytes` of a JSONL file without loading the whole thing.
// Drops the first (likely partial) line since we may have cut mid-record.
function tailReadJsonlLines(p, maxBytes) {
    const st = statSync(p);
    const fileSize = st.size;
    const readSize = Math.min(maxBytes, fileSize);
    const buf = Buffer.allocUnsafe(readSize);
    const fd = openSync(p, "r");
    try {
        readSync(fd, buf, 0, readSize, fileSize - readSize);
    } finally {
        closeSync(fd);
    }
    const text = buf.toString("utf8");
    const lines = text.split(/\r?\n/).filter((l) => l.trim());
    // If we didn't read from the very start, drop the first line (likely truncated).
    if (readSize < fileSize) lines.shift();
    return lines;
}

function sha256(p) {
    const h = createHash("sha256");
    h.update(readFileSync(p));
    return h.digest("hex");
}

function mtime(p) {
    if (!exists(p)) return null;
    return new Date(statSync(p).mtimeMs).toISOString();
}

function tailLines(text, last = 30) {
    const lines = String(text ?? "").split(/\r?\n/);
    return lines.slice(-last);
}

function addToolCheck(checks, name, commandPath, args, required) {
    const result = runProcess(commandPath, args, { cwd: REPO_ROOT });
    const available = result.exitCode === 0;
    checks.push({
        name,
        ok: available,
        required,
        status: available ? "ok" : required ? "error" : "missing",
        detail: available
            ? firstLine(result.stdout || result.stderr)
            : result.error || firstLine(result.stderr) || `${commandPath} unavailable`
    });
}

function addPathCheck(checks, name, targetPath, required) {
    const okPath = exists(targetPath);
    let detail = targetPath;
    if (okPath) {
        const st = statSync(targetPath);
        detail = st.isFile()
            ? `${targetPath} (${Math.round(st.size / 1024)} KiB)`
            : targetPath;
    }
    checks.push({
        name,
        ok: okPath,
        required,
        status: okPath ? "ok" : required ? "error" : "missing",
        detail
    });
}

// ---------- helpers: parse / envelope ----------

function parseCli(tokens) {
    const command = tokens[0] ?? "help";
    const options = {};
    let i = 1;
    while (i < tokens.length) {
        const tok = tokens[i];
        if (tok.startsWith("--")) {
            const eq = tok.indexOf("=");
            if (eq >= 0) {
                options[tok.slice(2, eq)] = parseLiteral(tok.slice(eq + 1));
                i++;
            } else {
                const key = tok.slice(2);
                const next = tokens[i + 1];
                if (next === undefined || next.startsWith("--")) {
                    options[key] = true;
                    i++;
                } else {
                    options[key] = parseLiteral(next);
                    i += 2;
                }
            }
        } else {
            i++;
        }
    }
    return { command, options };
}

function parseLiteral(value) {
    if (value === "true") return true;
    if (value === "false") return false;
    return value;
}

function ok(data = null, hints = []) {
    return { ok: true, data, hints };
}
function fail(message, data = null, hints = []) {
    return { ok: false, error: { message }, data, hints };
}
function unsupported(message, data = {}) {
    return { ok: false, error: { message, code: "unsupported" }, data };
}

function writeEnvelope(commandName, result) {
    const envelope = {
        ok: result.ok,
        command: commandName,
        timestamp: new Date().toISOString(),
        durationMs: Math.round(performance.now() - started),
        data: result.data ?? null
    };
    if (!result.ok) envelope.error = result.error ?? { message: "Unknown error." };
    if (Array.isArray(result.hints) && result.hints.length > 0)
        envelope.hints = result.hints;
    process.stdout.write(JSON.stringify(envelope) + "\n");
    if (!result.ok) process.exitCode = 1;
}

// ---------- misc ----------

function parseJsonMaybe(text) {
    if (!text) return null;
    try {
        return JSON.parse(text);
    } catch {
        return null;
    }
}

function intOpt(value, fallback) {
    if (value === undefined || value === null || value === true || value === false)
        return fallback;
    const n = Number(value);
    return Number.isFinite(n) ? n : fallback;
}

function bool(value) {
    return value === true || value === "true";
}

function firstLine(text) {
    return (
        String(text ?? "")
            .split(/\r?\n/)
            .find((l) => l.trim())
            ?.trim() ?? ""
    );
}

function escapePsSingle(value) {
    return String(value).replace(/'/g, "''");
}

function powerShellSingleQuoted(value) {
    return `'${escapePsSingle(value)}'`;
}

function buildMatcher(pattern, caseSensitive) {
    return new RegExp(pattern, caseSensitive ? "" : "i");
}

function sleep(ms) {
    return new Promise((r) => setTimeout(r, ms));
}
