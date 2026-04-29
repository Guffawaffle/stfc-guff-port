# Open Questions and Assumptions

Items that are **unresolved** or **assumed**, paired with the best current
hypothesis and a way to validate later. These do not block phase 1; they exist
so we do not lose them.

---

## Stack and tooling

### Q1 — Which BepInEx 6 IL2CPP build to pin against the current STFC release?

- **Why it matters:** BepInEx 6 IL2CPP is in active development; pre-release
  builds drift.
- **Current pin (Phase B, see `src/SmarterGPT.CommunityMod.csproj`):**
  - `BepInEx.Unity.IL2CPP` `6.0.0-be.725`
  - `BepInEx.PluginInfoProps` `2.1.0`
  - `Il2CppInterop.Common` / `Il2CppInterop.Runtime` `1.5.0-ci.620`
  - `HarmonyX` `2.13.0` (used indirectly via BepInEx)
  - `Tomlyn` `0.17.0`
- **Status:** Builds clean. NOT yet runtime-verified against a live STFC
  load — see RV100. Bumping any of these requires a paired runtime check.
- **How to validate end-to-end:** Drop the built DLL into `BepInEx/plugins/`
  on a clean game install, launch, and confirm the plugin appears in
  BepInEx's own log and `community_patch.log` is created.

### Q2 — Tomlyn vs Tommy for TOML parsing?

- **Why it matters:** Must round-trip user configs from `modconfig.pages.dev`
  exactly.
- **Decision (Phase B):** Tomlyn `0.17.0`. Pinned in `src/SmarterGPT.CommunityMod.csproj`.
  Loads via `Toml.TryToModel`, flattened by `TomlConfigLoader` into the
  `ConfigState` dict; written back by `RuntimeVarsWriter`.
- **Status:** Builds. Round-trip against the live `community_patch_settings.toml`
  not yet verified at runtime — see RV101/RV102.

### Q3 — Do we need protobuf in the managed companion?

- **Why it matters:** It is a major dependency in the native mod, but the
  managed companion should avoid inheriting it unless a sidecar/control-plane
  feature needs it.
- **Best hypothesis:** No for managed companion work — the current native
  runtime can keep owning battle-log/protobuf-heavy surfaces until a managed
  producer is proven byte-compatible.
- **How to validate:** Inspect a request against `spocks.club` ingress and
  confirm content-type and shape.

### Q4 — Is `Il2CppInterop` regeneration stable across game updates?

- **Why it matters:** Drives our maintenance cadence.
- **Best hypothesis:** Yes for type names, less so for private fields.
- **How to validate:** Regenerate against two consecutive game builds and
  diff.

## Schema and config

### Q10 — Are there any TOML keys we have missed in the inventory?

- **Why it matters:** Silent drop = silent regression for users.
- **Best hypothesis:** The audit captured every key in the live TOML (~140);
  there may be additional keys in `defaultconfig.h` not in the live file.
- **How to validate:** Diff `defaultconfig.h` against the live TOML key list.

### Q11 — Should `auto_confirm_discovery` (Q9) be retained for forward
compatibility?

- **Why it matters:** Annotated unused but exists in user TOMLs.
- **Best hypothesis:** Read it, log a deprecation warning, ignore the value.
- **How to validate:** Decide explicitly during Phase B.

### Q12 — How do we resolve `show_events` and `show_system` both bound to
`SHIFT-E` in the live TOML?

- **Why it matters:** Two GameFunctions cannot share an actual key trigger.
- **Best hypothesis:** The user's TOML has a typo and one should be unbound;
  do not silently rebind in the rewrite.
- **How to validate:** Surface a warning in the parsed echo file noting the
  collision.

## Patch surface

### Q20 — Is the GC-liveness object-tracker fix (G1) still necessary under
HarmonyX?

- **Why it matters:** Saves complexity if not.
- **Best hypothesis:** Probably not — HarmonyX does not manually allocate
  IL2CPP objects.
- **How to validate:** Run without it, watch for the original crash signature.

### Q21 — Which menu/screen types power the ~25 `show_*` hotkeys?

- **Why it matters:** They are the largest single batch of patch targets.
- **Best hypothesis:** Existing `mods/src/prime/*ViewController*.h` and
  `*ViewerWidget*.h` enumerate every target; map 1:1 in `Interop/GameTypes`.
- **How to validate:** Cross-reference the live `dump.cs` and the existing
  prime headers; produce a single mapping table.

### Q22 — Does `TransitionManager` still have `Awake` and `OnEnable` as the
right hook points?

- **Why it matters:** Used as the proof-of-stack patch in Phase C.
- **Best hypothesis:** Yes, given the old mod hooks them today.
- **How to validate:** Look up the symbol in `dump.cs`.

### Q23 — Which surfaces should be native-owned rather than HarmonyX-owned?

- **Why it matters:** The question is no longer whether managed code *can*
  patch a target. The question is whether it should own that target while the
  native `version.dll` runtime is active.
- **Best hypothesis:** Latency-sensitive per-frame/input surfaces remain
  native-owned by default. Managed Harmony hooks stay opt-in experiments.
- **How to validate:** Before enabling a managed hook, check native ownership,
  perf budget, UI stability, and duplicate-hook crash risk.

## Distribution and install

### Q30 — Do we ship BepInEx alongside the plugin or rely on the user
installing it?

- **Why it matters:** Affects install UX.
- **Best hypothesis:** Ship a bundled zip with a known-good BepInEx version
  pinned, plus separate "advanced" install instructions.
- **How to validate:** Try fresh install on a clean game folder.

### Q31 — How should users understand native `version.dll` plus BepInEx plugin
coexistence?

- **Why it matters:** The default install is now two runtimes with different
  jobs, not a replacement of one by the other.
- **Best hypothesis:** Explain it as native Community Patch for in-game hot
  paths, managed scmod for companion/control-plane work, and sidecar for
  external UI. The managed plugin should visibly report passive mode when
  `version.dll` is present.
- **How to validate:** First-tester feedback plus `axf run scmod postflight
  --json` showing BepInEx boot and `axf run stfc-mod log-boot --json` showing
  native hooks.

### Q32 — Can we keep `community_patch.log`,
`community_patch_settings.toml`, `community_patch_settings_parsed.toml`, and
`community_patch_runtime.vars` at the **same paths** the old mod uses?

- **Why it matters:** Existing tooling and user habits.
- **Best hypothesis:** Yes — write to the game folder regardless of where the
  plugin lives.
- **Status:** Verified 2026-04-21 on first in-game plugin load. Logger writes
  `community_patch.log` to `Paths.GameRootPath` and `RuntimeVarsWriter` writes
  `community_patch_runtime.vars` next to it. `*_parsed.toml` echo not yet
  implemented (C4 in parity matrix).

### Q33 — How do we deal with the Il2CppInterop cold-start cost on the user's first launch (and on every game patch)?

- **Why it matters:** First launch after install or after a Scopely game
  update triggers BepInEx's `Il2CppInteropGen` which dumps the entire
  `GameAssembly.dll` into managed proxy assemblies. Observed cost on this
  machine: ~25 s wall time, hundreds of MB written under `BepInEx/interop/`.
  Subsequent launches reuse the cache (fingerprint of `GameAssembly.dll`)
  and pay no cost.
- **Best hypothesis (plan, not yet implemented):**
  1. Ship pre-generated interop assemblies in the release zip, keyed by
     game build version, so the first launch on a known game build is
     instant.
  2. Provide an opt-in override (env var or TOML key) so the user can force
     `Il2CppInteropGen` to run anyway — both as an escape hatch when the
     shipped cache is stale and to cover the case where the maintainer
     hasn't published a cache for a brand-new game build yet.
  3. Surface a single early `Plugin.Load()` info line that prints
     "Generating IL2CPP interop assemblies (one-time, ~30s)" so the user
     knows the game hasn't hung.
- **Status:** Not implemented. Acceptable for personal use right now;
  revisit before any wider distribution.
- **How to validate:** Stage a release zip with a pre-generated cache,
  install onto a clean game folder, launch, confirm `LogOutput.log` reuses
  the cache rather than running the full `Il2CppInteropGen` block.

## Notifications

### Q40 — Do "experimental" notification categories (N6) actually need to
ship in 1.0?

- **Why it matters:** They are documented as showing raw placeholder text.
- **Best hypothesis:** Keep the config keys for compatibility; gate behind a
  single experimental switch; do not enable any by default.
- **How to validate:** Confirm in the parsed echo file that they remain off.

### Q41 — How do we surface OS toasts on Windows now that we are .NET 6?

- **Why it matters:** Old mod likely uses WinRT directly.
- **Best hypothesis:** Use `Microsoft.Toolkit.Uwp.Notifications` or a small
  WinRT P/Invoke wrapper.
- **How to validate:** Trigger a known notification in a debug build.

## Sync

### Q50 — Is the spocks.club ingress endpoint stable enough to target?

- **Why it matters:** It is the only documented sync target.
- **Best hypothesis:** Yes, but make the target list user-editable as the
  existing `[sync.targets.*]` already supports.
- **How to validate:** Try a single small payload during Phase D.9.

### Q51 — Should we preserve `patch_battlelogs_sent.json` for dedupe?

- **Why it matters:** Avoids re-sending battle logs across mod versions.
- **Best hypothesis:** Yes — read on first load, treat unknown entries as
  already sent until user opts in.
- **How to validate:** First-run migration test.
