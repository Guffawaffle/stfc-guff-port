using BepInEx;
using BepInEx.Unity.IL2CPP;
using StfcMod.Managed.Config;
using StfcMod.Managed.Core;
using StfcMod.Managed.Features.Camera;
using StfcMod.Managed.Features.Combat;
using StfcMod.Managed.Features.Diagnostics;
using StfcMod.Managed.Features.Fleet;
using StfcMod.Managed.Features.Input;
using StfcMod.Managed.Features.Sync;
using StfcMod.Managed.Features.UI;

namespace StfcMod.Managed.Bootstrap;

public static class PluginMetadata
{
    public const string PluginGuid = "com.guffawaffle.stfc-mod-managed";
    public const string PluginName = "STFC Mod (Managed)";
    public const string PluginVersion = "0.1.0";

    public const string ConfigFileName = "community_patch_settings.toml";
    public const string LegacyParsedConfigFileName = "community_patch_settings_parsed.toml";
    public const string LogFileName = "community_patch.log";
    public const string LegacyRuntimeVarsName = "community_path_runtime.vars";
    public const string RuntimeVarsName = "community_patch_runtime.vars";
    public const string DevCommandRequestFileName = "community_patch_dev_commands.jsonl";
    public const string DevCommandResponseFileName = "community_patch_dev_responses.jsonl";
}

/// <summary>
/// BepInEx 6 IL2CPP plugin entry point. Phase B exit criterion (see
/// <c>docs/plan/rough-roadmap.md</c>): plugin loads, TOML round-trips into
/// <c>community_patch_runtime.vars</c>, log file is written, no game-side
/// patches yet.
/// </summary>
[BepInPlugin(PluginMetadata.PluginGuid, PluginMetadata.PluginName, PluginMetadata.PluginVersion)]
public sealed class Plugin : BasePlugin
{
    private Logger? _log;
    private ConfigState? _config;
    private FeatureRegistry? _features;
    private PatchRegistry? _patches;

    /// <summary>
    /// Folder the game is running from. The C++ mod writes log/vars/battles
    /// alongside <c>prime.exe</c> and existing user tooling expects the
    /// same location (RV103, RV104, Q32).
    /// </summary>
    private static string GameFolder => Paths.GameRootPath;

    public override void Load()
    {
        var logPath = Path.Combine(GameFolder, PluginMetadata.LogFileName);
        var tomlPath = Path.Combine(GameFolder, PluginMetadata.ConfigFileName);
        var legacyParsedTomlPath = Path.Combine(GameFolder, PluginMetadata.LegacyParsedConfigFileName);
        var legacyRuntimeVarsPath = Path.Combine(GameFolder, PluginMetadata.LegacyRuntimeVarsName);
        var varsPath = Path.Combine(GameFolder, PluginMetadata.RuntimeVarsName);
        var configExists = File.Exists(tomlPath);

        _log = new Logger(Log, logPath);

        _log.Info($"Initializing {PluginMetadata.PluginName} ({PluginMetadata.PluginVersion})");
        _log.Info("");
        _log.Info("Using standard names");
        _log.Info($"  Log: {PluginMetadata.LogFileName}");
        _log.Info($"  Cfg: {PluginMetadata.ConfigFileName}");
        _log.Info($"  Var: {PluginMetadata.RuntimeVarsName}");
        _log.Info("");
        _log.Info("=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=");
        _log.Info("");
        _log.Info("Loading Configuration...");
        _log.Info("");

        try
        {
            var (state, warnings) = TomlConfigLoader.Load(tomlPath);
            _config = state;
            foreach (var w in warnings) _log.Warn(w);

            if (!configExists)
            {
                try
                {
                    _log.Warn($"Creating {PluginMetadata.ConfigFileName} (default config file)");
                    TomlConfigWriter.Write(tomlPath, state);
                }
                catch (Exception ex)
                {
                    _log.Error($"Could not write {PluginMetadata.ConfigFileName}", ex);
                }
            }

            if (File.Exists(legacyParsedTomlPath))
            {
                try
                {
                    _log.Info($"Removing {PluginMetadata.LegacyParsedConfigFileName} (old parsed file)");
                    File.Delete(legacyParsedTomlPath);
                }
                catch (Exception ex)
                {
                    _log.Error($"Could not remove {PluginMetadata.LegacyParsedConfigFileName}", ex);
                }
            }

            if (File.Exists(legacyRuntimeVarsPath))
            {
                try
                {
                    _log.Info($"Removing {PluginMetadata.LegacyRuntimeVarsName} (old misspelled vars file)");
                    File.Delete(legacyRuntimeVarsPath);
                }
                catch (Exception ex)
                {
                    _log.Error($"Could not remove {PluginMetadata.LegacyRuntimeVarsName}", ex);
                }
            }

            try
            {
                _log.Info($"Creating {PluginMetadata.RuntimeVarsName} (resolved configuration)");
                RuntimeVarsWriter.Write(varsPath, state);
            }
            catch (Exception ex)
            {
                _log.Error($"Could not write {PluginMetadata.RuntimeVarsName}", ex);
            }
        }
        catch (Exception ex)
        {
            _log.Error("Configuration load failed; running with empty defaults.", ex);
            _config = new ConfigState();
            Defaults.ApplyTo(_config);
        }

        _log.Info("");
        _log.Info("=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=");
        _log.Info("");

        _patches = new PatchRegistry(PluginMetadata.PluginGuid, _log);
        _features = new FeatureRegistry();

        // Track 1 (RV1): a tiny probe to prove HarmonyX + Il2CppInterop
        // attach on the live game. Gated by [patches] testpatches; users
        // can flip it off without rebuilding.
        _features.Register(new HarmonyProbeFeature(_log));

        // Runtime introspection driver. No-op unless the user adds
        // [introspect].dump_types or .list_namespaces. Used by
        // `ax-managed find` to peek at live IL2CPP types without
        // recompiling the mod.
        _features.Register(new IntrospectFeature(_log, _config!));

        // Minimal managed analogue of the reference live_debug deployment
        // event hooks. No-op unless [debug] live_query = true.
        _features.Register(new DeploymentEventTraceFeature(_log, _config!));

        // Debug-build-only live command queue. Lets ax-managed submit
        // reflective queries and managed helper calls against the running
        // game without rebuild/relaunch between probes.
        _features.Register(new DevCommandFeature(
            _log,
            _config!,
            Path.Combine(GameFolder, PluginMetadata.DevCommandRequestFileName),
            Path.Combine(GameFolder, PluginMetadata.DevCommandResponseFileName)));

        // Phase B scaffold: one stub per [patches] key. Each stub does a
        // resolve-only survey of the IL2CPP type/method names the C++
        // reference mod hooks (mods/src/patches/parts/*.cc) so we can see
        // up-front, in community_patch.log, which targets survived the
        // latest game update. No behavioural patches are installed yet —
        // those are wired feature-by-feature in Phase C/D.
        _features.Register(new ZoomHooksFeature(_log));
        _features.Register(new PanHooksFeature(_log));
        _features.Register(new UiScaleHooksFeature(_log));
        _features.Register(new ToastBannerHooksFeature(_log, _config!));
        _features.Register(new ChatPatchesFeature(_log, _config!));
        _features.Register(new MiscPatchesFeature(_log));
        _features.Register(new ResolutionListFixFeature(_log));
        _features.Register(new FreeResizeHooksFeature(_log));
        _features.Register(new ImproveResponsivenessHooksFeature(_log));
        _features.Register(new BuffFixHooksFeature(_log, _config!));
        _features.Register(new ObjectTrackerFeature(_log));
        _features.Register(new TempCrashFixesFeature(_log));
        _features.Register(new FleetArrivalHooksFeature(_log));
        _features.Register(new HotkeyHooksFeature(_log, _config!));
        _features.Register(new SyncPatchesFeature(_log));

        if (_features.All.Count == 0)
        {
            _log.Info("No features installed yet (Phase B).");
        }
        else
        {
            _log.Info("Initializing code hooks:");
            var installed = _features.InstallAll(_config!, _patches, _log);
            _log.Info($"Installed {installed} of {_features.All.Count} features ({_patches.AppliedCount} patches applied).");
        }
    }

    public override bool Unload()
    {
        try
        {
            _features?.UninstallAll(_log ?? (ILogger)new NoopLogger());
        }
        catch
        {
            // best effort
        }
        _patches?.Dispose();
        _log?.Dispose();
        return base.Unload();
    }
}
