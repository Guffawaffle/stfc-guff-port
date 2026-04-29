# Handoff Summary

> **Historical note (April 2026):** this document was authored under the
> project's working name `stfc-guff-port`, before it was rebranded to
> **SmarterGPT Community Mod** (`scmod`). Identifier names below have been
> updated to reflect the current naming; everything else is preserved as
> originally written.

> Read this first. Then read the audit, then the parity matrix, then the
> architecture decision.

> **Current direction:** this handoff predates the hybrid pivot. The managed
> repo is no longer expected to replace the native Community Patch as the
> default hot-path runtime. Read
> [Hybrid Runtime Strategy](../architecture/hybrid-runtime-strategy.md) before
> following any implementation order below.

## What I audited

The full source tree of the C++ Community Patch lineage
(`Guffawaffle/scmod-legacy`, descended from `netniV/stfc-mod`), the live
`community_patch_settings.toml` from the user's game folder (~140 keys,
authoritative shape), `README.md`, `INSTALL.md`, `KEYMAPPING.md`, `xmake.lua`
build files, and the entire `mods/src/` source tree (~140 prime/ headers,
16 patch families, IL2CPP FFI layer, config, and utility code).
Cross-referenced cached repo memory at
`/memories/repo/stfc-mod-architecture.md` and `/memories/repo/build-workflow.md`
for ground-truth facts already verified earlier.

The audit identified **~116 distinct trackable items** across **15 feature
families** and **~140 TOML config keys**. Every item is mapped in the parity
matrix; nothing was silently dropped.

## What repo I created

**Repository:** [`Guffawaffle/scmod`](https://github.com/Guffawaffle/scmod)
(originally created under the working name `stfc-guff-port`).

Local git repo, initialized on `main`, **not** pushed anywhere yet (publishing
is a later, deliberate step — see Q30 in
[`open-questions-and-assumptions.md`](open-questions-and-assumptions.md)).

## Files created

```
README.md
.gitignore
docs/build-and-run.md
docs/architecture/rewrite-architecture-decision.md
docs/audit/current-mod-functionality-inventory.md
docs/parity/windows-parity-matrix.md
docs/plan/greenfield-project-plan.md
docs/plan/handoff-summary.md           (this file)
docs/plan/open-questions-and-assumptions.md
docs/plan/rough-roadmap.md
docs/plan/runtime-verification-gaps.md
src/SmarterGPT.CommunityMod.csproj
src/Bootstrap/Plugin.cs
src/Config/ModConfig.cs
src/Core/FeatureRegistry.cs
src/Core/IFeature.cs
src/Core/PatchRegistry.cs
src/Features/Diagnostics/ILogger.cs
src/Features/Camera/.gitkeep
src/Features/Input/.gitkeep
src/Features/UI/.gitkeep
src/Interop/GameTypes.cs
src/Patches/.gitkeep
src/Utilities/.gitkeep
artifacts/.gitkeep
tests/.gitkeep
tools/analysis/.gitkeep
tools/build/.gitkeep
```

## Architecture chosen at scaffold time

Windows-only BepInEx 6 IL2CPP plugin in C# / .NET 6. The original plan used
game-side patching via HarmonyX over Il2CppInterop-generated wrappers. That
remains valid for opt-in managed experiments, but the current default is
passive companion mode when native `version.dll` is present. Config remains
byte-compatible with `community_patch_settings.toml`; in hybrid mode the native
runtime owns `community_patch.log` and `community_patch_runtime.vars` while the
managed companion reports boot state through `BepInEx/LogOutput.log`.
See [`rewrite-architecture-decision.md`](../architecture/rewrite-architecture-decision.md).

## Feature categories discovered (counts, not vague labels)

1. Bootstrap / load — **5** items (B1..B5)
2. Configuration — **9** items (C1..C9)
3. Hotkey / input — **27** items (H1..H27, including ~105 named
   `GameFunction` enum values aggregated as H26 and ~25 `show_*` hotkeys
   aggregated as H24)
4. Camera + pan — **8** items (Z1..Z6, P1..P2)
5. UI scale + window — **9** items (U1..U9)
6. HUD / cargo / overlays — **6** items (HD1..HD6)
7. Chat overrides — **5** items (CH1..CH5)
8. Notifications service — **9** items (N1..N9)
9. Fleet QoL — **5** items (F1..F5)
10. Quality-of-life UX — **9** items (Q1..Q9)
11. Diagnostics — **7** items (D1..D7)
12. Data sync — **8** items (S1..S8)
13. Safety / guardrails — **5** items (G1..G5)
14. Distribution / install — **4** items (I1..I4)

Plus ~50 individual notification opt-in keys and ~80 individual hotkey
binding keys captured in the audit's TOML inventory.

## Top 5 parity risks

1. **Hotkey grammar parity (H6, H7, H8, H27).** Pipe-separated alternates
   like `MOUSE1|MOUSE2`, modifier composition, and double-tap timing are
   load-bearing for user TOMLs. A mistake here breaks every existing user
   config silently.
2. **Banner type vocabulary (HD4, C8, RV4).** `disabled_banner_types` and
   `notify_banner_types` rely on a known vocabulary of ~33 strings. The
   game can rename these between updates; we need a runtime self-audit that
   logs the vocabulary actually emitted.
3. **TOML schema lock-in (Q2, RV101, RV102, I4).** We must keep the schema
   byte-compatible with `modconfig.pages.dev`. That precludes "improving"
   awkward keys.
4. **Hot-path patches (RV40, RV41, Z6, U4).** `NavigationZoom::Update`,
   `ScreenManager::Update`, and `TransitionManager` hooks run per frame;
   HarmonyX overhead must be measured before we conclude parity.
5. **BepInEx 6 IL2CPP version pin (Q1, RV100).** BepInEx 6 IL2CPP is
   actively evolving. A single bad version pin can make the whole plugin
   refuse to load in the user's game folder.

## Recommended first 3 implementation steps

1. **Phase B exit** — get the plugin loading in BepInEx with full TOML
   round-trip. Ship `community_patch.log` writing, `*_parsed.toml`, and
   `*.vars` exactly as the old mod does. No game-side patches yet. This
   single milestone validates the whole stack and the schema.
2. **Phase C exit** — implement `Core/PatchRegistry`,
   `Core/FeatureRegistry`, `Interop/GameTypes`, and **one** real Harmony
   patch end-to-end. Recommended target: `transition_time` (audit U8) — a
   small change that is visually obvious and exercises every layer.
3. **Phase D.1** — port the hotkey subsystem (parity matrix H1..H27), most
   importantly the parser. The parser must accept the existing TOML grammar
   exactly; cover with xUnit tests using strings copied from the live config.
   This unblocks every other feature category that has a hotkey surface.
