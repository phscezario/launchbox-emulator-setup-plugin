# AGENTS.md — LaunchBox Gamebox Emulator Setup Plugin

Context handoff for future sessions. The user-facing documentation is in
`README.md` (English + Português).

## What this repository is

A LaunchBox/Big Box plugin that replaces the old `_Config\*.bat` /
`ConfigEmuladores.bat` scripts as the single owner of emulator configuration.
It seeds missing configs from editable templates and repairs stale
installation/ROM paths in place. It never deletes files or user settings.

- Solution: `LaunchBoxEmulatorSetup.slnx`
- All projects target `net48`; output goes to `build\<Configuration>\`
- LaunchBox 14.1 runs on .NET 10 and loads plugins from
  `LaunchBox\Plugins\Gamebox Emulator Setup`

## Projects

| Project | Purpose |
|---------|---------|
| `EmulatorSetup.Core` | Engine, catalog, template patching, path resolution, registry, reporting, locales |
| `EmulatorSetup.UI` | WinForms forms (configure, emulator list, detail, log viewer) |
| `EmulatorSetup.Plugin` | `ISystemEventsPlugin` entry point, Tools menu items, startup run |
| `EmulatorSetup.CLI` | `list`, `detect`, `repair` commands |
| `EmulatorSetup.Tests` | xUnit tests (73 passing) |

## Build and test

```powershell
dotnet build LaunchBoxEmulatorSetup.slnx -c Release
dotnet test EmulatorSetup.Tests\EmulatorSetup.Tests.csproj -c Release
```

`.slnx` requires .NET SDK 9.0.200+; the CI workflows use `9.0.x` and
`dotnet restore/build/test` (not `nuget.exe`/`msbuild`, which do not reliably
understand `.slnx`).

## Deploy

```powershell
.\scripts\Deploy-Plugin.ps1
```

Default target: `D:\Jogos\_GAMEBOX\LaunchBox\Plugins\Gamebox Emulator Setup`.
The script:

- refuses to run while LaunchBox is open
- backs up previous binaries/templates to `_backup_<timestamp>` inside the plugin folder
- copies plugin binaries, `EmulatorSetup.CLI.exe`, `Locales`, `Templates`, `Images`
- seeds `settings.json` only when absent
- never touches `settings.json`, `Logs`, `Backups`

`System.Drawing.Common.dll` is deliberately **not** deployed: LaunchBox Core
already provides it, matching the RomM plugin's deployment.

## Architecture notes

- `LaunchBoxPaths` resolves the install root from `AppDomain.BaseDirectory`
  (`<root>\LaunchBox\Core` → `<root>`), with injectable user folders for tests.
- ROM root resolution order: per-emulator override → global `RomsPath` →
  RomM plugin `settings.json` `RomsPath` + `\romm\roms` → inferred from
  `IGame.ApplicationPath` → `<root>\Roms\romm\roms`. The RomM settings file is
  read-only; never write to it.
- Active emulator = registered in `LaunchBox\Data\Emulators.xml` **and**
  executable present. Present-but-unregistered is skipped by default.
- `EmulatorCatalog` has 24 definitions; 23 have templates; RetroArch has no
  managed configuration.
- Templates live in `Templates\<emulator>\...` (407 files) and are editable.
  Do not add caches, NAND dumps, `yuzu\keys`, `psvita\sce_pfs-cache`,
  `telemetry_id`, `window_state.ini`, `get-config.bat`, or `wrapper.json`.
- Managed-field patching:
  - INI/Qt INI: `key=value` qualified by `[section]`
  - XML: element text qualified by full element path
  - YAML: `key: value`
  - TOML: `key = value`, preserving quotes/trailing comments
  - `.reg`: seed whole key only when missing; otherwise patch token-bearing values
  - Project64: special handling of `Controller Dll` / `Controller Dll Ver`
- Writes are atomic, preserve encoding/BOM, and create `<file>.bak` only on the
  first change. Registry backups go to `Backups\<emulator>\`.
- Dry run is strictly read-only: no files, registry values, backups or logs.

## UI and plugin behavior

- Tools menu: **Gamebox: Configure Emulators** and **Gamebox: Emulators**.
- Startup run is controlled by `RunOnStartup` and skipped for `-recovery`.
- All UI strings come from `EmulatorSetup.Core\Locales\{en,pt-BR}.json`;
  keep both files in parity.
- `settings.json` keys: `InputType`, `PinballWidth`, `PinballHeight`,
  `RunOnStartup`, `AdoptRommRomsPath`, `RomsPath`, `Language`, `Emulators`.

## Current state (2026-12-19)

- Release build: 0 warnings / 0 errors.
- Tests: 73/73 passing.
- Plugin deployed to the live LaunchBox install with default `settings.json`.
- No real emulator config was modified: only dry runs and a temp-copy apply
  smoke test were performed against real data.
- Real LaunchBox configs still contain stale paths; the first live **Run setup**
  is intentionally left to the user.
- Pre-existing `.bak` files under the real root are unrelated to this plugin.

## Git

- Remote: `https://github.com/phscezario/launchbox-emulator-setup-plugin`
- `.opencode/` is ignored (session data must never be committed).
- `build/`, `obj/`, logs, `.bak` files and test results are ignored.
