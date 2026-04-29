# Native Coexistence and Managed Companion Gap Audit

> **Current scope.** This doc began as a migration plan for replacing the C++
> fork. Live validation changed that direction. The active target is now hybrid:
> the native Community Patch in `/srv/stfc-mod` remains the daily-driver
> `version.dll` runtime, while **SmarterGPT Community Mod** (`scmod`, this repo)
> grows as a managed companion/control plane.
> It is additive to the existing planning artefacts:
>
> - [docs/audit/current-mod-functionality-inventory.md](../audit/current-mod-functionality-inventory.md) — what the C++ mod does
> - [docs/parity/windows-parity-matrix.md](../parity/windows-parity-matrix.md) — feature-by-feature target landings
> - [docs/plan/rough-roadmap.md](rough-roadmap.md) — phase-by-phase exit criteria
> - [docs/plan/runtime-verification-gaps.md](runtime-verification-gaps.md) — what can only be confirmed in a running game
> - [docs/plan/handoff-summary.md](handoff-summary.md) — top-level orientation
>
> Those docs are the source of truth for *what* and *how*. This doc is the
> source of truth for *which runtime owns which surface, and what protects
> current users from regressing.*

---

## Status snapshot

Current verified posture:

- Native `/srv/stfc-mod` deploys as `version.dll` beside `prime.exe` and owns
  latency-sensitive hooks, hotkeys, and current battle-log JSONL emission.
- Managed `/srv/stfc-guff-port` deploys under
  `BepInEx/plugins/SmarterGPT.CommunityMod` and loads alongside native
  `version.dll` as a passive companion.
- When native `version.dll` is present, managed scmod leaves
  `community_patch.log` and `community_patch_runtime.vars` ownership to the
  native runtime and skips Harmony patch installation unless
  `[control] managed_patch_hooks = true`.
- This guard is not theoretical: enabling native hooks and managed Harmony hooks
  together caused a `coreclr.dll` crash with `AccessViolationException` near
  `BuffService.IsBuffConditionMet`.

Historical scaffold snapshot from the original migration audit:

Per `docs/plan/latest-survey.txt`:

- Plugin loads in BepInEx 6 IL2CPP. ✅ (RV100 verified)
- TOML round-trip works; `community_patch_runtime.vars` regenerated to
  byte-compatible 7192 bytes against the live game. ✅ (RV101–RV104)
- `community_patch.log` written. ✅ (RV103)
- 16 feature stubs registered. **Resolve survey only — no behavioural
  patches yet.** Resolution rate 20/37 IL2CPP targets.
- One real Harmony patch attached (`HarmonyProbeFeature` postfix on
  `TransitionManager.OnEnable`, hit count 1 in current session). ✅ (RV42)
- `DevCommandFeature` scaffold present at
  [src/Features/Diagnostics/DevCommandFeature.cs](../../src/Features/Diagnostics/DevCommandFeature.cs)
  with reserved file names `scmod_control_requests.jsonl` /
  `scmod_control_audit.jsonl`. The public repo only ships the hook point;
  an ignored partial supplies the actual executor.

What remains **managed-companion backlog** vs the native C++ mod (high-level —
see parity matrix for the full ~116-row list):

- Managed hotkey behaviour (H1..H27) if intentionally re-enabled for opt-in
  experiments; native hotkeys are the default runtime.
- Managed zoom/pan behaviour (Z1..Z6, P1..P2) if intentionally re-enabled;
  native camera hooks are the default runtime.
- Managed UI scale + window behaviour (U1..U9) where the managed surface adds
  value without duplicating native hot-path hooks.
- All banner/chat behaviour (HD4, C8..C9, CH1..CH5).
- All notification-service behaviour (N1..N9).
- Managed sync behaviour, including a possible future battle-log JSONL writer.
  The current sidecar lifeline remains native.
- Object-tracker / GC fix (G1) — IL2CPP method resolution currently 0/12,
  game types likely renamed; needs a re-survey before any port.

---

## The lifelines (do not break these)

The C++ fork is currently the only thing on the user's machine producing
two artefacts that downstream tooling consumes. If those two stop being
written, the user's *broader workflow* — not just the mod — goes dark.

### Lifeline 1 — `community_patch_battle_feed.jsonl`

- **Producer (C++ fork):**
  [stfc-mod/mods/src/patches/sync_battle_logs.cc](../../../stfc-mod/mods/src/patches/sync_battle_logs.cc)
  function `append_jsonl_sidecar_event`, gated on
  `Config::sync_sidecar_jsonl`. Writes alongside `prime.exe`.
- **Consumer:** `stfc-mod-sidecar` server. The default feed path is
  hard-coded in
  [packages/server/src/config.ts](../../../stfc-mod-sidecar/packages/server/src/config.ts)
  and the entire log viewer / battle analytics pipeline tails this file.
- **Dependencies the writer pulls in:** protobuf models
  (`Digit.PrimeServer.Models.pb.h`), `ActivatedAbilityManager`,
  `GameWorldManager`, `SpecManager`, the in-process battle-log decoder,
  WinRT apartment init, and the ring-buffer dedupe. All non-trivial.
- **Gap for the C# port:** no analogue exists. Parity matrix tracks the
  decoder as N8 ("Battle log parser", High complexity, High risk) and
  D7 ("Battle log capture file", depends on N8). The *file writer* — the
  one shape the sidecar actually depends on — is not yet broken out as
  its own row; it should be.

**Recommendation:** keep the native JSONL emitter as the default sidecar
lifeline. A managed emitter can still be a first-class companion deliverable,
but it should ship only after byte-compatibility tests prove it can replace the
native file without breaking the sidecar.

### Lifeline 2 — Settings preview UI

- The new sidecar settings page (committed in `stfc-mod-sidecar` as
  `feature/electron-overlay`) reads `community_patch_settings.toml` and
  `community_patch_runtime.vars` from the same game directory. **Both
  files are already produced by the C# port at byte parity** (RV101,
  RV104). This lifeline is already protected.

---

## Right-click lag investigation

Documented user pain point: right-click in the C# port introduces
noticeable lag absent in the C++ fork. The user's stated suspicion ("likely
deeper than JUST right-click lag") is plausible — the symptom is a hot-path
input handler being slowed by Harmony interop overhead or by allocation in
the hot path.

### Candidate code paths (read-only investigation; no fixes yet)

In the current C# port:

- [src/Input/HotkeyDispatcher.cs](../../src/Input/HotkeyDispatcher.cs) —
  per-frame dispatch loop.
- [src/Input/HotkeyRouter.cs](../../src/Input/HotkeyRouter.cs) — routing
  table that runs on every key event (right-click is a `MOUSE2` binding
  in the C++ fork's grammar).
- [src/Input/InputProbe.cs](../../src/Input/InputProbe.cs) — likely a
  diagnostic probe; check whether it's left enabled in default config.
- `src/Patches/` — currently `.gitkeep` only. So the lag is **not** a
  Harmony prefix on a game method; it's purely managed-side input
  handling. That actually narrows the search.

### Likely root causes (in priority order)

1. **Per-event Il2Cpp wrapper allocation.** Touching an Il2Cpp object
   from managed code allocates a wrapper. If a right-click handler walks
   any IL2CPP collection or queries any IL2CPP property per event, the
   GC pressure shows up as input lag. Look for `Il2CppXxx` types created
   inside the dispatch hot path.
2. **Logging on the hot path.** `_log.Info(...)` formats and writes
   synchronously to `community_patch.log`. If the dispatcher logs
   per-event, that alone explains the symptom. Confirm by setting log
   level to `OFF` and re-testing.
3. **Reflection-based handler lookup.** If `HotkeyRouter` resolves
   handlers via reflection per event instead of a pre-built dictionary,
   that's a 1–10 ms regression per click on warm caches and worse on
   cold. The C++ fork uses a flat dispatch table
   ([stfc-mod/mods/src/patches/hotkey_dispatch.cc](../../../stfc-mod/mods/src/patches/hotkey_dispatch.cc));
   the C# port should mirror that with `Dictionary<GameFunction, Action>`.
4. **InputProbe left on by default.** If the probe is logging every
   raw input event (which is its job), disable it once we have a
   replacement diagnostic.

### Suggested experiment (M1)

- Disable `InputProbe` and any hot-path `_log.Info`/`_log.Debug` calls.
- Re-test right-click latency.
- If still slow: profile via `dotnet-trace` against the running game
  process — BepInEx 6 IL2CPP can be attached to. Look for managed
  allocations attributed to `Il2CppInterop.Runtime`.
- If allocations dominate: cache the IL2CPP wrappers once per session
  and re-use; never create them inside the per-event path.

This work belongs in the port's own backlog, not the parity matrix —
adding a tracking row in [docs/plan/runtime-verification-gaps.md](runtime-verification-gaps.md)
as `RV45 — right-click input latency (managed)` is recommended.

---

## Control channel (sidecar → mod)

The sidecar's new Live Toggles view (`stfc-mod-sidecar`
`packages/ui/src/pages/LiveTogglesView.tsx`) currently ships read-only
with the banner "keystroke bridge to game not yet wired." The destination
for that bridge is the C# port, **not** the C++ fork.

Good news: the seam already exists.

- `DevCommandFeature` reserves
  `scmod_control_requests.jsonl` (request) and
  `scmod_control_audit.jsonl` (response/audit) — see
  [src/Bootstrap/Plugin.cs](../../src/Bootstrap/Plugin.cs) constants
  `DevCommandRequestFileName` / `DevCommandResponseFileName`.
- The class is structured as a public hook point with a private partial
  executor — exactly the pattern needed for a security-sensitive command
  registry.

The control-channel design we want to wire to this seam:

- **Transport:** append-only JSONL request file; append-only JSONL
  response/audit file. Mod tails the request file via `FileSystemWatcher`.
  Trust boundary is NTFS ACL — mod never opens a network socket.
- **Schema:** `{ "id": <monotonic int>, "command": "<allowlisted name>",
  "args": { ... }, "issuedAt": <unix ms>, "issuedBy": "<sidecar pid>" }`.
- **Allowlist:** explicit `Dictionary<string, ICommandHandler>` inside
  the mod. No reflection. Unknown commands → audit-rejected, not
  invoked.
- **Rate limit + bounded line size + monotonic id:** belt-and-braces
  against a malicious or runaway sidecar.
- **Default off:** opt-in via `[control_channel].enabled = true` in the
  TOML. Off by default even in the published build.

This belongs as a new feature row, suggest `CC1..CCn` in the parity
matrix, with explicit P0 ranking *for the port itself* but P2 from the
C++-fork-parity standpoint (the fork has no equivalent — this is a
greenfield capability that exists only because the rewrite makes it
cheap).

---

## Recommended migration order

The parity matrix already orders by feature category. This is the
ordering by *user-visible regression risk*, which is different.

### M0 — Audit (this doc)

- Read existing planning artefacts. ✅
- Cross-reference against live C++ fork. ✅
- Identify lifelines, right-click lag plan, control-channel seam. ✅
- **No code commits yet. User reviews first.**

### M1 — Stable hybrid baseline

- Native `version.dll` remains installed and owns hotkeys/action routing.
- Managed scmod loads through BepInEx and confirms passive companion mode in
  `BepInEx/LogOutput.log`.
- `axf run scmod cycle --json` and `axf run stfc-mod cycle --json` both report
  the correct runtime owner instead of fighting over `community_patch.log`.
- Any managed hot-path work remains behind explicit flags and gets a validation
  recipe before it is tested live.

### M2 — Sidecar lifeline (battle-log JSONL)

- Keep `community_patch_battle_feed.jsonl` native-owned until a managed writer
  is proven byte-compatible.
- The sidecar should consume the feed without caring whether native or managed
  produced it, but the producer switch must be deliberate and test-backed.
- The current decoder branch in `/srv/stfc-mod` is therefore operationally
  important, not legacy dead code.

### M3 — Control plane (sidecar → managed companion)

- Implement `Features/ControlChannel/` against the existing
  `DevCommandFeature` seam.
- Wire sidecar Phase 1: `POST /api/control/queue`, `GET /api/control/audit`,
  Live Toggles buttons flip from "queued" to "applied".
- Off by default, opt-in via TOML, and limited to allowlisted settings,
  diagnostics, and explicit user actions. It is not a gameplay automation
  channel.

### M4+ — Managed experiments (parallelizable)

- Walk the parity matrix as a coverage/backlog matrix, not as a mandate to move
  ownership away from native.
- Hot-path features need a perf budget, UI stability check, and a duplicate-hook
  check before any live test.
- If a managed feature duplicates native behavior, it stays opt-in unless there
  is a clear reason to change ownership.

### M∞ — Ownership review

- Periodically review which surfaces native, managed, and sidecar should own.
- Sunset only obsolete forks or experiments. Do not sunset the active native
  hot-path runtime unless a future implementation proves equal or better under
  real hitch, crash, and usability testing.

---

## Open questions for the maintainer

1. **Is `sync_sidecar_jsonl` always-on for you?** If yes, M2 is on the
   critical path. If you can run without the sidecar feed for a while,
   M2 can slip behind M3.
2. **Coexistence acceptable?** Are you willing to run *both* mods
   simultaneously during M2 (one for everything, one for just the
   sidecar feed), or is "one mod at a time" a hard constraint?
3. **Control-channel default state in published builds.** The
   recommendation above is "off by default". Confirm.
4. **Does the right-click lag reproduce with `community_patch.log`
   verbosity at `OFF`?** That single experiment cuts the candidate
   list in half.
5. **Should the `SyncPatchesFeature` stub be split now** into
   "sidecar JSONL writer" (M2, P0 for migration) and "spocks.club
   posting" (S1..S8, P2)? They have very different risk profiles.
