# Current Mod Functionality Inventory

> **Current use:** this inventory describes the native Community Patch feature
> surface. It is no longer a list of features that must all move into managed
> BepInEx before daily use. Treat the `Parity` column as historical from the
> full-rebuild plan. Current ownership should be decided per feature: native
> default, managed companion, or managed opt-in experiment. See
> [Hybrid Runtime Strategy](../architecture/hybrid-runtime-strategy.md).

**Source repo audited:** the C++ Community Patch lineage
(`Guffawaffle/scmod-legacy`, descended from `netniV/stfc-mod`)
**Audited at:** 2026-04-21
**Audit scope:** Windows-only behaviour. Mac/Linux paths intentionally excluded.

> Confidence legend: **H** = read directly from source/config and cross-checked,
> **M** = inferred from code structure plus comments/docstrings, **L** = inferred
> from naming or partial evidence, requires runtime verification.

---

## 1. Executive summary

The existing community mod is a Windows DLL (`stfc-community-patch.dll`) that
ships as a `version.dll` proxy in the game folder. It hooks the game's IL2CPP
runtime via the SPUD detour library (with MinHook on the fork's `dev` branch
only) and a hand-rolled IL2CPP FFI layer. On top of that platform layer it
provides roughly **the following families of features**, each detailed below:

1. **Bootstrap / load** — `version.dll` proxy, IL2CPP attachment, patch
   installation orchestration.
2. **Configuration** — TOML-based settings loaded from
   `community_patch_settings.toml`, with a hardcoded default schema, a parsed
   echo file (`*_parsed.toml`), and a runtime vars file (`*.vars`).
3. **Hotkey / input system** — ~100 named game functions, configurable key
   bindings, modifier handling, ship select double-tap timing, optional Scopely
   binding parity, master enable/disable, and key fallthrough.
4. **Camera & navigation** — System view zoom presets, default zoom, max zoom
   override, keyboard zoom speed, pan momentum + falloff, navigation pan fix.
5. **UI scaling & layout** — Global UI scale, viewer scale, hotkey adjust,
   borderless fullscreen, free resize, expanded resolution list, transition
   timing.
6. **HUD / overlays / cargo display** — Toggle cargo widgets for default,
   player, station, hostile, and armada targets; show-by-default config.
7. **Chat overrides** — Disable galaxy chat tab, disable veil chat tab, chat
   side-panel hotkeys.
8. **Toast banner control** — Per-type banner suppression and per-type OS
   notification opt-in (master switch + ~33 banner categories).
9. **Notifications service** — OS-level toast notifications driven from parsed
   battle / armada / fleet / event traffic, with experimental categories.
10. **Fleet QoL** — Fleet-bar arrival notifications (player ship state
    transitions), action queue toggling, recall/repair routing.
11. **Quality-of-life UX** — Skip reveal sequence on chests, exit-on-collect
    behaviour for gifts, escape double-tap to exit (or escape-exit suppression),
    extended donation slider, preview locate/recall gating.
12. **Data sync** — Optional outbound HTTP sync of 14 categories (battles,
    buffs, buildings, inventory, jobs, missions, officers, research, resources,
    ships, slots, tech, traits) plus battle log export, with a configurable
    target endpoint.
13. **Diagnostics** — spdlog-based file log, live debug/query channel
    (`live_query`), runtime log-level hotkeys, parsed-config echo, error
    message helpers.
14. **Safety / guardrails** — Object tracker GC liveness fix, "temp crash
    fixes" patch group, duplicate hook detection (fork-only), fallback patch
    toggles per subsystem.
15. **Distribution** — XMake build, releases via GitHub including
    `version.dll` + zip + SHA256SUMS, install instructions targeting Steam
    install path.

Total **distinct user-visible features**: ~95 (counted from the parity matrix).
Total **distinct config keys**: ~140 (counted from the live `community_patch_settings.toml`).
Total **distinct hotkey-mappable actions** (`GameFunction` enum): **~105**.

---

## 2. Repository areas inspected

| Area | Path in `scmod-legacy` | What it told us |
|---|---|---|
| Top-level docs | `README.md`, `INSTALL.md`, `KEYMAPPING.md`, `CONTRIBUTING.md`, `CHANGELOG.md` | User-facing feature list, install workflow, key syntax, fork delta |
| Build system | `xmake.lua`, `mods/xmake.lua`, `win-proxy-dll/xmake.lua`, `tests/xmake.lua` | Build targets, dependency graph, platform conditionals |
| Patch source | `mods/src/patches/*.cc`, `mods/src/patches/parts/*.cc` | Concrete hook implementations |
| Prime wrappers | `mods/src/prime/*.h` (~140 files) | Game-side IL2CPP type surface that is hooked |
| Config | `mods/src/config.{h,cc}`, `mods/src/defaultconfig.h` | Schema + defaults, echo/vars file generation |
| IL2CPP FFI | `mods/src/il2cpp/*` | Raw runtime invocation surface |
| Utility | `mods/src/file.*`, `str_utils*`, `errormsg.h`, `version.h`, `windowtitle.h` | Cross-cutting infrastructure |
| Windows entry | `win-proxy-dll/src/main.cc`, `version.{cc,rc,def}` | DLL injection model + version proxy forwards |
| Live config | `c:\Games\Star Trek Fleet Command\default\game\community_patch_settings.toml` | Authoritative shape of every config key with defaults |
| Distribution | `deploy.ps1`, `build/release-assets/`, `INSTALL.md` | How users get + install the mod |
| Probe / diagnostics | `mods/src/probe/`, `docs/PROBE.md`, `mods/src/patches/parts/live_debug.cc` | Live debug channel design |

---

## 3. Feature inventory (detailed)

Confidence and parity columns: **Conf** = how sure we are this is what it
does; **Parity** = `Exact` / `Behavioural` / `Redesign`; **Class** = `Core`
(must port) / `Optional` / `Experimental` / `Obsolete`.

### 3.1 Bootstrap, load, injection

| # | Feature | User-visible behaviour | Source location | Conf | Class | Parity |
|---|---|---|---|---|---|---|
| B1 | `version.dll` proxy | Mod loads automatically when game starts because `version.dll` is on the search path; original system `version.dll` calls are forwarded | `win-proxy-dll/src/main.cc`, `version.{cc,rc,def}` | H | Core | Native default in hybrid mode |
| B2 | Process name guard | Mod refuses to load unless host process matches `prime*` to avoid attaching to non-game processes | `win-proxy-dll/src/main.cc` `DllMain` | H | Core | Redesign (BepInEx target filter) |
| B3 | Patch installer orchestration | Single `ApplyPatches()` entrypoint that installs all enabled subsystems in order | `mods/src/patches/patches.cc` | H | Core | Behavioural |
| B4 | Per-subsystem enable flags | `[patches]` block in TOML toggles each hook family (`bufffixhooks`, `chatpatches`, `freeresizehooks`, etc., 15 keys) | `defaultconfig.h`, `[patches]` in live TOML | H | Core | Exact |
| B5 | Memory operator override | Mod overrides global new/delete to route through CRT consistently with the host | `win-proxy-dll/src/main.cc` | M | Core | Native-only concern |

### 3.2 Configuration system

| # | Feature | User-visible behaviour | Source | Conf | Class | Parity |
|---|---|---|---|---|---|---|
| C1 | TOML user config load | Reads `community_patch_settings.toml` from game dir on launch | `mods/src/config.cc`, `file.cc` | H | Core | Exact (same file name + schema) |
| C2 | Defaults baked in | Hardcoded defaults populate any missing key | `mods/src/defaultconfig.h` | H | Core | Exact |
| C3 | Auto-create empty TOML | If config file is missing, one is generated with defaults | README "Create default toml file" | H | Core | Exact |
| C4 | Parsed echo file | Writes `community_patch_settings_parsed.toml` showing what the mod actually applied | README "Create parsed toml file"; `config.cc` | H | Core | Exact |
| C5 | Runtime vars file | Writes `community_patch_runtime.vars` with the resolved configuration in a flat key=value format | `community_patch_runtime.vars` exists at game root | H | Core | Exact |
| C6 | Sync sub-config | `[sync]` section: 14 category booleans + `proxy`, `token`, `url`, `verify_ssl`, `resolver_cache_ttl`, `debug`, `logging`, plus per-target sub-tables | live TOML `[sync]`, `[sync.targets.*]` | H | Optional | Behavioural |
| C7 | Notifications sub-config | `[notifications]` section: master switch + ~50 per-type opt-ins (battle, armada, event, fleet, experimental) | live TOML `[notifications]` | H | Optional | Exact |
| C8 | Banner suppression list | `disabled_banner_types` comma-separated string of banner type names | live TOML `[ui]` | H | Core | Exact |
| C9 | Banner-to-notification map | `notify_banner_types` comma-separated list deciding which suppressed banners become OS notifications | live TOML `[ui]` | H | Optional | Exact |

### 3.3 Hotkey / input system

| # | Feature | User-visible behaviour | Source | Conf | Class | Parity |
|---|---|---|---|---|---|---|
| H1 | Master hotkey switch | `hotkeys_enabled` disables all mod and Scopely hotkeys | live TOML `[control]` | H | Core | Exact |
| H2 | Extended hotkeys toggle | `hotkeys_extended` opts out of the larger mod-added set | live TOML `[control]` | H | Core | Exact |
| H3 | Scopely hotkey parity mode | `use_scopely_hotkeys` switches binding set | live TOML `[control]` | H | Optional | Exact |
| H4 | Key fallthrough | `allow_key_fallthrough` lets unrecognised keys reach the game's own input | live TOML `[control]` | H | Core | Exact |
| H5 | Runtime hotkey enable/disable shortcut | `set_hotkeys_disabled` / `set_hotkeys_enabled` (default `CTRL-ALT-MINUS` / `CTRL-ALT-=`) | live TOML `[shortcuts]` | H | Core | Exact |
| H6 | Modifier key handling | Shift/Alt/Ctrl tracked and combined with base key codes | `mods/src/patches/modifierkey.{h,cc}` | H | Core | Exact |
| H7 | Mouse buttons in bindings | Bindings accept `MOUSE1..MOUSE4` and pipe-separated alternatives like `MOUSE1\|MOUSE2` | live TOML `action_primary`, `action_secondary`, `action_recall` | H | Core | Exact |
| H8 | Pipe-separated alternates | Any binding can contain `\|` to provide multiple triggers | live TOML various | H | Core | Exact |
| H9 | Ship select 1..8 with double-tap | Tap once = select fleet, tap again within `select_timer` ms = locate | live TOML `select_ship1..8`, `select_timer` | H | Core | Exact |
| H10 | `select_current` (SPACE) | Locate currently selected fleet | live TOML | H | Core | Exact |
| H11 | Chat tab selection (CTRL-1/2/3) | Jump directly to global / alliance / private | live TOML `select_chat*` | H | Core | Exact |
| H12 | Cargo toggle hotkeys | `toggle_cargo_default/player/station/hostile/armada` | live TOML `[shortcuts]` | H | Core | Exact |
| H13 | Action primary / secondary / view | Bindings for primary / secondary / view actions on selected target | live TOML `action_primary/secondary/view` | H | Core | Exact |
| H14 | Action queue + clear | Queue + clear queue (Kir'Shara dependency for queue) | live TOML `action_queue`, `action_queue_clear`, `toggle_queue` | H | Optional | Exact |
| H15 | Recall hotkey | `action_recall` (default `R\|MOUSE3`) | live TOML | H | Core | Exact |
| H16 | Preview gating hotkeys | `toggle_preview_locate` / `toggle_preview_recall` (override `disable_preview_*` in [ui]) | live TOML | H | Optional | Exact |
| H17 | UI scale up/down | `ui_scaleup` / `ui_scaledown` adjust by `ui_scale_adjust` | live TOML | H | Core | Exact |
| H18 | UI viewer scale up/down | `ui_scaleviewerup/down` (Shift-PgUp/Shift-PgDn) | live TOML | H | Core | Exact |
| H19 | Zoom presets 1..5 | `set_zoom_preset1..5` (Shift-F1..F5) snap to configured zoom value | live TOML | H | Core | Exact |
| H20 | Set zoom default | `set_zoom_default` (CTRL-=) — captures current zoom as default | live TOML; `use_presets_as_default` interaction | H | Core | Exact |
| H21 | Zoom in/out/reset/min/max | Keyboard zoom controls beyond presets | live TOML `zoom_in/out/reset/max` | H | Core | Exact |
| H22 | Log level hotkeys | CTRL-SHIFT-F7..F12 → trace/info/debug/warn/error/off | live TOML `log_*` | H | Core | Exact |
| H23 | Quit hotkey | `quit` (default `F10`) | live TOML | H | Core | Exact |
| H24 | Show-screen hotkeys (~25) | Direct nav to alliance, alliance armada, alliance help, artifacts, away team, bookmarks, chat full, chat side L/R, commander, daily, events, exocomp, factions, galaxy, gifts, inventory, missions, officers, q-trials, refinery, research, scrap yard, settings, ships, station exterior/interior, system | live TOML `show_*` (~28 keys) | H | Core | Exact |
| H25 | Settings shortcut | Show settings (Shift-S) | live TOML `show_settings` | H | Core | Exact |
| H26 | GameFunction enum | ~105 named actions (per repo memory architecture file) | `mods/src/patches/gamefunctions.h` | H | Core | Behavioural (re-modelled in C#) |
| H27 | KEYMAPPING.md grammar | User-documented key syntax: `MOD-MOD-KEY` with `\|` alternates, `MOUSEn`, function keys, common keys | `KEYMAPPING.md` | H | Core | Exact (same grammar to avoid breaking user TOMLs) |

### 3.4 Camera, zoom, pan

| # | Feature | Behaviour | Source | Conf | Class | Parity |
|---|---|---|---|---|---|---|
| Z1 | Configurable max zoom | `[graphics] zoom = 3000.0` raises label visibility distance | live TOML | H | Core | Exact |
| Z2 | Default system zoom | `default_system_zoom` sets zoom on entering a system; `0.0` disables | live TOML | H | Core | Exact |
| Z3 | Five zoom presets | `system_zoom_preset_1..5` paired with `set_zoom_preset1..5` keys | live TOML | H | Core | Exact |
| Z4 | Use preset as default | `use_presets_as_default` makes the most-recent preset stick as default | live TOML | H | Optional | Exact |
| Z5 | Keyboard zoom speed | `keyboard_zoom_speed` controls Q/E zoom rate | live TOML | H | Core | Exact |
| Z6 | NavigationZoom hook | Patches `NavigationZoom::Update` to apply preset/default behaviour | `mods/src/patches/parts/zoom.cc` | H | Core | Behavioural |
| P1 | Pan momentum tuning | `system_pan_momentum` and `system_pan_momentum_falloff` tune navigation feel | live TOML | H | Core | Exact |
| P2 | Pan fix patch | `panhooks` toggles a fix to `NavigationPan::LateUpdate` viewport behaviour | `mods/src/patches/parts/fix_pan.cc`, `[patches] panhooks` | H | Core | Behavioural |

### 3.5 UI scaling and window

| # | Feature | Behaviour | Source | Conf | Class | Parity |
|---|---|---|---|---|---|---|
| U1 | Global UI scale | `ui_scale` multiplier | live TOML | H | Core | Exact |
| U2 | Viewer UI scale | `ui_scale_viewer` for object-viewer panels | live TOML | H | Core | Exact |
| U3 | Adjust step | `ui_scale_adjust` (default 0.05) used by hotkey adjust | live TOML | H | Core | Exact |
| U4 | DPI-aware scaling | `ScreenManager::UpdateCanvasRootScaleFactor` patched | `mods/src/patches/parts/ui_scale.cc` | M | Core | Behavioural |
| U5 | Borderless fullscreen | `borderless_fullscreen` enables it | live TOML | H | Core | Exact |
| U6 | Free resize | `free_resize` removes aspect ratio constraint | live TOML | H | Core | Exact |
| U7 | Expanded resolution list | `show_all_resolutions` widens the in-game resolution dropdown | live TOML | H | Optional | Exact |
| U8 | Transition timing | `transition_time` shortens UI transitions (default `0.01`) | live TOML | H | Core | Exact |
| U9 | Cursor visibility | `allow_cursor` allows replacing system cursor | live TOML; `ui_scale.cc` | M | Core | Behavioural |

### 3.6 HUD, overlays, cargo

| # | Feature | Behaviour | Source | Conf | Class | Parity |
|---|---|---|---|---|---|---|
| HD1 | Show cargo by default (5 variants) | `show_cargo_default/player/station/hostile/armada` to always reveal cargo widgets | live TOML `[ui]` | H | Optional | Exact |
| HD2 | Cargo display patch | `cargo_display.{h,cc}` implements the toggle | `mods/src/patches/cargo_display.*` | M | Optional | Behavioural |
| HD3 | Donation slider extender | `extend_donation_slider`, `extend_donation_max` (default 80) | live TOML `[ui]` | H | Optional | Exact |
| HD4 | Banner suppression | `disable_toast_banners` master + `disabled_banner_types` allowlist | live TOML; `disable_banners.cc` | H | Core | Exact |
| HD5 | Inventory slot management patch | `misc.cc` adjusts inventory popup behaviour | `mods/src/patches/parts/misc.cc` | L | Optional | Behavioural |
| HD6 | Bundle shop fixes | `misc.cc` corrections to bundle widget | same | L | Optional | Behavioural |

### 3.7 Chat overrides

| # | Feature | Behaviour | Source | Conf | Class | Parity |
|---|---|---|---|---|---|---|
| CH1 | Disable galaxy chat | `disable_galaxy_chat` removes the galaxy tab | live TOML `[ui]` | H | Core | Exact |
| CH2 | Disable veil chat | `disable_veil_chat` removes the veil tab | live TOML `[ui]` | H | Optional | Exact |
| CH3 | Chat side-panel hotkeys | `show_chatside1` (Alt-C), `show_chatside2` (`` ` ``/`]`) | live TOML | H | Core | Exact |
| CH4 | Full-screen chat hotkey | `show_chat = "C"` | live TOML | H | Core | Exact |
| CH5 | Chat tab visibility logic | Tabs filtered by permissions | `mods/src/patches/parts/chat.cc` | M | Core | Behavioural |

### 3.8 Notifications service (OS-level)

| # | Feature | Behaviour | Source | Conf | Class | Parity |
|---|---|---|---|---|---|---|
| N1 | Master `notifications_enabled` | Off by default; required for any OS notification | live TOML `[notifications]` | H | Optional | Exact |
| N2 | Battle notifications (parsed) | victory, defeat, partial_victory, station_victory, station_defeat, station_battle, incoming_attack, fleet_battle, armada_battle_won/lost, assault_victory/defeat, fleet_node_depleted | live TOML | H | Optional | Exact |
| N3 | Armada notifications | armada_created, armada_canceled | live TOML | H | Optional | Exact |
| N4 | Event notifications | tournament, chained_event_scored, fleet_repair_complete | live TOML | H | Optional | Exact |
| N5 | Fleet bar notifications | fleet_arrived_in_system, fleet_started_mining, fleet_docked | live TOML | H | Optional | Exact |
| N6 | Experimental categories (~25) | standard, faction_*, incoming_attack_faction, armada_incoming_attack, diplomacy_updated, joined/competitor_joined/abandoned takeover, takeover_victory/defeat, treasury_progress/full, achievement, challenge_complete/failed, strike_hit/defeat, warchest_progress/full, arena_time_left, fleet_preset_applied, surge_warmup_ended, surge_hostile_group_defeated, surge_time_left | live TOML | H | Optional | Behavioural (text-resolution risks raw placeholders) |
| N7 | Fork-only fleet arrival pipeline | Patch `fleet_notifications.cc` watches fleet-bar transitions to emit OS toasts | `mods/src/patches/fleet_notifications.{h,cc}`, `parts/fleet_arrival.cc` | H | Optional | Behavioural |
| N8 | Battle log parser | Parses raw battle data to populate notifications with player + ship detail | `mods/src/patches/battle_notify_parser.{h,cc}` | M | Optional | Behavioural |
| N9 | Generic notification service | Cross-cutting service routing structured events to OS toasts | `mods/src/patches/notification_service.{h,cc}` | M | Optional | Behavioural |

### 3.9 Fleet QoL

| # | Feature | Behaviour | Source | Conf | Class | Parity |
|---|---|---|---|---|---|---|
| F1 | Fleet selection (1..8 + locate) | See H9 | — | H | Core | Exact |
| F2 | Action queue | Queue actions (requires Kir'Shara) | `fleet_actions.{h,cc}`; `[control] queue_enabled`; live TOML `toggle_queue` | H | Core | Exact |
| F3 | Recall / repair routing | Hotkey-driven recall; repair flow | `fleet_actions.{h,cc}`; `action_recall`; KEYMAPPING.md | H | Core | Exact |
| F4 | Object viewer dismissal (ESC) | ESC removes pre-scan viewers without quitting | README "Press ESCAPE to remove pre-scan viewers"; `viewer_mgmt.{h,cc}` | H | Core | Behavioural |
| F5 | Pre-scan viewer controls | Hotkey-driven control of pre-scan target widget | `prime/PreScanTargetWidget*` | M | Optional | Behavioural |

### 3.10 Quality-of-life UX

| # | Feature | Behaviour | Source | Conf | Class | Parity |
|---|---|---|---|---|---|---|
| Q1 | Skip reveal sequence on chests | `always_skip_reveal_sequence` | live TOML `[ui]` | H | Core | Exact |
| Q2 | Exit section on collecting gifts | README "Exit section when collecting gifts" | README; likely `misc.cc` | M | Core | Behavioural |
| Q3 | Disable escape exit | `disable_escape_exit` plus `escape_exit_timer` for double-tap window | live TOML `[ui]` | H | Core | Exact |
| Q4 | Disable first popup advert | `disable_first_popup` (experimental) | live TOML | H | Experimental | Behavioural |
| Q5 | Disable game move keys | `disable_move_keys` (experimental) | live TOML | H | Experimental | Behavioural |
| Q6 | Disable toast banners (master) | `disable_toast_banners` (experimental) | live TOML | H | Experimental | Behavioural |
| Q7 | Preview locate gating | `disable_preview_locate` plus per-keypress override | live TOML `[ui]` + `toggle_preview_locate` | H | Optional | Exact |
| Q8 | Preview recall gating | `disable_preview_recall` plus per-keypress override | same | H | Optional | Exact |
| Q9 | Auto-confirm discovery | `auto_confirm_discovery` flag (annotated "not used" in TOML) | live TOML `[ui]` | H | Obsolete | (Drop) |

### 3.11 Diagnostics

| # | Feature | Behaviour | Source | Conf | Class | Parity |
|---|---|---|---|---|---|---|
| D1 | spdlog file logger | Writes `community_patch.log` to game folder | repo memory; `errormsg.h` | H | Core | Behavioural (use BepInEx logger) |
| D2 | Live debug / query channel | `[debug] live_query = true`, AX-driven probe | live TOML; `mods/src/probe/`; `live_debug.{cc,h}`; `docs/PROBE.md` | H | Optional | Behavioural |
| D3 | Runtime log-level hotkeys | CTRL-SHIFT-F7..F12 swap log level live | live TOML `log_*` | H | Core | Exact |
| D4 | Banner-type list endpoint | The `disabled_banner_types` list relies on a known set of ~33 banner type strings | `parts/disable_banners.cc` | H | Core | Exact |
| D5 | Parsed-config echo | Writes `*_parsed.toml` showing actually-applied values | `config.cc` | H | Core | Exact |
| D6 | Runtime vars file | Writes `community_patch_runtime.vars` (key=value) | game folder evidence | H | Core | Exact |
| D7 | Battle log capture | `patch_battlelogs_sent.json` records what was sent over sync | game folder evidence | M | Optional | Behavioural |

### 3.12 Data sync (outbound HTTP)

| # | Feature | Behaviour | Source | Conf | Class | Parity |
|---|---|---|---|---|---|---|
| S1 | Sync master toggle | Each of 14 categories opt-in: `battlelogs, buffs, buildings, inventory, jobs, missions, officer, research, resources, ships, slots, tech, traits` | live TOML `[sync]` | H | Optional | Behavioural |
| S2 | Multi-target config | `[sync.targets.<name>]` with `token` + `url` | live TOML | H | Optional | Behavioural |
| S3 | SSL verify toggle | `verify_ssl = true` | live TOML | H | Optional | Exact |
| S4 | Resolver cache TTL | `resolver_cache_ttl = "300"` | live TOML | H | Optional | Exact |
| S5 | Sync debug + logging | `debug` and `logging` sub-keys under `[sync]` | live TOML | H | Optional | Exact |
| S6 | Multi-threaded async queue | Background queue posts payloads via cpr/libcurl | repo memory `sync.cc` ~2100 lines | H | Optional | Behavioural |
| S7 | UUID generation | Generates per-payload UUIDs | repo memory `sync.cc` | M | Optional | Behavioural |
| S8 | Protobuf serialization | Uses Digit protobuf models (`mods/src/prime/proto/`, 15 `.proto` files) | repo memory | H | Optional | Behavioural |

### 3.13 Safety / guardrails

| # | Feature | Behaviour | Source | Conf | Class | Parity |
|---|---|---|---|---|---|---|
| G1 | Object tracker GC fix | Tracks IL2CPP objects to prevent manual deallocation during liveness calc | `parts/object_tracker.cc` | M | Core | Behavioural (HarmonyX may make this unnecessary) |
| G2 | Temp crash fixes patch | `tempcrashfixes` toggle in `[patches]` | live TOML | H | Core | Behavioural |
| G3 | Duplicate hook detection (fork-only) | Defensive check to avoid hooking the same target twice (PR #130) | README fork-delta table | M | Core | Behavioural |
| G4 | Per-subsystem patch toggles | 15 `[patches]` flags allow disabling any hook family for triage | live TOML | H | Core | Exact |
| G5 | Process-name guard | See B2 | — | H | Core | Redesign |

### 3.14 Distribution / install

| # | Feature | Behaviour | Source | Conf | Class | Parity |
|---|---|---|---|---|---|---|
| I1 | `version.dll` drop-in install | User copies the DLL into the game folder; replaces stub Windows file | `INSTALL.md` | H | Core | Native default install path in hybrid mode |
| I2 | GitHub Releases packaging | Zip + standalone `version.dll` + SHA256SUMS | repo `build/release-assets/`, fork README | H | Core | Behavioural |
| I3 | Symlink dev workflow | Devs symlink built DLL into game folder | repo memory `build-workflow.md` | H | Optional | Redesign |
| I4 | Mod config web tool | TOML files generated by https://modconfig.pages.dev (ToML header proves it) | live TOML header comment | H | Optional | Exact (must keep TOML schema stable) |

---

## 4. Hidden / non-obvious behaviours

These are easy to miss when porting if you only read the README:

1. **Hotkey grammar accepts pipe-separated alternates inside one binding**
   (e.g. `MOUSE1|MOUSE2`). The new mod must accept the same TOML strings or
   user configs will break silently. (`KEYMAPPING.md`, live TOML)
2. **`set_zoom_default` captures live state as the new default**, it is not
   merely a key that re-applies a configured value. The behaviour interacts
   with `use_presets_as_default`. (Inferred from `[graphics]` config block
   names — needs runtime confirmation.)
3. **`disable_galaxy_chat` literally removes the tab**, it does not just hide
   it; users with old TOMLs may assume the chat is "broken" if defaults flip.
4. **`disabled_banner_types` and `notify_banner_types` share the same string
   vocabulary** — that vocabulary must be exposed to users (~33 names).
5. **Notifications "experimental" categories may show raw placeholder text**
   because text resolution is generic. The TOML literally warns users. The
   port should preserve that warning + boundary.
6. **`auto_confirm_discovery` is dead config** (annotated "This setting is not
   used"). Do not silently re-enable behaviour during port.
7. **`[debug] live_query = true`** wires the mod into the AX live debug
   channel. This is internal tooling, not user-facing, and is fork-only.
8. **`[patches]` toggles are user-facing safety valves**, not just build flags.
   Users disable individual hook families when the game updates and a hook
   crashes. The port must keep this affordance.
9. **Sync emits to `spocks.club` by default** when a token is present. This is
   PII-adjacent and must remain explicit / opt-in in the rewrite.
10. **The mod ships a "battlelogs sent" record** (`patch_battlelogs_sent.json`)
    in the game folder. The port must either preserve this file (for
    deduplication) or migrate the data on first run.
11. **Hotkeys for show-screens overlap intentionally** (e.g. `show_events =
    "SHIFT-E"` and `show_system = "SHIFT-E"`). This is an artefact in the live
    TOML — at least one is wrong. Port must not silently "fix" without checking
    user intent.
12. **`show_chatside2` accepts `` `|] ``** — backtick or right-bracket. Both
    must work.
13. **The mod's process-name filter is `prime*`** (Steam binary is `prime.exe`
    /  `prime_Win64`). Do not assume `STFC*`.
14. **`select_timer` controls a double-tap window across all 1..8 ship
    selectors uniformly**, not per-ship. (live TOML inline comment)
15. **`MOUSE3` is bound to recall by default** alongside `R`. Users who change
    mouse bindings often forget recall is on a mouse button.

---

## 5. Technical debt / fragility in current mod

Captured so the rewrite can avoid recreating it:

- **Hand-rolled IL2CPP FFI** (`mods/src/il2cpp/`) duplicates work that
   `Il2CppInterop` solves generically for managed companion work. It remains
   part of the active native runtime while native owns hot paths.
- **~140 prime/ header wrappers** are essentially a manual mirror of the
  game's IL2CPP types. They must be kept in sync by hand.
- **Two large patch files** (`hotkeys.cc` ~850 lines and `sync.cc` ~2100 lines)
  mix many concerns. The port should split these along feature lines.
- **Two detour libraries coexist** (SPUD upstream, MinHook on the fork's `dev`
   branch). HarmonyX is useful for managed-side experiments, but it must not be
   assumed to replace native SPUD hooks on hot paths.
- **Memory operator override** in the Windows entry point is a footgun for a
   managed-only rewrite. In hybrid mode it remains a native-runtime concern.
- **`testpatches`** is shipped enabled by default in the live TOML, which means
  test code is part of the production runtime. The port should isolate test
  patches into a debug-only assembly.
- **Protobuf + cpr + libcurl + spdlog + nlohmann_json + EASTL + simdutf** is a
  large native dependency surface for what is essentially "post some JSON".
  Port can collapse most of this to `HttpClient` + `System.Text.Json`.

---

## 6. Candidate features that may not be worth carrying forward literally

Listed so they are not silently dropped — each must still appear in the parity
matrix even if redesigned.

| Feature | Why reconsider | Recommended treatment |
|---|---|---|
| Memory operator override (B5) | Managed companion does not need it, but native runtime still owns its own allocation concerns | Do not port to managed; document as native-only |
| Object tracker GC fix (G1) | May be redundant under HarmonyX prefix/postfix model | Verify at runtime; keep only if a real crash reproduces |
| Manual IL2CPP FFI (`il2cpp/`) | Duplicates Il2CppInterop for managed work | Keep native implementation where native owns hooks; use Il2CppInterop only in managed companion |
| Process-name guard (`prime*`) | Native and BepInEx load paths are different | Keep native guard for `version.dll`; use BepInEx target/filtering for managed plugin |
| `auto_confirm_discovery` (Q9) | Annotated unused | Drop config key; document removal |
| Experimental notification categories (N6) | Known to show raw placeholders | Keep the keys for compatibility; gate behind a single experimental flag |
| `testpatches` shipped on (G4) | Test code in production | Move into debug-only feature flag |
| Custom resolution lister (U7) | Game may have improved this since | Verify game-native behaviour first |

---

## 7. Inventory totals (for the parity matrix)

- **Bootstrap**: 5 features
- **Configuration**: 9 features
- **Hotkeys**: 27 features (including the GameFunction surface as one item)
- **Camera/Pan**: 8 features
- **UI scale/window**: 9 features
- **HUD/Cargo**: 6 features
- **Chat**: 5 features
- **Notifications service**: 9 features
- **Fleet QoL**: 5 features
- **QoL UX**: 9 features
- **Diagnostics**: 7 features
- **Sync**: 8 features
- **Safety**: 5 features
- **Distribution**: 4 features

**Total tracked items: 116** (some are aggregate / umbrella entries).
