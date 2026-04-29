# Build and Run

This repo builds the managed BepInEx companion. In the current hybrid runtime,
the native Community Patch in `/srv/stfc-mod` is still the active in-game
runtime and deploys as `version.dll` beside `prime.exe`.

## Current Workflow

Build the managed companion:

```sh
cd /srv/stfc-guff-port
axf run scmod build --json
```

Deploy the managed companion and relaunch the game:

```sh
cd /srv/stfc-guff-port
axf run scmod cycle --json
```

Deploy the native Community Patch hot-path runtime:

```sh
cd /srv/stfc-mod
axf run stfc-mod cycle --json
```

Use the native provider for native hook/log health, and the managed provider
for BepInEx companion health.

## Hybrid Install Rule

If `version.dll` exists beside `prime.exe`, the managed plugin must stay passive
by default:

```toml
[control]
managed_patch_hooks = false
managed_input_router = false
```

With that setup:

- Native C++ owns `community_patch.log`, `community_patch_runtime.vars`,
   hotkeys, frame hooks, and current battle-log JSONL emission.
- Managed scmod loads through BepInEx and writes its boot status to
   `BepInEx/LogOutput.log`.
- `axf run scmod cycle --json` treats the BepInEx boot log as the managed
   success signal when native `version.dll` is present.

Only set `managed_patch_hooks = true` for an isolated managed-hook experiment.
Do not leave it enabled with native `version.dll` unless you are explicitly
testing duplicate hook behavior.

## Crash Recovery

If the game crashes on load and Windows reports `prime.exe` faulting inside
`coreclr.dll`, check `BepInEx/ErrorLog.log`.

A known bad hybrid state is native `version.dll` plus managed Harmony hooks on
the same IL2CPP target. The observed crash signature was:

```text
System.AccessViolationException
BuffService.IsBuffConditionMet
```

Recovery options:

- Keep native runtime: leave `version.dll` installed and keep
   `[control] managed_patch_hooks = false`.
- Managed-hook experiment: remove or rename `version.dll`, then enable only the
   managed feature under test.

## Validation Commands

```sh
cd /srv/stfc-mod
axf run stfc-mod game-running --json
axf run stfc-mod log-boot --json

cd /srv/stfc-guff-port
axf run scmod postflight --json
axf run scmod log-boot --summary --json
```

Expected hybrid managed boot lines in `BepInEx/LogOutput.log`:

```text
Native: version.dll detected
Native Community Patch version.dll detected; managed patch hooks disabled.
Managed companion loaded without installing Harmony patches.
```

## Config

The stack continues to use `community_patch_settings.toml` from the game
folder. The schema is intentionally compatible with the native Community Patch
so user configs and `modconfig.pages.dev` exports continue to work.

## Runtime Artifacts

| File | Owner in hybrid mode | Purpose |
|---|---|---|
| `community_patch.log` | Native Community Patch | Native boot, hook install, runtime events |
| `community_patch_settings.toml` | Shared input | User configuration |
| `community_patch_runtime.vars` | Native Community Patch | Resolved configuration used by native runtime |
| `community_patch_battle_feed.jsonl` | Native Community Patch | Current sidecar battle feed |
| `BepInEx/LogOutput.log` | BepInEx/managed scmod | Managed companion boot and diagnostics |
| `BepInEx/ErrorLog.log` | BepInEx/managed scmod | Managed runtime crash details |
