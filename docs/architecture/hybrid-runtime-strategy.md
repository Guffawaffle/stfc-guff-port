# Hybrid Runtime Strategy

## Decision

SmarterGPT Community Mod remains the BepInEx/managed repository, but it is no
longer treated as a mandatory full replacement for the native hot path.

Default posture:

- Managed/BepInEx owns companion features: diagnostics, battle-log capture,
  local control-plane integration, sidecar APIs, notifications, settings, and
  other non-frame-critical orchestration.
- Native C++/SPUD remains the performance baseline for latency-sensitive input
  routing and per-frame action handling.
- The managed input router is available for parity work and experiments only
  when explicitly enabled with `[control] managed_input_router = true`.
- When the native Windows proxy `version.dll` is present, managed Harmony patch
  installation is disabled by default. This avoids duplicate native/managed
  hooks on the same IL2CPP methods.

## Why

The managed port proved useful for introspection and high-level features, but
live validation also showed that IL2CPP reflection and Harmony hooks can add
visible hitching in the most sensitive input paths. Several hostile-action costs
were reduced successfully, but remaining stalls moved into broader game/UI paths
such as fleet-bar selection and chat routing. Continuing to optimize the same
managed hot path has diminishing returns and higher regression risk.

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