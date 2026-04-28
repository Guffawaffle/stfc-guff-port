# Build and Run

> Phase A: this project does **not** build a working plugin yet. The csproj
> is intentionally bare so we do not pull pre-release packages that may drift
> before Phase B begins.

## Future expected workflow (Phase B onwards)

```pwsh
# Restore + build (after Phase B adds package references)
dotnet build src/SmarterGPT.CommunityMod.csproj -c Release

# Output
# artifacts/SmarterGPT.CommunityMod.dll
```

## Install (Phase B onwards)

1. Install BepInEx 6 IL2CPP into the STFC game folder (pinned version
   documented in this file once Phase B chooses one).
2. Copy `SmarterGPT.CommunityMod.dll` into `BepInEx/plugins/SmarterGPT.CommunityMod/`.
3. Launch the game; the plugin should appear in BepInEx's console log and
   `community_patch.log` should appear in the game folder.

## Config

The plugin reads `community_patch_settings.toml` from the game folder. The
schema is intentionally byte-compatible with the existing C++ mod's TOML so
that user configs (and `modconfig.pages.dev` exports) Just Work.

See [`docs/parity/windows-parity-matrix.md`](parity/windows-parity-matrix.md)
for the per-key parity status.

## Diagnostics artefacts (matches old mod)

| File (game folder) | Purpose |
|---|---|
| `community_patch.log` | Runtime log |
| `community_patch_settings.toml` | User input |
| `community_patch_settings_parsed.toml` | Echo of resolved config |
| `community_patch_runtime.vars` | Flat key=value resolved config |
