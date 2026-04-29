# SmarterGPT Community Mod (`scmod`)

A managed (C# / BepInEx 6 / IL2CPP) mod for *Star Trek Fleet Command*.
Maintained by [Guffawaffle](https://github.com/Guffawaffle) under the
[SmarterGPT](https://smartergpt.dev) umbrella.

> **Status: Hybrid companion runtime.**
> The plugin loads in BepInEx 6 IL2CPP, round-trips the existing
> Community Patch TOML schema, and writes `community_patch.log` /
> `community_patch_runtime.vars` to the game folder. The managed runtime is
> now treated as the SmarterGPT companion/control-plane surface; latency-critical
> input routing remains opt-in via `[control] managed_input_router = true`.
> See [docs/architecture/hybrid-runtime-strategy.md](docs/architecture/hybrid-runtime-strategy.md)
> and [docs/parity/windows-parity-matrix.md](docs/parity/windows-parity-matrix.md).

## Lineage and attribution

This is a **clean-room reimplementation** of the *Star Trek Fleet Command*
Community Patch. It contains no source code from the projects below, and
exists only because of theirs. See [NOTICE.md](NOTICE.md) for the long form.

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

The C++ fork that preceded this rewrite —
[`Guffawaffle/scmod-legacy`](https://github.com/Guffawaffle/scmod-legacy)
(formerly `Guffawaffle/stfc-mod`) — remains the low-latency hot-path
reference. The BepInEx runtime is still developed in this repository, but its
default role is companion/control-plane work rather than replacing every native
input path.

## Why a rewrite?

See [docs/architecture/rewrite-architecture-decision.md](docs/architecture/rewrite-architecture-decision.md).
Short version: the C++ lineage is a proxy DLL with a hand-rolled FFI
layer into IL2CPP. The Unity / IL2CPP modding ecosystem now has
well-supported tooling (BepInEx IL2CPP, HarmonyX, Il2CppInterop) for
diagnostics, managed orchestration, and companion features. In practice,
reflection-heavy managed code is not the right default for ultra-hot input
routing, so the project now uses a hybrid strategy: keep managed features where
they are strong, and keep the native/SPUD path as the performance baseline for
latency-sensitive controls.

## Where to start reading

1. [docs/plan/handoff-summary.md](docs/plan/handoff-summary.md) — start here.
2. [docs/audit/current-mod-functionality-inventory.md](docs/audit/current-mod-functionality-inventory.md) — what the existing mod does.
3. [docs/parity/windows-parity-matrix.md](docs/parity/windows-parity-matrix.md) — feature-by-feature port plan.
4. [docs/architecture/hybrid-runtime-strategy.md](docs/architecture/hybrid-runtime-strategy.md) — current runtime boundary.
5. [docs/architecture/rewrite-architecture-decision.md](docs/architecture/rewrite-architecture-decision.md) — original stack decision.
6. [docs/plan/greenfield-project-plan.md](docs/plan/greenfield-project-plan.md) — phased build plan.
7. [docs/plan/rough-roadmap.md](docs/plan/rough-roadmap.md) — checkpoint roadmap.
8. [docs/plan/runtime-verification-gaps.md](docs/plan/runtime-verification-gaps.md) — what we cannot prove from source.
9. [docs/plan/open-questions-and-assumptions.md](docs/plan/open-questions-and-assumptions.md) — unresolved items.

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

See [docs/architecture/rewrite-architecture-decision.md](docs/architecture/rewrite-architecture-decision.md#non-goals)
for the authoritative list. In short: no Mac, no Linux, no installer GUI, no
new features beyond what the C++ Community Patch lineage already provides
(with one explicit exception: the
[`scmod-sidecar`](https://github.com/Guffawaffle/scmod-sidecar) control
channel, which is a greenfield managed-runtime capability not present in
the C++ lineage).

## Companion projects

- **[Guffawaffle/scmod-sidecar](https://github.com/Guffawaffle/scmod-sidecar)** —
  local Node.js + React UI that consumes
  `community_patch_battle_feed.jsonl` and (later) drives the scmod control
  channel. MIT-licensed; mod-agnostic by design.
- **[Guffawaffle/scmod-legacy](https://github.com/Guffawaffle/scmod-legacy)** —
  archived C++ Community Patch fork. Kept as a parity-plus reference while
  this port catches up; not recommended for daily use.

## License

This mod is licensed under the **GNU General Public License v3.0 or later**
([LICENSE](LICENSE)) — matching the lineage license of the C++ Community
Patch we descend from. Third-party runtime dependencies retain their own
licenses; see [NOTICE.md](NOTICE.md).
