# Runtime Verification Gaps

Things that **cannot be proven from source inspection alone** and therefore
need to be confirmed against a running game before being marked "done".

Status legend: `OPEN` = not yet validated against a running game,
`VERIFIED` = confirmed in a real session, `BLOCKED` = waiting on a
prerequisite.

---

## Behaviour only knowable while the game runs

| ID | Gap | Why source is insufficient | Suggested validation | Status |
|---|---|---|---|---|
| RV1 | Does HarmonyX successfully patch `NavigationZoom::Update` via Il2CppInterop on the current STFC build? | Per-frame IL2CPP method is regenerated with each game update; signatures may drift | Add a Harmony patch with a heartbeat log line and observe in `community_patch.log` | PARTIAL 2026-04-21 — `HarmonyProbeFeature` postfix on `Digit.Prime.LoadingScreen.TransitionManager.OnEnable` attached and fired (hit #1) post game-update; per-frame `NavigationZoom::Update` still unverified |
| RV2 | Does setting `transition_time` actually affect transition durations now? | The patch may have stopped firing if the target signature changed; can't tell statically | Set `transition_time = 5.0`, confirm transitions take ~5s | OPEN |
| RV3 | Does `disable_galaxy_chat` truly remove the tab post-update? | Chat tab type names may have changed | Toggle the flag, restart, confirm tab absent | OPEN |
| RV4 | Does the banner type vocabulary (~33 names) still match what the game emits? | Game may have added/renamed banners | Log every emitted banner type for one play session, diff against known list | OPEN |
| RV5 | Does `select_timer` (default 500ms) double-tap window match user muscle memory? | Subjective, depends on perceived latency | Side-by-side with old mod | OPEN |
| RV6 | Does ESC actually dismiss pre-scan viewers without quitting? | ESC handler ordering vs game's own handler | Try in game | OPEN |
| RV7 | Does cursor visibility toggle correctly with `allow_cursor`? | Cursor changes are subtle | Toggle, observe | OPEN |
| RV8 | Does `set_zoom_default` capture *current* zoom or *configured* zoom? | Audit confidence "M" — needs runtime confirmation | Set zoom, press the key, restart, confirm starting zoom | OPEN |
| RV9 | Does `use_presets_as_default` make the most-recently-used preset the new default? | Inferred from naming only | Toggle preset, restart system entry | OPEN |
| RV10 | Does the fleet-bar arrival pipeline still pick up state transitions cleanly? | Fork-only feature; fleet bar internals may have moved | Use fleet, observe notifications | OPEN |
| RV11 | Are battle log payloads still parseable on the current game build? | Battle log shape may have changed | Run a battle, inspect logs | OPEN |

## Config interactions whose effect is unclear

| ID | Gap | Status |
|---|---|---|
| RV20 | Interaction between `disabled_banner_types` and `notify_banner_types` when a type appears in both | OPEN |
| RV21 | Interaction between `disable_preview_locate` and `toggle_preview_locate` (per-press override) | OPEN |
| RV22 | Effect of `extend_donation_slider` plus `extend_donation_max = 80` on alliance donation UX | OPEN |
| RV23 | Effect of `disable_first_popup` (experimental) — what is "first popup" exactly? | OPEN |
| RV24 | Effect of `disable_move_keys` (experimental) — does it block WASD entirely? | OPEN |
| RV25 | Live config `show_events = "SHIFT-E"` and `show_system = "SHIFT-E"` collide — which wins? | OPEN |
| RV26 | `auto_confirm_discovery` annotated unused — is it really unused or just unused on this branch? | OPEN |

## Timing-sensitive hooks

| ID | Gap | Status |
|---|---|---|
| RV40 | Per-frame perf overhead of HarmonyX prefix on `ScreenManager::Update` | OPEN |
| RV41 | Per-frame perf overhead of `NavigationZoom::Update` patch | OPEN |
| RV42 | Order of patch installation vs game's own `Awake`/`OnEnable` for `TransitionManager` | VERIFIED 2026-04-21 — probe postfix logged hit #1, so chainloader installs the patch before `TransitionManager.OnEnable` runs |
| RV43 | Whether banner suppression must occur in a prefix or a postfix to actually drop the toast | OPEN |
| RV44 | ESC handler ordering — must we run before or after the game's `EscapeHandler` to suppress quit? | OPEN |

## Graphics / UI layout

| ID | Gap | Status |
|---|---|---|
| RV60 | UI scale calculation parity between old DPI math and new managed math | OPEN |
| RV61 | Cursor visibility behaviour during alt-tab and on resolution change | OPEN |
| RV62 | Borderless fullscreen behaviour with multi-monitor setups | OPEN |
| RV63 | Free-resize behaviour when monitor DPI scaling is non-100% | OPEN |
| RV64 | Whether viewer-scale changes propagate to all object viewer types | OPEN |
| RV65 | Donation slider UI layout when extended past base maximum | OPEN |

## Fragile native detours / interop

| ID | Gap | Status |
|---|---|---|
| RV80 | Is there any feature in the audit that genuinely needs MinHook (i.e. native, not IL2CPP)? | OPEN — audit suggests no |
| RV81 | Whether `ToastObserver::EnqueueToast` is reachable through Il2CppInterop or requires native detour | OPEN |
| RV82 | Whether GC liveness object-tracker fix (G1) is still necessary under HarmonyX | OPEN |
| RV83 | Hybrid native/managed hook coexistence guard | VERIFIED 2026-04-29 — native `version.dll` plus managed Harmony hooks can crash `prime.exe` in `coreclr.dll`; `BepInEx/ErrorLog.log` showed `AccessViolationException` near `BuffService.IsBuffConditionMet`. Guard is: detect `version.dll`, default `[control].managed_patch_hooks = false`, skip managed Harmony patch installation, and confirm managed companion boot through `BepInEx/LogOutput.log`. |

## Assumptions to validate later

| ID | Assumption | Status |
|---|---|---|
| RV100 | BepInEx 6 IL2CPP loads cleanly in the current STFC build | VERIFIED 2026-04-21 — `6.0.0-be.725` in csproj, deployed `be.755` runtime; `LogOutput.log` shows `Loading [STFC Mod (Managed) 0.1.0]`. Re-confirmed same day post game-update: interop assemblies auto-regenerated via Cpp2IL (Unity 6000.0.59f2 / .NET 6.0.7), `ErrorLog.log` empty, plugin loaded and probe fired |
| RV101 | The TOML schema is byte-compatible — `modconfig.pages.dev` output works unchanged | VERIFIED 2026-04-21 — live `community_patch_settings.toml` parsed without warnings via Tomlyn |
| RV102 | Existing user TOMLs do not depend on quirks of toml++ that Tomlyn rejects | VERIFIED 2026-04-21 — same load as RV101, no parser warnings |
| RV103 | `community_patch.log` filename + location is what users expect (matches old mod) | VERIFIED 2026-04-21 — file written at `<game>\community_patch.log` in spdlog format |
| RV104 | `community_patch_runtime.vars` flat key=value format is what tooling consumes | VERIFIED 2026-04-21 — 7192-byte vars file regenerated with section/indent layout matching live reference |
| RV105 | Spocks.club sync endpoint still accepts the same JSON/protobuf shape | OPEN |
| RV106 | "Process name `prime*`" guard is replaced cleanly by BepInEx's target filter | OPEN |
| RV107 | Hybrid `scmod` AXF cycle uses the correct managed boot source | VERIFIED 2026-04-29 — when native `version.dll` owns `community_patch.log`, `axf run scmod cycle --json` reads managed companion boot from `BepInEx/LogOutput.log` and succeeds with `nativeProxyDetected=true`. |
