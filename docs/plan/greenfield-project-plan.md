# Greenfield Project Plan

## Thesis

Rebuild the STFC Community Mod for Windows on a modern IL2CPP managed mod
stack (BepInEx IL2CPP + HarmonyX + Il2CppInterop), reaching behavioural parity
with the existing C++ mod's Windows feature set while shedding the hand-rolled
FFI / detour layers that make per-game-update maintenance fragile.

## Current state summary

- Reference implementation: the C++ Community Patch lineage
  (`Guffawaffle/scmod-legacy`, descended from `netniV/stfc-mod`) — Windows
  DLL, ~140 game type wrappers, ~16 patch families, 14-category sync
  subsystem, ~50 notification categories, ~105 hotkey-mappable game
  functions, ~140 TOML config keys.
- See [`docs/audit/current-mod-functionality-inventory.md`](../audit/current-mod-functionality-inventory.md)
  for the full audit; see [`docs/parity/windows-parity-matrix.md`](../parity/windows-parity-matrix.md)
  for the per-feature mapping.
- Zero of those features are implemented in this rewrite yet.

## Target state summary

- Single BepInEx IL2CPP plugin DLL (`SmarterGPT.CommunityMod.dll`) installed via
  BepInEx's standard plugin folder.
- TOML config compatible with the existing
  `community_patch_settings.toml` so users (and `modconfig.pages.dev`) do not
  have to migrate.
- Same on-disk artefact filenames the user expects: `community_patch.log`,
  `community_patch_settings_parsed.toml`, `community_patch_runtime.vars`.
- Each P0 feature implemented, runtime-verified at least once, and gated by a
  per-subsystem `[patches]` flag.
- Each P1 feature implemented behind a config flag; experimental P2 features
  documented but optional.

## Phased implementation plan

### Phase 1 — Audit + scaffold (this pass)

- Audit current mod (done — see `docs/audit/`).
- Create new repo skeleton (done — this folder).
- Produce planning artefacts (this set of docs).
- **Exit criterion:** a future agent can pick up "implement P0 banner
  suppression" without having to re-discover scope.

### Phase 2 — Bootstrap + config

- Add the BepInEx plugin manifest, `Plugin.cs` entry point, plugin metadata.
- Implement `Config/TomlConfigLoader` with full schema, defaults,
  auto-create, parsed echo, and runtime vars writer.
- Implement `Features/Diagnostics/Logger` writing `community_patch.log`.
- **Exit criterion:** game launches with the plugin loaded; log file appears
  with version + resolved config; `*_parsed.toml` and `*.vars` round-trip.

### Phase 3 — Core patching primitives

- `Core/PatchRegistry` with duplicate-target detection (G3) and per-feature
  enable/disable.
- `Core/FeatureRegistry` with the `[patches]` toggle wiring (B4 / G4).
- `Interop/GameTypes` central type-lookup module.
- One trivial Harmony patch end-to-end (e.g. `TransitionManager` transition
  time U8 — small change, easy to confirm) as a proof of stack.
- **Exit criterion:** transition time is observably affected by config; a
  deliberate broken patch does not take down the rest of the plugin.

### Phase 4 — Feature porting by category (in priority order)

Order chosen so that high user impact comes first and feature dependencies
are respected. Each category has its own slice of the parity matrix.

1. **Input / hotkeys** (H1..H27) — required by most other features.
2. **Camera** (Z1..Z6, P1..P2).
3. **UI scale + window** (U1..U9).
4. **Banners + chat** (HD4, C8, CH1..CH5).
5. **Fleet QoL + escape handling** (F2..F4, Q1..Q3).
6. **Notifications service** (N1..N9, C9).
7. **HUD/cargo + donations + misc QoL** (HD1..HD3, HD5..HD6, U7, Q2,
   Q4..Q8).
8. **Diagnostics extras** (D2 live debug, D7 battle log store).
9. **Sync** (S1..S8) — last because optional and largest standalone scope.

Each category exits when:

- All P0 items in that category have a runtime smoke verification.
- All P1 items have at least a static implementation.
- The `[patches]` toggle for the corresponding subsystem disables it cleanly.

### Phase 5 — Runtime validation + crash hardening

- Drive [`docs/plan/runtime-verification-gaps.md`](runtime-verification-gaps.md)
  to zero or to documented "verified".
- Stress-test long sessions, system transitions, alt-tab, resolution changes,
  fleet-bar churn.
- Confirm that any single patch failure disables only its own feature.

### Phase 6 — Packaging + release prep

- BepInEx-bundled zip, install instructions.
- GitHub Actions release workflow producing `SmarterGPT.CommunityMod.zip` and
  `SHA256SUMS.txt`.
- `docs/install.md` aimed at end users.

## Milestones

| Milestone | What it proves |
|---|---|
| **M1: Plugin loads** (end of Phase 2) | BepInEx + config pipeline are correct |
| **M2: First behavioural patch lands** (end of Phase 3) | Stack can patch the game |
| **M3: Hotkey parity** (end of Phase 4 step 1) | Largest user-facing surface ported |
| **M4: Camera + UI scale parity** (end of Phase 4 steps 2–3) | Core display QoL ported |
| **M5: Banners + chat + fleet QoL parity** (end of Phase 4 steps 4–5) | Daily-use features ported |
| **M6: Notifications parity** (end of Phase 4 step 6) | OS-toast pipeline live |
| **M7: Full P0 + P1 parity** (end of Phase 4) | Rewrite is feature-equivalent |
| **M8: Hardening complete** (end of Phase 5) | Fit for public release |
| **M9: 1.0 release** (end of Phase 6) | Distribution + install story complete |

## Dependencies

- A working BepInEx 6 IL2CPP install pinned to a known version.
- Il2CppInterop assemblies regenerated against the current STFC build
  (Unity Mono / IL2CPP version + game version).
- Access to a current `dump.cs` (already generated in `scmod-legacy` for the
  current STFC build) to identify type and method names.
- `Tomlyn` or `Tommy` TOML parser package.

## Likely blockers

1. **BepInEx 6 IL2CPP version pinning** for a live STFC build — minor
   incompatibilities are common.
2. **Il2CppInterop regeneration cadence** — every game update needs new
   wrappers.
3. **Unity Mono → IL2CPP type renaming** between builds (private fields,
   nested types) — tracked by `Interop/GameTypes`.
4. **Hotkey parser feature parity** — pipe alternates and double-tap timing
   must match exactly or user configs break silently.
5. **Banner type name vocabulary** — the ~33 banner type strings the user
   sees in `disabled_banner_types` must match the existing names exactly.

## Recommended order of operations

1. Bootstrap loads (Phase 2).
2. Config loads + echo file matches input (Phase 2 exit gate).
3. One trivial patch end-to-end (Phase 3 exit gate).
4. Hotkey parser + GameFunction enum (start of Phase 4).
5. Show-screen hotkeys (largest visible surface, validates the registry).
6. Banner suppression (highest user-visible win).
7. Zoom + pan (highest game-impact patch).
8. UI scale + window.
9. Notifications.
10. Sync (last).

## Verifiable statically vs at runtime

| Static (no game) | Runtime-only |
|---|---|
| TOML round-trip, defaults | Whether a patch actually fires |
| Key parser grammar (xUnit) | Whether the patched method's signature still matches |
| GameFunction enum stability | Per-frame perf cost of patches |
| Banner type vocabulary | Whether the OS toast text is human-readable |
| Patch registry duplicate-target detection | Whether IL2CPP type lookups find their target after a game update |
| Config schema compatibility with the live `community_patch_settings.toml` | Whether the live debug channel surfaces useful data |

## Definition of "Windows parity achieved"

- All P0 items in [`docs/parity/windows-parity-matrix.md`](../parity/windows-parity-matrix.md)
  are implemented and runtime-verified.
- All P1 items are implemented (runtime verification optional).
- A user with an existing `community_patch_settings.toml` can drop the new
  plugin in and observe the same behaviour as the old mod for every
  documented config key.
- All `[patches]` toggles disable their subsystem cleanly.
- A single failed patch does not crash the game.
- `community_patch.log`, `community_patch_settings_parsed.toml`, and
  `community_patch_runtime.vars` are produced with the same filenames the old
  mod produces.
