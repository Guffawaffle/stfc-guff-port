# Rebrand Note (April 2026)

> **Current runtime note:** names changed again in practice as the architecture
> pivoted. `scmod` now refers to the managed BepInEx companion/control-plane
> repo, not a full replacement for the native Community Patch. The active native
> runtime is `/srv/stfc-mod`, deployed as `version.dll`. The sidecar remains an
> external UI/service process and does not inject into STFC.

This repository was renamed during its planning/scaffold phase. Historical
planning documents under [`docs/`](.) were authored under the old working
name and reference the old identifiers. They are preserved as written for
historical accuracy.

## Identifier mapping

| Historical (in older docs) | Current |
|---|---|
| Repository: `stfc-guff-port` | `Guffawaffle/scmod` |
| Working name: "STFC Mod (Managed)" / "the rewrite" | **SmarterGPT Community Mod** (`scmod`) |
| BepInEx GUID: `com.guffawaffle.stfc-mod-managed` | `dev.smartergpt.communitymod` |
| Assembly: `StfcMod.Managed.dll` | `SmarterGPT.CommunityMod.dll` |
| Namespace root: `StfcMod.Managed.*` | `SmarterGPT.CommunityMod.*` |
| Csproj: `src/StfcMod.Managed.csproj` | `src/SmarterGPT.CommunityMod.csproj` |
| Workspace: `stfc-guff-port.code-workspace` | `scmod.code-workspace` |
| Sibling C++ fork: `Guffawaffle/stfc-mod` | `Guffawaffle/scmod-legacy` (archived) |
| Sibling sidecar: `Guffawaffle/stfc-mod-sidecar` | `Guffawaffle/scmod-sidecar` (rename pending) |
| Control-channel request file: `community_patch_dev_commands.jsonl` | `scmod_control_requests.jsonl` |
| Control-channel response file: `community_patch_dev_responses.jsonl` | `scmod_control_audit.jsonl` |

## What did **not** change

By design, every filename and config key inherited from Ripper.B5's
Community Patch lineage is preserved verbatim. Existing user TOMLs and
downstream tooling continue to work without migration.

- `community_patch_settings.toml`
- `community_patch.log`
- `community_patch_runtime.vars`
- `community_patch_battle_feed.jsonl`
- All TOML `[section]` and key names
- Hotkey grammar (`MOUSE1|MOUSE2`, modifiers, double-tap timing)

See [NOTICE.md](../NOTICE.md) for full lineage attribution and
[CHANGELOG.md](../CHANGELOG.md) for the rebrand entry.
