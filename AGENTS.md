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
| `EmulatorSetup.Core` | Engine, catalog, template patching, path resolution, registry, reporting, locales, tools services (`Tools\`) |
| `EmulatorSetup.UI` | WinForms forms (configure, emulator list, detail, log viewer, tools) |
| `EmulatorSetup.Plugin` | `ISystemEventsPlugin` entry point, Tools menu items, startup run |
| `EmulatorSetup.CLI` | `list`, `detect`, `repair` commands |
| `EmulatorSetup.Tests` | xUnit tests (113 passing) |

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
- backs up previous binaries/templates/modes to `_backup_<timestamp>` inside the plugin folder
- copies plugin binaries, `EmulatorSetup.CLI.exe`, `Locales`, `Templates`, `Images`, `Modes`
- refreshes `Vendor\README.md` only; never deletes or overwrites other files in `Vendor`
- `-MigrateLegacyConfig` copies `_Config\_dependencias`, `_portais` and `_joystick` into `Vendor\Dependencies`, `Vendor\Portals`, `Vendor\Controllers` without overwriting; never runs automatically
- seeds `settings.json` only when absent
- never touches `settings.json`, `Logs`, `Backups`, `Vendor` contents

`System.Drawing.Common.dll` is deliberately **not** deployed: LaunchBox Core
already provides it, matching the RomM plugin's deployment.

## Architecture notes

- `LaunchBoxPaths` resolves the install root from `AppDomain.BaseDirectory`
  (`<root>\LaunchBox\Core` → `<root>`), with injectable user folders for tests.
- ROM root resolution order: per-emulator override → global `RomsPath` →
  RomM plugin `settings.json` `RomsPath` + `\romm\roms` → inferred from
  `IGame.ApplicationPath` → `<root>\Roms\romm\roms`. `EmulatorCatalog` maps each
  emulator key to its system folder(s) below `romm\roms` (`RommSubfolder` /
  `RommSubfolders`, matching `\\Server-ByakkoKa\roms`); `RomRootResolver.Resolve`
  appends the primary folder to the resolved base and returns both the
  per-emulator `Path` and the shared `BasePath` (an override may already include
  one of the emulator's system folders). `SetupRunner` reports `Path` and
  renders templates with `BasePath` because templates append their own system
  folder (e.g. `{{RomRoot}}\WiiU`). The RomM settings file is read-only; never
  write to it.
- Active emulator = registered in `LaunchBox\Data\Emulators.xml` **and**
  executable present. Present-but-unregistered is skipped by default.
- `EmulatorCatalog` has 24 definitions; 23 have templates; RetroArch has no
  managed configuration.
- Templates live in `Templates\<emulator>\...` (409 files) and are editable.
  Do not add caches, NAND dumps, `yuzu\keys`, `psvita\sce_pfs-cache`,
  `telemetry_id`, `window_state.ini`, `get-config.bat`, or `wrapper.json`.
  MAME's template searches the actual share arcade folders (`ArcadeClassics`,
  `ArcadeHacks`, `ArcadeMisc`, `Cave`, `CPS`, `NeoGeo`, `Naomi`, `Atomiswave`,
  `Model2`, `STV`, `System22`); `PlatformLayout` maps platform names to those
  same folders.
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
- `Modes\` holds tracked GAMEBOX/ARCADE/LPT Switch inputs (11 files);
  `Modes\Generated\` is ignored and receives generated `ArcadeBoot.bat` /
  `LPTSwitchBoot.bat` (`%1` replaced with the install root).
- `Vendor\` is ignored by Git except `Vendor\README.md`; binaries are never
  committed or included in release ZIPs. Subfolders: `Dependencies`, `Portals`,
  `Controllers`, `Controllers\X360CE\Settings`.
- Tools services in `EmulatorSetup.Core\Tools`:
  - `VendorToolsService` — dependency/portal status + install via `IProcessRunner`
    (`msiexec.exe /i "<file>"` for MSI), catalog order preserved, dry run never
    calls the runner.
  - `ControllerToolsService` — XPadder `WIN7RTM` AppCompat merge + registry
    backup, XPadder/X360CE launch + startup `.lnk`, X360CE presets copied to
    `%PROGRAMDATA%\X360CE\Settings`, ViGEmBus + HidHide then PPJoy installers.
  - `ModesService` — copies `Emulators.xml` variants with backup under
    `Backups\Modes`, generates boot scripts under `Modes\Generated`, creates
    standard `.lnk` startup shortcuts (`BIGBOX`, `ArcadeBoot`, `LPTSwitchBoot`),
    copies legacy Windows platform XMLs to `LaunchBox\Data\Platforms\<name>.xml`.
  - `PinballToolsService` — read-only VPinMAME DLL/Bass/COM/ini status and
    manual COM repair: ShellExecute `runas` (UAC) on `cmd.exe /d /s /c
    "cd /d <VPinMAME> && <regsvr32> /s <dll>"` (`System32\regsvr32.exe` for
    `VPinMAME64.dll`, `SysWOW64\regsvr32.exe` for `VPinMAME.dll`) so
    `Bass64.dll`/`Bass.dll` resolve, then re-reads the CLSID and reports
    failure if it still does not point to the current DLL; never
    copies/downloads DLLs, dry run never calls the runner.
  - `ToolOutcome.Status` uses `ToolActionStatus`; `Message` holds locale keys
    (`tools.message.*`) or raw process errors.

## UI and plugin behavior

- Tools menu: **Gamebox: Settings**, **Gamebox: Emulators** and
  **Gamebox: Tools** (tabbed form: Dependencies, Store portals, Controllers,
  Pinball, Machine modes; global dry-run checkbox).
- Forms call `UiKit.ConfigureForm` (`AutoScaleMode.Dpi`, 96x96 design
  dimensions) so layouts scale at higher DPI; AutoSize GroupBoxes are clamped
  to their content bottom and ListView columns are measured/fitted at runtime
  (`UiKit.FitListColumns`, `EmulatorsListForm.ResizeColumns`) because ListView
  column widths are not DPI-scaled.
- Startup run is controlled by `RunOnStartup` and skipped for `-recovery`.
- All UI strings come from `EmulatorSetup.Core\Locales\{en,pt-BR}.json`;
  keep both files in parity.
- `settings.json` keys: `InputType`, `PinballWidth`, `PinballHeight`,
  `RunOnStartup`, `AdoptRommRomsPath`, `RomsPath`, `Language`, `Emulators`.

## Current state (2026-12-25)

- Visual Pinball now manages `VPinballX.ini` (`[Player] PlayfieldWidth`/
  `PlayfieldHeight` decimal tokens + `[Plugin.PinMAME] PinMAMEPath`; portable
  ini next to the exe when present, else `%APPDATA%\VPinballX\VPinballX.ini`),
  VPinMAME `HKCU\Software\Freeware\Visual PinMame\globals` path values
  (non-path globals and per-game keys untouched) and the legacy
  `HKCU\SOFTWARE\Visual Pinball\DX9\Player` target. `VPinballX.ini` uses
  `PartialTemplate = true` so "Restore template" patches only managed fields
  instead of overwriting the user's full VPX config. New Pinball tab in
  `Gamebox: Tools` shows status and runs elevated `regsvr32` COM repair using
  existing DLLs only (never copy/download).
- Branch `release/romm-paths`: per-emulator ROM root now appends the system
  subfolder below `romm\roms` (mapping in `EmulatorCatalog`); MAME template and
  `PlatformLayout` use the real share folder names instead of `Arcade` /
  `NeoGeo64`. Templates still receive the shared base root, keeping
  `gamebox-sync-setup` compatible.
- Plugin icon replaced with a generic game controller (`Images\ico.png` and
  multi-size `Images\ico.ico`); menu items now return independent bitmap
  instances (never a shared cached `Image`, since LaunchBox may dispose it) and
  log unexpected menu failures to the plugin log before showing the error.
- Menu settings item renamed **Gamebox: Configurações** / **Gamebox: Settings**
  (en/pt-BR locale keys in parity); all forms now scale with DPI and fit
  columns/content without clipping (verified at 144 DPI / 150% with screenshots).
- Release build: 0 warnings / 0 errors.
- Tests: 113/113 passing.
- Plugin deployed to the live LaunchBox install with default `settings.json`;
  30 legacy support files copied into `Vendor` (Dependencies, Portals,
  Controllers + X360CE Settings) via `Deploy-Plugin.ps1 -MigrateLegacyConfig`.
- `gamebox-sync-setup` now reads emulator templates from the plugin
  (`Templates\`) with token rendering; `--config-only` smoke tests on temp roots
  (gamepad and arcade) passed with no unresolved tokens. New single-file
  `GameboxSyncSetup.exe` (161,897,520 bytes) published to
  `D:\Jogos\_GAMEBOX\GameboxSyncSetup.exe`.
- Vita3K wrapper config moved to `Apps\EmulatorExtensions\psvita\wrapper.json`;
  cache moved to `Apps\EmulatorExtensions\psvita\sce_pfs-cache` (wrapper source
  updated and rebuilt).
- `_GAMEBOX\_Config` and `_GAMEBOX\ConfigEmuladores.bat` removed after validation.
  Full backup (497 files, ~1.19 GB) plus the previous `GameboxSyncSetup.exe` is
  at `D:\Jogos\_GAMEBOX_LegacyConfig_Backup_20261220`.
- Shared package `C:\Drive\Partilhas\Shared\Jogos\_GAMEBOX\GameboxFiles` is still
  the 2026-11-06 build and retains `_Config`/`ConfigEmuladores.bat`; it was not
  republished (`publicar-pacote.ps1` default paths are stale).
- No real emulator config was modified by this plugin: only dry runs and
  temp-root smoke tests were performed. Real LaunchBox configs still contain
  stale paths; the first live **Run setup** is intentionally left to the user.
- Pre-existing `.bak` files under the real root are unrelated to this plugin.

## Git

- Remote: `https://github.com/phscezario/launchbox-emulator-setup-plugin`
- `.opencode/` is ignored (session data must never be committed).
- `build/`, `obj/`, logs, `.bak` files and test results are ignored.
