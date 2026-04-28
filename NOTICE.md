# NOTICE

**SmarterGPT Community Mod (`scmod`)** — a managed (C# / BepInEx 6 / IL2CPP)
mod for *Star Trek Fleet Command*.

Copyright © 2026 Guffawaffle and the SmarterGPT contributors.
Licensed under the GNU General Public License v3.0 or later. See [LICENSE](LICENSE).

---

## Lineage and attribution

This project is a **clean-room reimplementation**. No source code from the
projects below is included in this repository. The work is possible because
of theirs, and is documented here as the only way that debt can be repaid:

### Tashcan — IL2CPP introspection

[Tashcan](https://github.com/Tashcan)'s `StfcTool` and `StfcDataExporter`
are the basis of every IL2CPP type and method name this mod hooks. Without
his exporter the game's managed surface would be opaque.

### Ripper.B5 — original Community Patch

The Community Patch for *Star Trek Fleet Command*, originally authored by
**Ripper.B5**, defines the configuration surface this mod preserves verbatim:

- The `community_patch_settings.toml` schema, including all `[shortcuts]`,
  `[notify]`, `[patches]`, `[zoom]`, `[toast]`, and `[chat]` sections.
- The on-disk filename family: `community_patch_settings.toml`,
  `community_patch.log`, `community_patch_runtime.vars`,
  `community_patch_battle_feed.jsonl`.
- The hotkey grammar (modifier composition, `MOUSE1|MOUSE2` alternates,
  double-tap timing, `KEYMAPPING.md` vocabulary).

These interfaces are kept byte-compatible with Ripper's design so that
existing user TOMLs and the [`modconfig.pages.dev`](https://modconfig.pages.dev)
configuration tool continue to work unchanged.

### netniV — C++ Community Patch continuation

The continuation of the Community Patch by [netniV](https://github.com/netniV)
([`netniV/stfc-mod`](https://github.com/netniV/stfc-mod)) provided the
feature taxonomy this mod's parity matrix tracks against, the per-subsystem
patch architecture, and the design of the data-sync subsystem
(spocks.club integration, multi-target dispatch, in-process battle-log
decoding).

### Guffawaffle — fork maintainer and rewrite sponsor

[Guffawaffle](https://github.com/Guffawaffle) maintained the C++ fork
(now archived as [`Guffawaffle/scmod-legacy`](https://github.com/Guffawaffle/scmod-legacy))
that bridged the gap between netniV's mainline and this managed rewrite,
and authored the companion sidecar
([`Guffawaffle/scmod-sidecar`](https://github.com/Guffawaffle/scmod-sidecar))
that consumes this mod's battle feed.

---

## Third-party components

This mod links against, but does not include source from, the following
runtime dependencies (each retains its own license):

| Component | Version | License |
|---|---|---|
| [BepInEx 6 (IL2CPP)](https://github.com/BepInEx/BepInEx) | `6.0.0-be.725` | LGPL-2.1 |
| [Il2CppInterop](https://github.com/BepInEx/Il2CppInterop) | `1.5.0-ci.620` | LGPL-2.1 |
| [HarmonyX](https://github.com/BepInEx/HarmonyX) | `2.13.0` | MIT |
| [Tomlyn](https://github.com/xoofx/Tomlyn) | `0.17.0` | BSD-2-Clause |

## Trademarks

*Star Trek Fleet Command* is a trademark of Scopely / Digit Game Studios.
This project is unaffiliated with, and not endorsed by, the rights holders.
It is a fan-made client-side modification distributed under the GPL.
