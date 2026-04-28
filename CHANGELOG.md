# Changelog

All notable changes to **SmarterGPT Community Mod (`scmod`)** are documented
here. Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).
Versioning: [SemVer 2.0.0](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- Project rebranded from `stfc-guff-port` (working name) to
  **SmarterGPT Community Mod** (short name: `scmod`).
- GPL-3.0-or-later [LICENSE](LICENSE) and [NOTICE.md](NOTICE.md) with full
  lineage attribution to Tashcan, Ripper.B5, and netniV.
- Boot banner now logs maintainer + lineage attribution into
  `community_patch.log` on every plugin load.

### Changed
- BepInEx GUID: `com.guffawaffle.stfc-mod-managed` → `dev.smartergpt.communitymod`.
- BepInEx display name: `STFC Mod (Managed)` → `SmarterGPT Community Mod`.
- Assembly: `StfcMod.Managed.dll` → `SmarterGPT.CommunityMod.dll`.
- Root namespace: `StfcMod.Managed.*` → `SmarterGPT.CommunityMod.*`.
- Project files: `src/StfcMod.Managed.csproj` → `src/SmarterGPT.CommunityMod.csproj`;
  `tools/harness/StfcMod.Managed.Harness.csproj` →
  `tools/harness/SmarterGPT.CommunityMod.Harness.csproj`.
- Workspace file: `stfc-guff-port.code-workspace` → `scmod.code-workspace`.
- scmod-native control-channel filenames (our invention, not lineage):
  `community_patch_dev_commands.jsonl` → `scmod_control_requests.jsonl`;
  `community_patch_dev_responses.jsonl` → `scmod_control_audit.jsonl`.

### Preserved (intentional non-changes)

These names belong to Ripper.B5's Community Patch lineage and remain
byte-compatible so existing user TOMLs and downstream tooling (sidecar,
web modconfig) keep working without migration:

- `community_patch_settings.toml` (config)
- `community_patch.log` (file log)
- `community_patch_runtime.vars` (resolved-config dump)
- `community_patch_battle_feed.jsonl` (sidecar feed; emitter not yet
  ported — see `docs/plan/migration-from-cpp-fork.md` M2)
- All `[section]` and key names within the TOML schema
- Hotkey grammar (`MOUSE1|MOUSE2`, modifiers, double-tap timing)
