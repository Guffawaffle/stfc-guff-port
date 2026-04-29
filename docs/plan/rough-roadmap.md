# Rough Roadmap

> **Current status:** Historical full-port roadmap. Use this as a coverage and
> backlog reference, not as a directive to replace native hot-path ownership.
> Current runtime ownership is documented in
> [Hybrid Runtime Strategy](../architecture/hybrid-runtime-strategy.md): native
> `version.dll` owns latency-sensitive hooks; managed scmod is a companion by
> default.

A practical checkpoint roadmap, paired with the parity matrix IDs. Each phase
ends with an exit criterion; do not move on without meeting it.

---

## Phase A — Audit and scaffold

**Goals**

- Capture every audited feature in
  [`docs/audit/current-mod-functionality-inventory.md`](../audit/current-mod-functionality-inventory.md).
- Map every feature in [`docs/parity/windows-parity-matrix.md`](../parity/windows-parity-matrix.md).
- Stand up the empty solution with the correct folder layout.

**Expected outputs**

- All planning docs in `docs/`.
- `src/SmarterGPT.CommunityMod.csproj` skeleton building empty.
- This `README.md`.

**Risks**

- Missed scope — mitigated by the inventory's ~116 itemised entries.

**Exit criterion**

- A future agent can pick a parity-matrix row and start coding without going
  back to read the C++ source first.

---

## Phase B — Bootstrap and config

**Goals (parity IDs B1, B2, B3, B4, C1..C5, D1, G4)**

- BepInEx plugin loads in the game.
- TOML config loads with full schema; defaults populate every missing key.
- Echo `*_parsed.toml` and `community_patch_runtime.vars` produced.
- File logger writes `community_patch.log`.
- `[patches]` toggles already wired (even with no real features behind them).

**Expected outputs**

- `src/Bootstrap/Plugin.cs` real entry point.
- `src/Config/*` loader, defaults, writers.
- `src/Features/Diagnostics/Logger.cs`.
- `src/Core/FeatureRegistry.cs` enabled-state plumbing.

**Risks**

- BepInEx 6 IL2CPP version mismatch with the current STFC build.
- TOML schema drift would break `modconfig.pages.dev` users — guard with a
  golden TOML round-trip test.

**Exit criterion**

- Game launches, plugin appears in BepInEx log.
- `*_parsed.toml` exactly matches a hand-validated reference.
- `community_patch.log` contains version + resolved config + "no features
  installed yet" line.

---

## Phase C — Core patching primitives

**Goals (parity IDs B3, G3, G4 + first real Harmony patch)**

- `Core/PatchRegistry` with duplicate-target detection.
- `Core/FeatureRegistry` honouring `[patches]` flags.
- `Interop/GameTypes` central type-lookup module.
- One end-to-end patch (recommended: U8 transition timing — small change,
  easy to confirm visually).

**Expected outputs**

- `src/Core/PatchRegistry.cs`, `src/Core/FeatureRegistry.cs`,
  `src/Core/IFeature.cs`, `src/Core/IPatch.cs`.
- `src/Interop/GameTypes.cs`.
- `src/Patches/TransitionManagerPatches.cs`.

**Risks**

- HarmonyX + Il2CppInterop integration friction. Budget time, do not push
  through silently — document any version gymnastics in `docs/install.md`.

**Exit criterion**

- Setting `transition_time` to a high value visibly slows transitions in
  game; setting it to default restores normal behaviour.
- Disabling the corresponding `[patches]` toggle reverts the patch on next
  load.
- Deliberately breaking that patch's target lookup leaves the rest of the
  plugin loading.

---

## Phase D — Managed experiments by category

The original text below says "feature porting" because it was written for a
full managed rebuild. In the current architecture, each row should first answer
an ownership question: native default, managed companion feature, or managed
opt-in experiment.

Drive each category to "P0 done + P1 implemented + smoke verified", in this
order:

### D.1 Input / hotkeys (parity IDs H1..H27, G2)

**Goals:** key parser, GameFunction enum, binding profiles, hotkey service,
fleet select, action router, log-level handler, quit handler.

**Risks:** the parser must accept the existing TOML grammar exactly; cover
with xUnit tests against actual TOML strings copied from the live config.

**Exit criterion:** every hotkey listed in `[shortcuts]` does what its config
comment says.

### D.2 Camera (Z1..Z6, P1..P2)

**Goals:** zoom presets, default zoom, max zoom, keyboard zoom speed, pan
momentum + falloff, navigation pan fix.

**Risks:** zoom code touches a per-frame method; perf must be measured.

**Exit criterion:** all five zoom presets snap correctly; pan feels identical
to old mod; perf headroom verified.

### D.3 UI scale and window (U1..U9)

**Goals:** scale services, borderless fullscreen, free resize, expanded
resolution list, transition timing (already done in Phase C), cursor
visibility.

**Risks:** Win32 window manipulation can race the game's own window
management; isolate behind `Features/UI/WindowService` with feature-flagged
fallback.

**Exit criterion:** scale up/down hotkeys behave identically; borderless
fullscreen toggles cleanly; resolution list grows when `show_all_resolutions`
is true.

### D.4 Banners and chat (HD4, C8, C9, CH1..CH5)

**Goals:** banner suppression by type, banner→OS toast routing, galaxy/veil
chat removal, chat side-panel hotkeys.

**Risks:** banner type vocabulary must match the existing ~33 strings;
mismatched strings silently disable nothing.

**Exit criterion:** every banner-type string from the existing
`disabled_banner_types` list works; OS toast appears for whitelisted types.

### D.5 Fleet QoL and escape handling (F2..F4, Q1..Q3)

**Goals:** action queue, recall/repair routing, ESC dismisses pre-scan
viewers, skip reveal sequence, escape exit suppression with double-tap
window.

**Risks:** ESC interactions touch many UI controllers; isolate via single
`EscapeHandler` chain-of-responsibility.

**Exit criterion:** ESC dismisses viewers without quitting; double-tap exits;
chest reveal is skipped end-to-end.

### D.6 Notifications service (N1..N9, C9)

**Goals:** master switch, per-category toggles, battle log parser, fleet bar
observer, generic notification service, OS toast bridge.

**Risks:** "experimental" categories may show raw placeholder text — preserve
that boundary, do not silently fix it.

**Exit criterion:** victory/defeat notifications fire reliably; experimental
categories are clearly behind a single experimental flag.

### D.7 HUD/cargo, donations, misc QoL (HD1..HD3, HD5..HD6, U7, Q2, Q4..Q8)

**Goals:** show-cargo-by-default toggles, donation slider extender, inventory
slot management, bundle shop fixes, expanded resolution list, exit-on-collect,
gated experimental keys, preview gating.

**Exit criterion:** each toggle's TOML key flips behaviour as documented.

### D.8 Diagnostics extras (D2, D7)

**Goals:** AX live-debug channel scaffold, battle log store with dedupe.

**Exit criterion:** live debug channel can be probed when enabled; battle log
store does not duplicate previously-sent entries.

### D.9 Sync (S1..S8)

**Goals:** 14-category opt-in posting via `HttpClient`; multi-target config
support; SSL verify; debug/logging sub-keys.

**Risks:** highest scope of any single category; only attempt after all P0
features are stable.

**Exit criterion:** at least one target endpoint receives expected payloads
for at least one category, with verifiable JSON shape.

---

## Phase E — Runtime validation and crash hardening

**Goals**

- Drive `docs/plan/runtime-verification-gaps.md` to zero or to documented
  "verified".
- Validate that any single feature fault disables only itself.
- Long-run sessions, alt-tab, resolution change, system transitions, fleet
  bar churn.

**Expected outputs**

- A short `docs/runtime-test-log.md` with date-stamped pass/fail entries.
- Any necessary safety patches in `Core/PatchRegistry`.

**Risks**

- Hot-path patches (per-frame) may introduce frame-time regressions.

**Exit criterion**

- No remaining P0 runtime gap is open.
- Plugin survives a 4-hour play session without crashing the game.

---

## Phase F — Packaging and release prep

**Goals**

- `docs/install.md` for end users.
- GitHub Actions release workflow producing `SmarterGPT.CommunityMod.zip` and
  `SHA256SUMS.txt`.
- Tagged 1.0 release.

**Expected outputs**

- `tools/build/release.ps1`.
- `.github/workflows/release.yml`.
- README updates pointing users at Releases.

**Risks**

- BepInEx version pinning — install instructions must be exact.

**Exit criterion**

- A tester can install the released zip + BepInEx into a fresh game folder
  and reach the same daily-use behaviour as the old mod.
