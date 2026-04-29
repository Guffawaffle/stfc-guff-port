# Windows Parity Matrix

> **Current status:** Coverage/backlog matrix, not a replacement checklist.
> The matrix still helps track what the native Community Patch can do and what
> managed scmod has explored, but P0 no longer means "must be managed before
> daily use." Native `version.dll` owns hot paths by default; managed entries
> should be read as companion work or opt-in experiments unless explicitly
> reassigned. See
> [Hybrid Runtime Strategy](../architecture/hybrid-runtime-strategy.md).

Maps every audited feature in
[`docs/audit/current-mod-functionality-inventory.md`](../audit/current-mod-functionality-inventory.md)
to its target landing zone in this rewrite.

> **IDs** correspond to the audit doc (`B1`, `H1`, `Z1`, etc.).
> **Priority**: Historical priority from the full-port plan. In hybrid mode,
> P0 means "important native capability / high-value managed coverage," not
> "must move into managed scmod before daily use." P1 = useful companion or
> release hardening work; P2 = nice to have or experimental.
> **Parity type**: `Exact` (same TOML key + same observable behaviour),
> `Behavioural` (same outcome, different impl), `Redesign` (same user goal,
> different shape).
> **Status**: early rows retain historical values from the original full-port
> plan. Prefer current validation docs and git history for live runtime status.

---

## P0 — Bootstrap and core surface

| ID | Feature | Target area | Parity | Complexity | Risk | Deps | Status |
|---|---|---|---|---|---|---|---|
| B1 | Auto-load on game start | `Bootstrap/` (BepInEx plugin manifest) | Redesign | Low | Low | BepInEx IL2CPP installed in game | done (verified 2026-04-21) |
| B2 | Process / target filter | `Bootstrap/` BepInEx target config | Redesign | Low | Low | BepInEx config | done (verified 2026-04-21, BepInEx attaches via `winhttp.dll` proxy in game folder; no other host loads the plugin) |
| B3 | Patch installer orchestration | `Core/PatchRegistry` + `Core/FeatureRegistry` | Behavioural | Med | Med | HarmonyX | scaffolded (no features registered yet) |
| B4 | Per-subsystem enable flags | `Config/ModConfig` `[patches]` block | Exact | Low | Low | Config loader | done (verified 2026-04-21, `FeatureRegistry.InstallAll` reads `[patches].<id>`) |
| C1 | Load `community_patch_settings.toml` | `Config/TomlConfigLoader` | Exact | Low | Low | Tommy/Tomlyn | done (verified 2026-04-21) |
| C2 | Hardcoded defaults | `Config/Defaults` | Exact | Low | Low | — | done (verified 2026-04-21) |
| C3 | Auto-create empty TOML | `Config/TomlConfigLoader` | Exact | Low | Low | C1 | not started |
| C4 | Parsed echo `*_parsed.toml` | `Config/TomlConfigLoader` | Exact | Low | Low | C1 | not started |
| C5 | `community_patch_runtime.vars` | `Config/RuntimeVarsWriter` | Exact | Low | Low | C1 | done (verified 2026-04-21, 7192 bytes regenerated) |
| G4 | Per-subsystem patch toggles | `Core/PatchRegistry` honours `[patches]` flags | Exact | Low | Low | B4 | done (verified 2026-04-21, see B4) |
| D1 | File log | `Features/Diagnostics/Logger` (BepInEx logger sink → `community_patch.log`) | Behavioural | Low | Low | BepInEx | done (verified 2026-04-21) |

## P0 — Hotkeys (the largest user-visible surface)

| ID | Feature | Target | Parity | Complexity | Risk | Deps | Status |
|---|---|---|---|---|---|---|---|
| H1 | Master `hotkeys_enabled` | `Features/Input/HotkeyService` | Exact | Low | Low | C1 | not started |
| H2 | `hotkeys_extended` | same | Exact | Low | Low | H1 | not started |
| H3 | Scopely binding mode | `Features/Input/BindingProfiles` | Exact | Med | Low | H1 | not started |
| H4 | `allow_key_fallthrough` | `Features/Input/HotkeyService` | Exact | Low | Med | H1 | not started |
| H5 | Runtime enable/disable hotkey pair | `Features/Input/HotkeyService` | Exact | Low | Low | H1 | not started |
| H6 | Modifier handling | `Features/Input/KeyParser` | Exact | Low | Low | — | not started |
| H7 | Mouse buttons in bindings | `Features/Input/KeyParser` | Exact | Low | Low | H6 | not started |
| H8 | Pipe-separated alternates | `Features/Input/KeyParser` | Exact | Low | Low | H6 | not started |
| H9 | Ship select 1..8 + double-tap timer | `Features/Input/FleetSelectHandler` | Exact | Med | Med | H6, F2 | not started |
| H10 | `select_current` | `Features/Input/FleetSelectHandler` | Exact | Low | Low | H9 | not started |
| H11 | Chat tab selection | `Features/UI/ChatNavigator` | Exact | Low | Low | CH1 | not started |
| H12 | Cargo toggle hotkeys | `Features/UI/CargoToggleHandler` | Exact | Low | Low | HD1 | not started |
| H13 | Action primary/secondary/view | `Features/Input/ActionRouter` | Exact | Med | Med | F2 | not started |
| H14 | Action queue + clear + toggle | `Features/Input/ActionRouter` | Exact | Med | Med | H13 | not started |
| H15 | Recall hotkey | `Features/Input/ActionRouter` | Exact | Low | Low | H13 | not started |
| H16 | Preview gating hotkeys | `Features/Input/ActionRouter` | Exact | Low | Low | Q7, Q8 | not started |
| H17 | UI scale up/down | `Features/UI/UiScaleService` | Exact | Low | Low | U1, U3 | not started |
| H18 | Viewer scale up/down | `Features/UI/UiScaleService` | Exact | Low | Low | U2, U3 | not started |
| H19 | Zoom presets 1..5 | `Features/Camera/ZoomService` | Exact | Med | Med | Z3 | not started |
| H20 | Set zoom default | `Features/Camera/ZoomService` | Exact | Med | Med | Z2, Z4 | not started |
| H21 | Zoom in/out/reset/min/max | `Features/Camera/ZoomService` | Exact | Med | Med | Z6 | not started |
| H22 | Log level hotkeys | `Features/Diagnostics/LogLevelHandler` | Exact | Low | Low | D1 | not started |
| H23 | Quit hotkey | `Features/Input/QuitHandler` | Exact | Low | Low | H1 | not started |
| H24 | Show-screen hotkeys (~25) | `Features/UI/ScreenNavigator` | Exact | High | Med | Per-screen IL2CPP type access | not started |
| H25 | Show settings | `Features/UI/ScreenNavigator` | Exact | Low | Low | H24 | not started |
| H26 | GameFunction enum surface | `Features/Input/GameFunction` (C# enum) | Behavioural | Med | Low | — | not started |
| H27 | KEYMAPPING.md grammar | `Features/Input/KeyParser` (must accept identical syntax) | Exact | Low | Med | H6, H7, H8 | not started |

## P0 — Camera / pan

| ID | Feature | Target | Parity | Complexity | Risk | Deps | Status |
|---|---|---|---|---|---|---|---|
| Z1 | Configurable max zoom | `Features/Camera/ZoomService` | Exact | Med | Med | Z6 | not started |
| Z2 | Default system zoom | same | Exact | Med | Med | Z6 | not started |
| Z3 | Five zoom presets | same | Exact | Med | Med | Z6 | not started |
| Z4 | Use preset as default | same | Exact | Med | Med | Z2, Z3 | not started |
| Z5 | Keyboard zoom speed | same | Exact | Low | Med | Z6 | not started |
| Z6 | NavigationZoom hook | `Patches/NavigationZoomPatches` (Harmony) | Behavioural | High | High | Il2CppInterop | not started |
| P1 | Pan momentum + falloff | `Features/Camera/PanService` | Exact | Med | Med | P2 | not started |
| P2 | NavigationPan fix | `Patches/NavigationPanPatches` | Behavioural | High | High | Il2CppInterop | not started |

## P0 — UI scale and window

| ID | Feature | Target | Parity | Complexity | Risk | Deps | Status |
|---|---|---|---|---|---|---|---|
| U1 | Global UI scale | `Features/UI/UiScaleService` | Exact | Med | Med | U4 | not started |
| U2 | Viewer UI scale | same | Exact | Med | Med | U4 | not started |
| U3 | Adjust step | same | Exact | Low | Low | — | not started |
| U4 | DPI-aware scaling hook | `Patches/ScreenManagerPatches` | Behavioural | High | High | Il2CppInterop | not started |
| U5 | Borderless fullscreen | `Features/UI/WindowService` | Exact | Med | Med | Win32 interop | not started |
| U6 | Free resize | same | Exact | Med | Med | Win32 interop | not started |
| U8 | Transition timing | `Patches/TransitionManagerPatches` | Behavioural | Med | Med | — | not started |
| U9 | Cursor visibility | `Features/UI/CursorService` | Exact | Low | Med | — | not started |

## P0 — Banners + chat (high user impact)

| ID | Feature | Target | Parity | Complexity | Risk | Deps | Status |
|---|---|---|---|---|---|---|---|
| HD4 | Banner suppression | `Features/UI/BannerSuppressor` + `Patches/ToastObserverPatches` | Exact | High | High | Il2CppInterop | not started |
| C8 | `disabled_banner_types` list | `Config/BannerTypes` | Exact | Low | Med | HD4 | not started |
| CH1 | Disable galaxy chat | `Patches/ChatTabsPatches` | Exact | Med | Med | — | not started |
| CH3 | Chat side-panel hotkeys | `Features/UI/ChatNavigator` | Exact | Low | Low | H24 | not started |
| CH4 | Full-screen chat hotkey | same | Exact | Low | Low | H24 | not started |
| CH5 | Chat tab visibility logic | `Patches/ChatTabsPatches` | Behavioural | Med | Med | CH1 | not started |

## P0 — Fleet QoL + safety

| ID | Feature | Target | Parity | Complexity | Risk | Deps | Status |
|---|---|---|---|---|---|---|---|
| F2 | Action queue | `Features/Input/ActionRouter` | Exact | Med | Med | H14 | not started |
| F3 | Recall / repair routing | same | Exact | Med | Med | H15 | not started |
| F4 | ESC dismisses pre-scan viewers | `Features/UI/ViewerDismissHandler` | Behavioural | Med | Med | Q3 | not started |
| Q1 | Skip reveal sequence | `Patches/RewardsScreenPatches` | Exact | Med | Med | — | not started |
| Q3 | Disable escape exit + double-tap window | `Features/UI/EscapeHandler` | Exact | Med | Med | F4 | not started |

## P1 — Optional but expected

| ID | Feature | Target | Parity | Complexity | Risk | Deps | Status |
|---|---|---|---|---|---|---|---|
| C9 | Banner-to-OS-notification map | `Features/UI/BannerSuppressor` + `Features/Diagnostics/NotificationService` | Exact | Med | Med | HD4, N1 | not started |
| HD1 | Show cargo by default (5) | `Features/UI/CargoToggleHandler` | Exact | Med | Med | H12 | not started |
| HD3 | Donation slider extender | `Patches/DonationSliderPatches` | Exact | Med | Med | — | not started |
| HD5 | Inventory slot management | `Patches/InventoryPatches` | Behavioural | Med | Med | — | not started |
| HD6 | Bundle shop fixes | `Patches/BundleShopPatches` | Behavioural | Med | Med | — | not started |
| U7 | Expanded resolution list | `Patches/ResolutionListPatches` | Exact | Med | Med | — | not started |
| CH2 | Disable veil chat | `Patches/ChatTabsPatches` | Exact | Low | Low | CH1 | not started |
| Q2 | Exit section on collecting gifts | `Patches/GiftsScreenPatches` | Behavioural | Med | Med | — | not started |
| Q7 | `disable_preview_locate` | `Features/Input/ActionRouter` | Exact | Low | Low | H16 | not started |
| Q8 | `disable_preview_recall` | same | Exact | Low | Low | H16 | not started |
| F5 | Pre-scan viewer controls | `Features/UI/ViewerDismissHandler` | Behavioural | Med | Med | F4 | not started |
| N1 | Notifications master switch | `Features/Diagnostics/NotificationService` | Exact | Low | Low | — | not started |
| N2 | Battle notifications | `Features/Diagnostics/NotificationService` + parser | Exact | High | High | N8 | not started |
| N3 | Armada notifications | same | Exact | Med | Med | N1 | not started |
| N4 | Event notifications | same | Exact | Med | Med | N1 | not started |
| N5 | Fleet bar notifications | `Features/Diagnostics/FleetBarObserver` | Exact | Med | Med | N1 | not started |
| N7 | Fork-only fleet arrival pipeline | same | Behavioural | Med | Med | N5 | not started |
| N8 | Battle log parser | `Features/Diagnostics/BattleLogParser` | Behavioural | High | High | Il2CppInterop | not started |
| N9 | Generic notification service | `Features/Diagnostics/NotificationService` | Behavioural | Med | Med | — | not started |
| D2 | Live debug / query channel | `Features/Diagnostics/LiveDebugChannel` | Behavioural | Med | Low | D1 | not started |
| D5 | Parsed-config echo | already in C4 | — | — | — | — | covered |
| D6 | Runtime vars file | already in C5 | — | — | — | — | covered |
| D7 | Battle log capture file | `Features/Diagnostics/BattleLogStore` | Behavioural | Low | Low | N8 | not started |
| G1 | Object tracker GC fix | `Patches/ObjectTrackerPatches` (only if needed) | Behavioural | Med | High | runtime verify | not started |
| G2 | "Temp crash fixes" patch group | `Patches/SafetyPatches` | Behavioural | Med | Med | — | not started |
| G3 | Duplicate-hook detection | `Core/PatchRegistry` invariant | Behavioural | Low | Low | B3 | not started |
| I1 | `version.dll` install instructions | `docs/install.md` | Redesign | Low | Low | BepInEx loader | not started |
| I2 | GitHub Releases packaging | `tools/build/release.ps1` | Behavioural | Med | Low | — | not started |
| I4 | Mod config web tool compatibility | maintain TOML schema verbatim | Exact | Low | High | C1..C9 | not started |

## P2 — Experimental, redesign, or sync

| ID | Feature | Target | Parity | Complexity | Risk | Deps | Status |
|---|---|---|---|---|---|---|---|
| Q4 | Disable first popup advert | `Patches/PopupPatches` (gated) | Behavioural | Med | High | — | not started |
| Q5 | Disable game move keys | `Features/Input/MoveKeyBlocker` (gated) | Behavioural | Med | High | — | not started |
| Q6 | Disable toast banners (master experimental) | `Features/UI/BannerSuppressor` (gated) | Behavioural | Low | Med | HD4 | not started |
| N6 | Experimental notification categories (~25) | `Features/Diagnostics/NotificationService` (single experimental flag) | Behavioural | High | High | N1 | not started |
| S1..S8 | Sync subsystem (14 categories, multi-target, async, protobuf) | `Features/Sync/*` | Behavioural | High | High | proto regen, HttpClient | not started |
| HD2 | Cargo-display patch internals | `Patches/CargoDisplayPatches` | Behavioural | Med | Med | HD1 | not started |
| I3 | Symlink dev workflow | `tools/build/dev-symlink.ps1` | Redesign | Low | Low | — | not started |

## Drop / explicitly retired

| ID | Feature | Reason |
|---|---|---|
| B5 | Memory operator override | Managed runtime; meaningless |
| Q9 | `auto_confirm_discovery` | Annotated dead config in upstream TOML |

> When dropping any item, update `docs/plan/open-questions-and-assumptions.md`
> with rationale and a rollback hypothesis.
