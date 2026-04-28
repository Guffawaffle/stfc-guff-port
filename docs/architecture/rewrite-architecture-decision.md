# Rewrite Architecture Decision

Status: **Accepted for phase 1 scaffolding.** Open to revisiting after the
first runtime-verified patches are in place.

---

## Why we are not just continuing the old structure

The C++ Community Patch lineage (now archived as `Guffawaffle/scmod-legacy`,
descended from `netniV/stfc-mod`) is a Windows DLL written in C++ that:

- ships as a `version.dll` proxy that hijacks the Windows DLL search order,
- exposes a hand-rolled IL2CPP FFI (`mods/src/il2cpp/`),
- mirrors ~140 game types in `mods/src/prime/*.h` headers that must be kept in
  sync with the game's IL2CPP layout by hand,
- patches the runtime via two different detour libraries (SPUD upstream,
  MinHook on the fork's `dev` branch),
- pulls in a large native dependency surface for what is effectively
  configuration loading, hooking, logging, and a few HTTP posts (toml++,
  spdlog, nlohmann_json, cpr, libcurl, protobuf, EASTL, simdutf, ...),
- mixes test code, sync code (~2100-line file), and hotkey dispatch (~850-line
  file) in single translation units.

These are pragmatic choices — the project predates good IL2CPP-aware managed
mod loaders. But they create avoidable per-game-update fragility and make it
hard to reason about which subsystem owns which behaviour.

A greenfield rewrite is justified because:

1. **Il2CppInterop + BepInEx IL2CPP** generates the type wrappers automatically
   from the running game, eliminating the manual `prime/*.h` mirror and
   collapsing ~50% of the per-update maintenance burden.
2. **HarmonyX** provides prefix/postfix/transpiler patching with a stable API,
   removing the SPUD/MinHook duality.
3. **Managed code** (.NET 6) gives us strong typing across config, hotkey
   bindings, and IL2CPP type access without writing FFI by hand.
4. **Smaller dependency surface** — `HttpClient`, `System.Text.Json`, a TOML
   parser like `Tomlyn` or `Tommy`, and the BepInEx logger replace the entire
   spdlog / cpr / libcurl / nlohmann_json / EASTL / simdutf stack.
5. The audit (see `docs/audit/...`) shows the hard part of this mod is not
   "what to patch", it is "how to keep configuration / hotkey / banner
   semantics stable across game updates". The new stack lets us spend our
   complexity budget on those semantics rather than on FFI plumbing.

---

## Chosen stack

| Concern | Choice | Why |
|---|---|---|
| Loader | **BepInEx 6 IL2CPP** (Windows) | De facto standard for IL2CPP Unity mods; handles bootstrap, plugin discovery, dependency ordering |
| IL2CPP bridge | **Il2CppInterop** (bundled with BepInEx 6 IL2CPP) | Auto-generates managed wrappers for game types; removes hand-written FFI |
| Patching (managed surface) | **HarmonyX** | Stable, well-known prefix/postfix/transpiler model; works on IL2CPP-bridged methods |
| Patching (low-level / managed-unsafe) | **MonoMod RuntimeDetour** | Fallback for cases where Harmony's signature requirements do not fit |
| Patching (native-only) | **MinHook** (last resort) | Only for genuinely unmanaged game-side code |
| Language / runtime | **C# / .NET 6** (matches BepInEx 6 IL2CPP target) | One language for whole mod |
| Config | **TOML** via `Tomlyn` | Drop-in compatible with existing `community_patch_settings.toml`; serializer keeps the *_parsed.toml round-trip |
| Logging | **BepInEx logger** + a custom file sink writing `community_patch.log` | Preserve existing log filename; reuse existing on-disk log location |
| HTTP / sync | **`HttpClient`** | Replaces cpr/libcurl |
| Serialisation (sync) | **`System.Text.Json`** primarily; protobuf only if a target endpoint requires the existing schema | Reduce native-protobuf dependency |
| Build | **`dotnet build`** with a single `SmarterGPT.CommunityMod.csproj` | Standard tooling |
| Tests | **xUnit** for pure logic (key parser, TOML round-trip, banner-list parsing); manual runtime verification for patches | Low ceremony |

### Why MinHook is fallback rather than primary architecture

The existing fork's `dev` branch uses MinHook directly because it predates a
stable HarmonyX experience on IL2CPP. In the new stack:

- **Most useful patches target managed (IL2CPP-bridged) game code** —
  `NavigationZoom::Update`, `ScreenManager::Update`, `ToastObserver::EnqueueToast`,
  `TransitionManager::Awake`, etc. These are reachable from HarmonyX through
  Il2CppInterop and do not need a raw native trampoline.
- **HarmonyX gives us multiple patches per target** without the duplicate-hook
  collisions that motivated PR #130 in the old codebase.
- **MinHook should only appear** when patching code that is genuinely native
  (e.g. anti-tamper or platform-bound shims) and not exposed as IL2CPP. So
  far the audit shows nothing of that shape.
- Keeping MinHook as a fallback means we can still solve the rare native-only
  case without making it the spine of the project.

---

## How features are organised in the new repo

```
src/
  Bootstrap/      Plugin entry, lifecycle (Load/Unload), patch ordering
  Core/           IFeature, IPatch, FeatureRegistry, PatchRegistry, gating logic
  Patches/        HarmonyX patch classes, organized by target subsystem:
                    NavigationZoomPatches, NavigationPanPatches,
                    ScreenManagerPatches, TransitionManagerPatches,
                    ToastObserverPatches, ChatTabsPatches,
                    RewardsScreenPatches, etc.
  Interop/        Il2CppInterop helpers, type lookups, safe-cast wrappers,
                    Win32 P/Invoke for window / DPI / OS toast
  Features/
    Camera/       ZoomService, PanService — own the *behaviour*, while
                    Patches/ owns the *attachment point*
    UI/           UiScaleService, WindowService, BannerSuppressor,
                    ChatNavigator, ScreenNavigator, CargoToggleHandler,
                    ViewerDismissHandler, EscapeHandler, CursorService
    Input/        KeyParser, GameFunction enum, BindingProfiles,
                    HotkeyService, ActionRouter, FleetSelectHandler,
                    QuitHandler, MoveKeyBlocker
    Diagnostics/  Logger, LogLevelHandler, NotificationService,
                    BattleLogParser, BattleLogStore, FleetBarObserver,
                    LiveDebugChannel
  Config/         TomlConfigLoader, Defaults, RuntimeVarsWriter,
                    BannerTypes, ModConfig (typed POCO root)
  Utilities/      File paths, version constants, string helpers
```

The split between `Patches/` and `Features/` is deliberate:

- `Patches/` answers *"where in the game do we attach?"*
- `Features/` answers *"what behaviour do we provide once attached?"*

A feature class typically holds the policy and per-frame state; its associated
patch class is a thin Harmony shim that calls into the feature.

---

## How config is structured

- One TOML file: `community_patch_settings.toml` (game folder). **Schema must
  be byte-compatible with the existing mod** so that `modconfig.pages.dev`
  generated configs continue to work unchanged.
- One typed root: `ModConfig` POCO with nested sections matching the existing
  TOML blocks: `[buffs]`, `[control]`, `[graphics]`, `[patches]`,
  `[shortcuts]`, `[ui]`, `[notifications]`, `[sync]`, `[debug]`.
- One default provider: `Config/Defaults` mirrors `mods/src/defaultconfig.h`.
- Two output files preserved: `*_parsed.toml` (echo of resolved values) and
  `community_patch_runtime.vars` (flat key=value).
- All hotkey bindings are stored as **strings** in TOML and parsed by
  `Features/Input/KeyParser`. The parser must accept the existing grammar
  (`MOD-MOD-KEY`, pipe alternates, `MOUSEn`, function keys) so old user
  configs are not broken.

---

## How diagnostics / logging are handled

- Single `Logger` abstraction wraps the BepInEx logger.
- A file sink writes `community_patch.log` to the game folder using the same
  filename and folder convention as the old mod.
- `Features/Diagnostics/LogLevelHandler` reuses the
  `CTRL-SHIFT-F7..F12` hotkeys to swap level live.
- `Features/Diagnostics/LiveDebugChannel` is the landing zone for the AX live
  query channel (`[debug] live_query`). Initially a stub.
- All errors that abort patch installation must be reported through the
  logger and must **never** crash the game; a failed patch should disable
  itself and continue.

---

## How runtime patch targeting is isolated

- Type lookups are centralised in `Interop/GameTypes.cs`. No feature class
  imports IL2CPP types directly except through this module.
- When a target type or method is missing (because the game updated and
  signatures drifted), the affected feature is disabled with a single warning
  log line and the rest of the mod continues to load.
- Patch registration is done through `Core/PatchRegistry`, which guarantees a
  given target method is patched at most once per process (carries forward
  the spirit of fork-only PR #130 / G3).

---

## How to minimise breakage when STFC updates

1. **Centralise IL2CPP type/method lookups** in one module (`Interop/GameTypes`).
   When a build breaks, repairs happen in one place.
2. **Each feature must degrade independently.** A failed `NavigationZoom`
   patch does not take down banner suppression.
3. **Keep `[patches]` user-facing toggles** so end users can disable a
   misbehaving subsystem without uninstalling.
4. **Pin the BepInEx version** but make it user-replaceable; document in
   `docs/install.md`.
5. **Keep a regression smoke list** in `docs/plan/runtime-verification-gaps.md`.

---

## Explicit non-goals for phase 1

- **No macOS or Linux support.** Anything that mentions Apple, dylib,
  NSFileManager, X11, syslog, Swift launcher, etc. is out of scope.
- **No Mac/Linux launcher.** BepInEx handles loading on Windows; nothing else.
- **No new features beyond audited parity.** The rewrite must reach the same
  user-visible behaviour set before adding anything.
- **No installer GUI or auto-updater.** Manual install plus GitHub Releases is
  enough for phase 1; existing user expectation is "drop a DLL in the folder."
- **No protobuf-based sync at first.** The sync subsystem is P2; if reached,
  start from the simplest endpoint shape and only add protobuf if a target
  requires it.
- **No port of `testpatches`.** Test-only patches will live in a separate
  debug-only build configuration.
- **No port of `B5` (memory operator override) or `Q9` (`auto_confirm_discovery`).**
  See parity matrix "Drop / explicitly retired".

---

## Risks specific to this architecture choice

- **Il2CppInterop wrapper drift** — when the game updates, regenerated
  wrappers may rename types. Mitigated by `Interop/GameTypes` indirection.
- **HarmonyX performance on hot paths** (`NavigationZoom::Update`,
  `ScreenManager::Update` are per-frame) needs runtime verification. Tracked
  in `docs/plan/runtime-verification-gaps.md`.
- **TOML schema lock-in** — to stay compatible with `modconfig.pages.dev` we
  must not rename keys, even when they are awkward.
- **BepInEx 6 IL2CPP is still actively evolving.** Pin a specific release in
  `docs/install.md`.
