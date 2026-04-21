# stfc-guff-port

Greenfield Windows-only rewrite of the STFC Community Mod, targeting the modern
BepInEx IL2CPP / HarmonyX stack.

> **Status: planning + scaffold only.** No feature parity has been implemented yet.
> The goal of this initial pass is to capture an exhaustive audit of the existing
> mod and produce a parity roadmap so that future work can proceed
> category-by-category without rediscovering scope.

## Reference implementation

The current behaviour, configuration shape, and feature set is sourced from the
sibling repository `stfc-mod` (Guffawaffle's fork of `netniV/stfc-mod`).
That fork is a C++ project that hooks IL2CPP via SPUD/MinHook and proxies
`version.dll`. This project is **not** a continuation of that codebase; it is a
clean rewrite that intends to reach behavioural parity from a different
foundation.

## Why a rewrite?

See [docs/architecture/rewrite-architecture-decision.md](docs/architecture/rewrite-architecture-decision.md).
Short version: the existing mod is a C++ proxy DLL with a hand-rolled FFI layer
into IL2CPP. The Unity / IL2CPP modding ecosystem now has well-supported tooling
(BepInEx IL2CPP, HarmonyX, Il2CppInterop) that solves the same problems with
lower per-update fragility.

## Where to start reading

1. [docs/plan/handoff-summary.md](docs/plan/handoff-summary.md) — start here.
2. [docs/audit/current-mod-functionality-inventory.md](docs/audit/current-mod-functionality-inventory.md) — what the existing mod does.
3. [docs/parity/windows-parity-matrix.md](docs/parity/windows-parity-matrix.md) — feature-by-feature port plan.
4. [docs/architecture/rewrite-architecture-decision.md](docs/architecture/rewrite-architecture-decision.md) — chosen stack.
5. [docs/plan/greenfield-project-plan.md](docs/plan/greenfield-project-plan.md) — phased build plan.
6. [docs/plan/rough-roadmap.md](docs/plan/rough-roadmap.md) — checkpoint roadmap.
7. [docs/plan/runtime-verification-gaps.md](docs/plan/runtime-verification-gaps.md) — what we cannot prove from source.
8. [docs/plan/open-questions-and-assumptions.md](docs/plan/open-questions-and-assumptions.md) — unresolved items.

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
new features beyond what the old mod already provides.

## Licence

Inherits from the upstream mod (GPLv3) since behavioural parity is the goal and
some patch shapes will mirror upstream logic. See `LICENSE` (to be added before
the first public release).
