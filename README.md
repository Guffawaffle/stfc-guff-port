# SmarterGPT Community Mod (`scmod`)

A managed (C# / BepInEx 6 / IL2CPP) companion for the *Star Trek Fleet
Command* Community Patch stack.
Maintained by [Guffawaffle](https://github.com/Guffawaffle) under the
[SmarterGPT](https://smartergpt.dev) umbrella.

> **Status: Hybrid companion runtime.**
> The plugin loads in BepInEx 6 IL2CPP and keeps the existing Community Patch
> TOML schema. When the native Community Patch `version.dll` is present, this
> managed plugin loads as a passive companion and leaves hot-path hooks,
> `community_patch.log`, and `community_patch_runtime.vars` ownership to the
> native runtime. Managed patch hooks and managed input routing are opt-in via
> `[control] managed_patch_hooks = true` and
> `[control] managed_input_router = true`.
> See [docs/architecture/hybrid-runtime-strategy.md](docs/architecture/hybrid-runtime-strategy.md)
> and [docs/parity/windows-parity-matrix.md](docs/parity/windows-parity-matrix.md).

## Lineage and attribution

This is a **clean-room managed companion** for the *Star Trek Fleet Command*
Community Patch ecosystem. It contains no source code from the projects below,
and exists only because of theirs. See [NOTICE.md](NOTICE.md) for the long form.

- **[Tashcan](https://github.com/Tashcan)** — author of `StfcTool` /
  `StfcDataExporter`. Every IL2CPP type and method name this mod hooks is
  knowable only because of his exporter.
- **Ripper.B5** — author of the original *Community Patch*. The TOML
  configuration schema, the `community_patch_*` filename family, and the
  hotkey grammar in this mod are his design, preserved verbatim so existing
  user configs and the [`modconfig.pages.dev`](https://modconfig.pages.dev)
  tool keep working.
- **[netniV](https://github.com/netniV)** — current maintainer of the C++
  Community Patch ([`netniV/stfc-mod`](https://github.com/netniV/stfc-mod)).
  The feature taxonomy, the per-subsystem patch architecture, and the
  data-sync design in this mod were learned from his work.

The active native Community Patch remains the low-latency runtime for hotkeys,
frame hooks, and current battle-log emission. In this workspace that code lives
in `/srv/stfc-mod` and deploys as `version.dll` beside `prime.exe`. The archived
`Guffawaffle/scmod-legacy` fork is historical context, not the current runtime
boundary.

## Why Not A Full Rebuild?

The original plan was a full managed rebuild. That was worth trying: BepInEx
IL2CPP, HarmonyX, and Il2CppInterop are excellent for introspection, managed
diagnostics, configuration, and companion features.

Live testing changed the conclusion. Reflection-heavy managed code added
visible hitching in the most sensitive input paths, and running managed Harmony
patches over targets already owned by native SPUD hooks produced a real
`coreclr.dll` crash. The practical architecture is now hybrid: native C++ owns
latency-sensitive in-game behaviour, while this repo owns managed companion and
control-plane work where C# is the right tool.

See [docs/architecture/hybrid-runtime-strategy.md](docs/architecture/hybrid-runtime-strategy.md)
for the current decision and
[docs/architecture/rewrite-architecture-decision.md](docs/architecture/rewrite-architecture-decision.md)
for the historical full-rebuild rationale that has since been superseded.

## How The Pieces Fit Together

| Piece | Repo | What it owns |
|---|---|---|
| Native Community Patch | `/srv/stfc-mod` | Active in-game `version.dll`; hotkeys, low-latency routing, native hooks, battle-log JSONL emission. |
| Managed scmod companion | this repo | BepInEx plugin; passive by default beside `version.dll`; future diagnostics, settings helpers, safe local control-plane surfaces, and non-hot-path orchestration. |
| Sidecar | `/srv/stfc-mod-sidecar` | Electron/Node UI and service layer; reads logs/JSONL/local APIs and presents overlays, log viewers, settings, and explicit user-driven controls. |

The sidecar should be thought of as outside the game. It does not inject into
STFC. It consumes data the mod stack emits and may send allowlisted local
requests to the managed companion when that control plane is explicitly enabled.

## Where to start reading

1. [docs/architecture/hybrid-runtime-strategy.md](docs/architecture/hybrid-runtime-strategy.md) — current runtime boundary and topology.
2. [docs/build-and-run.md](docs/build-and-run.md) — current build/deploy workflow and hybrid validation.
3. [docs/audit/current-mod-functionality-inventory.md](docs/audit/current-mod-functionality-inventory.md) — what the native mod does.
4. [docs/parity/windows-parity-matrix.md](docs/parity/windows-parity-matrix.md) — coverage/backlog matrix, no longer a replacement checklist.
5. [docs/plan/runtime-verification-gaps.md](docs/plan/runtime-verification-gaps.md) — what must be proven in a running game.
6. [docs/architecture/rewrite-architecture-decision.md](docs/architecture/rewrite-architecture-decision.md) — historical full-rebuild rationale, now superseded by the hybrid decision.
7. [docs/plan/handoff-summary.md](docs/plan/handoff-summary.md) — original project scaffold handoff.

## Repo layout

```
docs/             Audit, plan, parity, architecture documents
src/              Plugin source (BepInEx IL2CPP, .NET 6, C#)
  Bootstrap/      Plugin entry point + lifecycle
  Core/           Feature/patch registries, abstractions
  Patches/        HarmonyX patch classes (organized by subsystem)
  Interop/        Il2CppInterop helpers, IL2CPP bridge utilities
  Features/       Feature implementations grouped by domain
    Camera/       Zoom, pan momentum, presets
    UI/           Scaling, banners, chat, donation slider
    Input/        Hotkey routing, dispatch table, key parser
    Diagnostics/  Logging, live debug channel, error reporting
  Config/         TOML config schema + loader
  Utilities/      String, file, version helpers
tools/            Analysis and build helpers
  analysis/       Dump indexers, parity check scripts
  build/          Local build wrappers
tests/            Unit tests (pure C#) and integration test stubs
artifacts/        Build output (gitignored)
```

## Non-goals (phase 1)

See [docs/architecture/hybrid-runtime-strategy.md](docs/architecture/hybrid-runtime-strategy.md)
for the authoritative runtime boundary. In short: no gameplay automation, no
silent duplicate native/managed hooks, no default managed hot-path replacement,
and no sidecar injection into the game process.

## Companion projects

- **Native Community Patch** (`/srv/stfc-mod`) — active `version.dll` runtime
  for hotkeys, frame hooks, and battle-log emission.
- **[Guffawaffle/scmod-sidecar](https://github.com/Guffawaffle/scmod-sidecar)** —
  local Node.js/Electron/React UI that consumes
  `community_patch_battle_feed.jsonl`, reads settings/runtime files, and can
  grow into an allowlisted local control surface. MIT-licensed; mod-agnostic
  by design.
- **[Guffawaffle/scmod-legacy](https://github.com/Guffawaffle/scmod-legacy)** —
  archived C++ Community Patch fork kept for historical context.

## License

This mod is licensed under the **GNU General Public License v3.0 or later**
([LICENSE](LICENSE)) — matching the lineage license of the C++ Community
Patch we descend from. Third-party runtime dependencies retain their own
licenses; see [NOTICE.md](NOTICE.md).
