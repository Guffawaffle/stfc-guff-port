# Hybrid Runtime Strategy

## Decision

SmarterGPT Community Mod remains the BepInEx/managed repository, but it is no
longer treated as a mandatory full replacement for the native hot path.

Default posture:

- Native C++/SPUD remains the default runtime for latency-sensitive input
  routing, per-frame action handling, and current battle-log emission.
- Managed/BepInEx owns companion features where it is a good fit: diagnostics,
  safe local control-plane integration, sidecar APIs, settings helpers,
  observability, and other non-frame-critical orchestration.
- The managed input router is available for parity work and experiments only
  when explicitly enabled with `[control] managed_input_router = true`.
- When the native Windows proxy `version.dll` is present, managed Harmony patch
  installation is disabled by default. This avoids duplicate native/managed
  hooks on the same IL2CPP methods.

## Topology

There are three cooperating pieces:

| Piece | Repo | Runtime role |
|---|---|---|
| Native Community Patch | `/srv/stfc-mod` | Active in-game runtime, deployed as `version.dll` beside `prime.exe`; owns hotkeys, low-latency action routing, native hooks, and the current battle-log JSONL feed. |
| Managed scmod companion | `/srv/stfc-guff-port` | BepInEx plugin under `BepInEx/plugins/SmarterGPT.CommunityMod`; loads alongside the native mod, but stays passive by default when `version.dll` is present. Future managed work should focus on diagnostics, safe local control surfaces, and non-hot-path orchestration. |
| Sidecar | `/srv/stfc-mod-sidecar` | External Electron/Node UI and service layer. It reads files/local APIs emitted by the mod stack, presents overlays/log viewers/settings, and may issue explicit user-driven control requests. It does not inject into STFC. |

The default data/control flow is:

1. STFC loads BepInEx through `winhttp.dll` and the native Community Patch
   through `version.dll`.
2. The native patch owns `community_patch.log`, `community_patch_runtime.vars`,
   hotkeys, frame hooks, and battle-log JSONL emission.
3. The managed plugin sees `version.dll`, logs to `BepInEx/LogOutput.log`, and
   skips managed Harmony patches unless `[control] managed_patch_hooks = true`.
4. The sidecar consumes stable files such as `community_patch_battle_feed.jsonl`
   and can grow toward a local, allowlisted control plane. Control-plane means
   settings, diagnostics, and explicit user actions, not background gameplay
   automation.

## Why

The managed port proved useful for introspection and high-level features, but
live validation also showed that IL2CPP reflection and Harmony hooks can add
visible hitching in the most sensitive input paths. Several hostile-action costs
were reduced successfully, but remaining stalls moved into broader game/UI paths
such as fleet-bar selection and chat routing. Continuing to optimize the same
managed hot path has diminishing returns and higher regression risk.

We also learned that Harmony and native detours are separate patching worlds.
HarmonyX can coordinate multiple managed patches, but it cannot know that a
native SPUD hook already owns the same IL2CPP target. A hybrid deploy with both
native `version.dll` hooks and managed Harmony hooks enabled crashed `prime.exe`
in `coreclr.dll`; `BepInEx/ErrorLog.log` showed `AccessViolationException` near
`BuffService.IsBuffConditionMet`. That is why native detection and the default
managed-patch guard are part of the architecture, not a temporary workaround.

## Operational Rules

- Keep managed hot-path features default-off.
- Do not add new per-frame or lifecycle hooks unless they are behind a config
  flag and have a validation recipe.
- Prefer managed code for data capture, diagnostics, control-plane commands,
  sidecar integration, and user-facing observability.
- Prefer native/SPUD for actions that run on every frame or on primary combat
  input.
- If a managed hot-path feature is reintroduced, validate it against both hitch
  timing and downstream UI stability before making it default-on.
- Do not run native C++ hooks and managed Harmony hooks against the same target
  methods unless the test is intentionally exercising that collision surface.
- When validating hybrid mode, read native boot and hook state from
  `community_patch.log`, and read managed companion boot from
  `BepInEx/LogOutput.log`.

## Current Flags

`[control] managed_input_router = false` is the default.

`[control] managed_patch_hooks = false` is the default native-coexistence
setting. When `version.dll` exists beside `prime.exe`, the managed plugin loads
but does not install Harmony patches unless this flag is set to true.

When false, the following managed hot-path support is skipped even if the
corresponding `[patches]` entries are true:

- `hotkeyhooks`: the `ScreenManager.Update` managed hotkey prefix/router.
- `objecttracker`: object-viewer lifecycle tracking used to feed managed input
  routing caches.

This keeps the repo useful as the managed companion while avoiding known-risk
latency-sensitive hooks in the default runtime.