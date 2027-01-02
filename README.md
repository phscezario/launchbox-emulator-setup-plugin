# LaunchBox Gamebox Emulator Setup Plugin

![CI](https://github.com/phscezario/launchbox-emulator-setup-plugin/actions/workflows/ci.yml/badge.svg)
![License](https://img.shields.io/badge/license-GPL--3.0-blue)
![Platform](https://img.shields.io/badge/platform-LaunchBox-orange)
![Integration](https://img.shields.io/badge/integration-RomM-green)
![Version](https://img.shields.io/badge/version-0.0.1-green)

> One owner for emulator configuration in LaunchBox: seed missing configs, repair stale ROM/install paths, keep every user setting and never delete anything.

> Um único responsável pela configuração dos emuladores no LaunchBox: cria configs ausentes, corrige caminhos antigos de ROM/instalação, preserva todas as configurações do usuário e nunca apaga nada.

The plugin replaces the old `_Config\*.bat` / `ConfigEmuladores.bat` scripts. Emulator templates live in the plugin (`Templates\`), not in `_Config`, and are shipped as editable files. The remaining support utilities (installer list, store portals, controller helpers and GAMEBOX/ARCADE/LPT machine modes) are rebuilt as the **Gamebox: Tools** window; third-party installers are user-supplied files dropped into `Vendor\` (never shipped in Git or releases). When the LaunchBox/ROM folder moves, the next setup run rebases the managed paths in place.

O plugin substitui os antigos `_Config\*.bat` / `ConfigEmuladores.bat`. Os templates dos emuladores ficam no plugin (`Templates\`), não mais no `_Config`, e são arquivos editáveis. Os utilitários de apoio restantes (lista de instaladores, portais de lojas, auxiliares de controle e modos de máquina GAMEBOX/ARCADE/LPT) foram refeitos na janela **Gamebox: Ferramentas**; os instaladores de terceiros são arquivos fornecidos pelo usuário em `Vendor\` (nunca vão para o Git nem para as releases). Quando a pasta do LaunchBox ou das ROMs muda de lugar, a próxima execução do setup reposiciona os caminhos gerenciados sem refazer os arquivos.

---

## English

### Features

- **Three Tools menu entries** inside LaunchBox and Big Box:
  - **Gamebox: Settings** — general settings, environment summary, "Dry run" preview, "Run setup" for all active emulators, and "View log".
  - **Gamebox: Emulators** — lists every known emulator with status, effective ROM root, source and input profile. Clicking an emulator opens its detail window with the resolved paths, per-emulator override, a live preview, **Apply this one**, **Restore template** and **View log**.
  - **Gamebox: Tools** — tabbed WinForms replacement for the old `_Config` helper scripts: **Dependencies** (15 installers in legacy order), **Store portals** (9 installers; `.msi` runs via `msiexec /i`), **Controllers** (XPadder `WIN7RTM` compatibility/launch/startup shortcut, X360CE presets to `%PROGRAMDATA%\X360CE`/launch/startup shortcut, ViGEmBus + HidHide drivers, PPJoy), **Pinball** (VPX/VPinMAME status and elevated `regsvr32` COM repair using the existing DLLs) and **Machine modes** (reset emulators, GAMEBOX, ARCADE, LPT Switch, legacy Windows platform XML copy). Dry run previews every action without touching files, registry or shortcuts.
- **Detects what is actually installed**: an emulator is *Active* only when it is registered in LaunchBox (`LaunchBox\Data\Emulators.xml`) **and** its executable exists on disk under `Emuladores\...` (or `Apps\...`). Present-but-unregistered emulators are reported as *Present, not registered* and skipped by default; only an explicit "Apply this one" can configure them.
- **Automatic rerun on startup**: when `RunOnStartup` is enabled, the full setup runs in the background once LaunchBox finishes starting. Recovery instances (`-recovery`) never run it.
- **Stale path repair**: existing config files and HKCU registry values are read, and only the managed fields that point at an old location (including legacy `S:\Jogos\ROMS\...` paths) are rebased onto the current roots. Comments, formatting, encoding, BOM, user settings, controls, hotkeys, controller profiles and unrelated keys are left untouched.
- **Never purges or deletes**: config files that already exist are patched field by field or restored on demand; nothing is removed from disk. Backups of the first change are kept as `<file>.bak` (or `Backups\<emulator>\<file>.bak` for registry files).
- **Safe writes**: every file is written to a temporary file in the same folder, then moved into place. Existing encodings (UTF-8 with/without BOM, UTF-16, ANSI) are preserved.
- **Templates are editable**: see `Templates\<emulator>\` in the plugin folder. "Restore template" re-renders a template over a config file (preserving the original as `.bak`).
- **Bilingual UI**: English and Português (Brasil). `Language: "auto"` follows the system UI culture (`pt*` → `pt-BR`, otherwise `en`); `"en"` and `"pt-BR"` can also be selected in the settings, and saving the settings applies the new language immediately (no restart).
- **Read-only RomM integration**: the plugin reads `RomsPath` from the RomM LaunchBox Integration plugin's `settings.json` and never writes to it.
- **Self-contained support tools**: `Modes\` ships the mode XML/boot-script inputs (generated scripts go to `Modes\Generated\`, ignored) and `Vendor\README.md` lists the installers/presets expected under `Vendor\Dependencies`, `Vendor\Portals`, `Vendor\Controllers` and `Vendor\Controllers\X360CE`. Binaries in `Vendor\` are never committed and never packaged in releases.

### ROM root resolution

For each emulator the base ROM root is resolved in this order and then the emulator's system subfolder below `romm\roms` is appended (for example `GBA`, `PS3`, `Switch`, `WiiU`; these folders mirror `\\Server-ByakkoKa\roms` and `Roms\romm\roms`):

1. Per-emulator override `Emulators.<key>.RomsPath`.
2. Global plugin override `RomsPath`.
3. RomM plugin `settings.json` → `RomsPath` + `\romm\roms` (when `AdoptRommRomsPath` is `true`, the default).
4. Inferred from `LaunchBox\Data\Games.xml` `ApplicationPath` values containing `\Roms\romm\roms\`.
5. Default layout `<LaunchBoxInstallRoot>\Roms\romm\roms`.

The system subfolder is appended to every source and is never duplicated when an override already includes it. Multi-system emulators use every folder listed below (Dolphin writes `Gamecube` and `Wii`; Flycast writes `Dreamcast`, `Naomi` and `Atomiswave`; MAME searches all arcade folders; VisualBoyAdvance-M writes `GBA`, `GB` and `GBC`; Kega Fusion maps `MegaDrive`, `MasterSystem`, `GameGear` and `Sega32X`). The primary folder is shown as the emulator's ROM root in the UI and reports.

| Key | System folder(s) below `romm\roms` |
|-----|------------------------------------|
| `visualpinball` | `Pinball` |
| `rpcs3` | `PS3` |
| `psvita` | `PSVita` |
| `retroarch` | none (shared base root only) |
| `yuzu` | `Switch` |
| `teknoparrot` | `TaitoX` |
| `cemu` | `WiiU` |
| `xemu` | `Xbox` |
| `xenia` | `Xbox360` |
| `citra` | `3DS` |
| `dolphin` | `Gamecube`, `Wii` |
| `epsxe` | `PS1` |
| `flycast` | `Dreamcast`, `Naomi`, `Atomiswave` |
| `fusion` | `MegaDrive`, `MasterSystem`, `GameGear`, `Sega32X` |
| `mame` | `ArcadeClassics`, `ArcadeHacks`, `ArcadeMisc`, `Cave`, `CPS`, `NeoGeo`, `Naomi`, `Atomiswave`, `Model2`, `STV`, `System22` |
| `melonds` | `NDS` |
| `oswan` | `WonderSwan` |
| `pcsx2` | `PS2` |
| `ppsspp` | `PSP` |
| `project64` | `N64` |
| `ssf` | `Saturn` |
| `virtualnes` | `NES` |
| `visualboy` | `GBA`, `GB`, `GBC` |
| `yabause` | `Saturn` |

The source used (`per-emulator override`, `global setting`, `RomM plugin settings`, `detected` or `default`) is shown in the UI and in reports. Templates receive the shared base root through `{{RomRoot}}` and append their own system folder (e.g. `{{RomRoot}}\WiiU`), keeping existing templates and external template consumers compatible.

### Input profiles and Visual Pinball

- `InputType` is `gamepad` (default) or `arcade`; a per-emulator `Emulators.<key>.InputType` overrides it when set. Project64 uses it to switch between the N-Rage gamepad plugin and the arcade input plugin.
- Visual Pinball playfield size (`[Player] PlayfieldWidth`/`PlayfieldHeight`) and `[Plugin.PinMAME] PinMAMEPath` come from `PinballWidth`/`PinballHeight`; `0` means "use the primary screen". They are written to the portable `Emuladores\Pinball\VPinballX.ini` when present next to the executable, otherwise to `%APPDATA%\VPinballX\VPinballX.ini`. The legacy `HKCU\SOFTWARE\Visual Pinball\DX9\Player` `Width`/`Height` values are also seeded/updated for older VPX versions.
- VPinMAME's global paths under `HKCU\Software\Freeware\Visual PinMame\globals` (ROMs, samples, cfg, nvram, memcard, inp, hi, sta, artwork, snap, diff, wave, cheat, history, mameinfo) are rebased to `Emuladores\Pinball\VPinMAME`; non-path globals and per-game keys are left untouched. VPinMAME/VPX plugin DLLs are never copied or downloaded. If VPX reports that `Controller` is missing, use **Gamebox: Tools → Pinball** to register the existing 64-bit and 32-bit DLLs with elevated `regsvr32`.

### Supported emulators

| Key | Emulator | Config targets |
|-----|----------|----------------|
| `visualpinball` | Visual Pinball | Portable `Emuladores\Pinball\VPinballX.ini` when present, else `%APPDATA%\VPinballX\VPinballX.ini` (playfield size + `PinMAMEPath`); HKCU `Software\Freeware\Visual PinMame\globals` paths; legacy HKCU `SOFTWARE\Visual Pinball\DX9\Player` (Width, Height) |
| `rpcs3` | RPCS3 (PS3) | `Emuladores\PS3\config\vfs.yml` |
| `psvita` | Vita3K (PSVita) | `Emuladores\PSVita\portable\config.yml`; seed-only `Apps\EmulatorExtensions\psvita\wrapper.json` |
| `retroarch` | RetroArch | none (skipped: no managed configuration) |
| `yuzu` | yuzu (Switch) | `%APPDATA%\yuzu\config\qt-config.ini` and `custom`/`input` files |
| `teknoparrot` | TeknoParrot (Taito X) | `Emuladores\TaitoX\UserProfiles\*.xml` and related files |
| `cemu` | Cemu (Wii U) | `Emuladores\WiiU\settings.xml` |
| `xemu` | xemu (Xbox) | portable `Emuladores\Xbox\xemu.toml` when present, else `%APPDATA%\xemu\xemu\xemu.toml` |
| `xenia` | Xenia (Xbox 360) | portable `Emuladores\Xbox360\xenia-canary.config.toml` (or with `portable.txt`), else `Documents\Xenia\xenia.config.toml` |
| `citra` | Citra (3DS) | `%APPDATA%\Citra\config\qt-config.ini` |
| `dolphin` | Dolphin (GameCube/Wii) | `Documents\Dolphin Emulator\Config\...` |
| `epsxe` | ePSXe (PS1) | HKCU `Software\epsxe` |
| `flycast` | Flycast (Dreamcast) | `Emuladores\Dreamcast\emu.cfg` and `Emuladores\Dreamcast\mappings\...` |
| `fusion` | Kega Fusion (SEGA) | `Emuladores\SEGA\Fusion.ini` + AppCompat layer |
| `mame` | MAME (Arcade) | `Emuladores\Arcade\mame.ini` and `Emuladores\Arcade\cfg\...` |
| `melonds` | melonDS (NDS) | `Emuladores\NDS\melonDS.ini` and `_Player2\melonDS.ini` |
| `oswan` | Oswan (WonderSwan) | `Emuladores\WonderSwan\Oswan.ini` |
| `pcsx2` | PCSX2 (PS2) | `Emuladores\PS2\inis\PCSX2.ini` |
| `ppsspp` | PPSSPP (PSP) | `Emuladores\PSP\memstick\PSP\SYSTEM\ppsspp.ini` and `controls.ini` |
| `project64` | Project64 (N64) | `Emuladores\N64\Config\Project64.cfg`, `NRage.ini`, `Plugin\GFX\GLideN64\GLideN64.ini` |
| `ssf` | SSF (Sega Saturn) | `Emuladores\SegaSaturn\SSF.ini` |
| `virtualnes` | VirtuaNES (NES) | `Emuladores\NES\VirtuaNES.ini` |
| `visualboy` | VisualBoyAdvance-M (GBA) | `%LOCALAPPDATA%\visualboyadvance-m\vbam.ini`, `Emuladores\GBA\vba1.ini`/`vba2.ini` + AppCompat layer |
| `yabause` | Yabause (Sega Saturn) | `%LOCALAPPDATA%\yabause\yabause.ini` |

Only emulators that are Active by default are touched. The remaining entries activate automatically once LaunchBox registers them and their executable appears.

### What gets patched

| File type | Rule |
|-----------|------|
| INI / Qt INI | `key=value` qualified by `[section]`; `\`-delimited path keys are matched by their last component. Missing managed keys are inserted into an existing section. |
| XML (Cemu, TeknoParrot) | Paired tags qualified by their full element path; only text of matched elements changes. |
| YAML (Vita3K, RPCS3) | `key: value`; existing values are patched in place. |
| TOML (xemu, Xenia) | `key = value`, keeping quotes and trailing comments. |
| `.reg` templates | Values whose data contains a token are patched; root missing → whole template seeded; root exists → only managed token-bearing values patched and AppCompat layers merged. |
| Project64 | `Controller Dll` / `Controller Dll Ver` lines are managed; switching to arcade removes a stale gamepad `Controller Dll` line. |

Seed-only files (like Vita3K's `wrapper.json`) are created only when absent and never modified afterwards. Existing non-managed lines and values are never rewritten.

### Installation

1. Close LaunchBox.
2. Deploy the Release build into `LaunchBox\Plugins\Gamebox Emulator Setup`:

   ```powershell
   .\scripts\Deploy-Plugin.ps1
   ```

   Or pass a custom folder: `.\scripts\Deploy-Plugin.ps1 -PluginDir 'C:\LaunchBox\Plugins\Gamebox Emulator Setup'`.

   The script copies the plugin binaries, `EmulatorSetup.CLI.exe`, `Locales`, `Templates`, `Images`, `Modes` and `Vendor\README.md`, backs up the previous binaries/templates/modes in the plugin folder, and seeds a default `settings.json` only when none exists. It never overwrites `settings.json`, `Logs`, `Backups` or the contents of `Vendor`. Pass `-MigrateLegacyConfig` to copy the old `_Config\_dependencias`, `_portais` and `_joystick` files into `Vendor\` without overwriting existing files.

3. Start LaunchBox. The Tools menu now contains **Gamebox: Settings**, **Gamebox: Emulators** and **Gamebox: Tools**.
4. Open **Gamebox: Settings**, review the environment summary and run **Dry run** first, then **Run setup**.

Manual install from a release ZIP is the same: extract the `Gamebox Emulator Setup` folder into `LaunchBox\Plugins\`.

### Support tools (`Gamebox: Tools`)

The old `_Config` helper scripts are rebuilt inside the plugin. Nothing is downloaded: the expected installers/presets are listed in `Vendor\README.md` and dropped by the user into the plugin folder.

| Tab | What it does |
|-----|--------------|
| **Dependencies** | Lists the 15 runtime/redistributable installers from `Vendor\Dependencies` in legacy order; runs checked items (missing files are reported, never downloaded). |
| **Store portals** | Lists the 9 store installers from `Vendor\Portals`; `.msi` packages run via `msiexec.exe /i "<file>"`. |
| **Controllers** | XPadder: adds `WIN7RTM` to the HKCU AppCompat layer (merged, registry backed up under `Backups\Controllers`), launches XPadder, creates `%APPDATA%\...\Startup\XPADDER.lnk`. X360CE: copies presets from `Vendor\Controllers\X360CE\Settings` to `%PROGRAMDATA%\X360CE\Settings` (backup before replacing), launches X360CE, creates `X360CE.lnk`. Also installs ViGEmBus + HidHide from `Vendor\Controllers` and PPJoy from `Apps\PPJoy\PPJoySetup-0.8.4.6.exe`. |
| **Pinball** | Shows the existing `VPinMAME64.dll` / `VPinMAME.dll`, the `Bass64.dll` / `Bass.dll` dependency, 64/32-bit COM registration state, `plugins` folder, `VPinballX.ini` and `[Plugin.PinMAME] PinMAMEPath`. **Register VPinMAME COM** runs `System32\regsvr32.exe /s` on the 64-bit DLL and `SysWOW64\regsvr32.exe /s` on the 32-bit DLL with UAC elevation (`runas`), using `cmd /c "cd /d <VPinMAME> && regsvr32 ..."` so the dependency DLLs resolve, and then re-reads the registry to confirm the CLSID points to the current DLL. Missing DLLs/dependencies are reported, never copied or downloaded; dry run never starts `regsvr32`. |
| **Machine modes** | Copies `Modes\Emulators.xml[.arcade|.lptswitch]` to `LaunchBox\Data\Emulators.xml` (backup under `Backups\Modes`), generates `Modes\Generated\ArcadeBoot.bat` / `LPTSwitchBoot.bat` by replacing `%1` with the install root, creates `BIGBOX.lnk`, `ArcadeBoot.lnk`, `LPTSwitchBoot.lnk` startup shortcuts (standard `.lnk`, legacy extensionless links untouched), and can copy the legacy Windows/Windows MUGEN/Windows Rhythm Games platform XML files to `LaunchBox\Data\Platforms\<name>.xml` with backup. |

Global **Dry run** previews every action without writing files, registry values or shortcuts. Emulators whose executable is missing are reported as *Missing* and skipped.

### Automatic updates

The plugin can update itself from GitHub Releases (`phscezario/launchbox-emulator-setup-plugin`):

- At LaunchBox startup (independent of `RunOnStartup`, never in `-recovery`), with `AutoUpdateEnabled` on, it checks the latest release and asks before downloading. **Gamebox: Settings → Check for updates** runs the same check manually.
- After the download, **Update now** stages `EmulatorSetup.CLI.exe` outside the plugin folder; the CLI closes LaunchBox, replaces the plugin files, reconciles obsolete files, verifies the installed version and restarts LaunchBox. **Later** keeps the download pending and offers it again on the next start.
- Update safety matches `Deploy-Plugin.ps1`: `settings.json` is never overwritten (only seeded when missing), `Logs`, `Backups`, `Vendor` (except `Vendor\README.md`) and `Modes\Generated` are never replaced or deleted, and backup folders (`_backup_*`, `*.bak`) are kept.
- Existing templates in `Templates\` are preserved by default (new templates from the package are added). Mark the option in the update prompt or enable `UpdateTemplates` to overwrite them; the previous files are backed up under `Backups\Update_<timestamp>\Templates`.

### Settings

`settings.json` lives inside `LaunchBox\Plugins\Gamebox Emulator Setup\`.

```json
{
  "InputType": "gamepad",
  "PinballWidth": 0,
  "PinballHeight": 0,
  "RunOnStartup": true,
  "AutoUpdateEnabled": true,
  "UpdateTemplates": false,
  "AdoptRommRomsPath": true,
  "RomsPath": "",
  "Language": "auto",
  "Emulators": {
    "teknoparrot": {
      "RomsPath": "D:\\Roms\\TaitoX",
      "InputType": "arcade"
    }
  }
}
```

| Setting | Default | Meaning |
|---------|---------|---------|
| `InputType` | `gamepad` | `gamepad` or `arcade`; invalid values fall back to `gamepad`. |
| `PinballWidth` / `PinballHeight` | `0` | Visual Pinball resolution; `0` uses the primary screen. |
| `RunOnStartup` | `true` | Run the full setup once after LaunchBox starts. |
| `AutoUpdateEnabled` | `true` | Check GitHub Releases for plugin updates when LaunchBox starts. |
| `UpdateTemplates` | `false` | Default for the update prompt's "also update templates" option; existing templates are preserved unless enabled. |
| `AdoptRommRomsPath` | `true` | Use the RomM plugin `RomsPath` + `\romm\roms\<system>` when no override is set. |
| `RomsPath` | `""` | Global ROM base override (the emulator's system folder is appended). |
| `Language` | `auto` | `auto`, `en` or `pt-BR`. |
| `Emulators` | `{}` | Per-emulator overrides: `RomsPath` (base root or full system path), `InputType`. |

See [`settings.example.json`](settings.example.json).

### Templates and tokens

Templates live in `Templates\<emulator>\...` and mirror the target files' relative locations. They are UTF-8 text files with the following tokens:

| Token | Replaced with |
|-------|---------------|
| `{{InstallRoot}}` | LaunchBox install root (backslashes) |
| `{{InstallRootSlash}}` | Install root with forward slashes |
| `{{InstallRootEscaped}}` | Install root with escaped backslashes (`\\`) |
| `{{RomRoot}}` | Shared base ROM root used by templates (backslashes); templates append their system folder (e.g. `\WiiU`) |
| `{{RomRootSlash}}` | Shared base ROM root with forward slashes |
| `{{RomRootEscaped}}` | Shared base ROM root with escaped backslashes (`\\`) |
| `{{Platform:Name}}` | Folder name for a LaunchBox platform name (e.g. `Wii U` → `WiiU`) |
| `{{PinballWidthHex}}` / `{{PinballHeightHex}}` | Visual Pinball width/height as 8-digit hex |
| `{{PinballWidth}}` / `{{PinballHeight}}` | Visual Pinball width/height in decimal |
| `{{Project64Line1}}` / `{{Project64Line2}}` | Project64 controller lines for the selected input profile |

Caches, NAND dumps, `yuzu\keys`, `psvita\sce_pfs-cache`, `telemetry_id`, `window_state.ini`, `get-config.bat` and `wrapper.json` are intentionally not shipped under `Templates`.

### Command line

`EmulatorSetup.CLI.exe` uses the same engine and is useful for diagnostics and automation:

```text
EmulatorSetup.CLI.exe list   [--root <installRoot>] [--lang <code>]
EmulatorSetup.CLI.exe detect [--root <installRoot>] [--lang <code>]
EmulatorSetup.CLI.exe repair [--root <installRoot>] [--emulator <key>]... [--dry-run] [--restore-template] [--lang <code>]
EmulatorSetup.CLI.exe --apply-update <updateDir> <pluginDir> <launchBoxExe>
EmulatorSetup.CLI.exe --reconcile-dry-run <pluginDir> <packageDir> [update-templates]
```

- `--root` overrides the LaunchBox install root (otherwise discovered from the current directory or executable location).
- `repair --dry-run` is strictly read-only: no files, registry values, backups or logs are written.
- Repeat `--emulator <key>` to apply only those emulators (allowed for present emulators, even if not registered).
- `--apply-update` is the internal updater command used after the download is staged; `--reconcile-dry-run` only prints the copy/removal plan for a package against a plugin folder.

### Repository layout

| Path | Contents |
|------|----------|
| `EmulatorSetup.Core` | Engine, catalog, templates/patching, path resolution, registry, reporting, locales, tools services |
| `EmulatorSetup.UI` | WinForms forms (configure, emulator list, emulator detail, log viewer, tools) |
| `EmulatorSetup.Plugin` | LaunchBox/Big Box plugin entry points, menu items and startup event |
| `EmulatorSetup.CLI` | Command-line front end |
| `EmulatorSetup.Tests` | xUnit test suite (net48) |
| `Templates` | Editable per-emulator templates with tokens |
| `Modes` | GAMEBOX/ARCADE/LPT Switch XML and boot-script inputs (generated scripts go to `Modes\Generated\`) |
| `Vendor` | User-supplied installers/presets (ignored by Git except `Vendor\README.md`) |
| `Images` | `ico.ico` and `ico.png` used by the menu items |
| `scripts` | `Deploy-Plugin.ps1` |
| `lib\LaunchBox` | `Unbroken.LaunchBox.Plugins.dll` reference |

### Build and test

Prerequisites: .NET Framework 4.8 developer pack and the .NET SDK (8.0 or newer).

```powershell
dotnet build LaunchBoxEmulatorSetup.slnx -c Release
dotnet test EmulatorSetup.Tests\EmulatorSetup.Tests.csproj -c Release
```

All projects target `net48`; output goes to `build\<Configuration>\`.

### Safety guarantees

- Never deletes files, keys or folders.
- `--dry-run` / **Dry run** performs no writes at all (including no log directory).
- Existing files are backed up once, with the original content, to `<file>.bak`; registry backups go to `Backups\<emulator>\`.
- Restore template requires explicit confirmation and still backs up the current file first.
- Plugin never writes to the RomM LaunchBox Integration `settings.json`.
- Self-updates never overwrite the plugin's `settings.json`, never delete `Logs`, `Backups`, `Vendor` contents, `Modes\Generated`, `Templates`, `.bak` files or `_backup_*` folders, and ask before restarting LaunchBox.

### License

GPL-3.0. See [`LICENSE`](LICENSE).

---

## Português

### Funcionalidades

- **Três itens no menu Tools** do LaunchBox e do Big Box:
  - **Gamebox: Configurações** — configurações gerais, resumo do ambiente, **Simulação** (dry run) sem gravar nada, **Executar setup** para todos os emuladores ativos e **Ver log**.
  - **Gamebox: Emuladores** — lista todos os emuladores conhecidos com status, raiz de ROM efetiva, origem e perfil de controle. Ao clicar em um emulador abre os detalhes com os caminhos resolvidos, substituição por emulador, pré-visualização ao vivo, **Aplicar somente este**, **Restaurar template** e **Ver log**.
  - **Gamebox: Ferramentas** — substituto em WinForms (em abas) dos scripts auxiliares do antigo `_Config`: **Dependências** (15 instaladores na ordem legada), **Portais de lojas** (9 instaladores; `.msi` roda via `msiexec /i`), **Controles** (XPadder: compatibilidade `WIN7RTM`, iniciar, atalho de inicialização; X360CE: presets para `%PROGRAMDATA%\X360CE`, iniciar, atalho; drivers ViGEmBus + HidHide; PPJoy), **Pinball** (status do VPX/VPinMAME e reparo do COM com `regsvr32` elevado usando as DLLs existentes) e **Modos da máquina** (resetar emuladores, GAMEBOX, ARCADE, LPT Switch e cópia dos XMLs legados de plataformas Windows). A **Simulação** mostra tudo sem tocar em arquivos, registro ou atalhos.
- **Detecta o que está realmente instalado**: um emulador é *Ativo* somente quando está cadastrado no LaunchBox (`LaunchBox\Data\Emulators.xml`) **e** o executável existe em `Emuladores\...` (ou `Apps\...`). Emuladores presentes mas não cadastrados aparecem como *Presente, não cadastrado* e são ignorados por padrão; apenas "Aplicar somente este" permite configurá-los.
- **Execução automática na inicialização**: com `RunOnStartup` ativo, o setup completo roda em segundo plano quando o LaunchBox termina de iniciar. Instâncias de recuperação (`-recovery`) nunca executam.
- **Correção de caminhos antigos**: arquivos de configuração e valores HKCU existentes são lidos, e somente os campos gerenciados que apontam para um local antigo (incluindo caminhos legados `S:\Jogos\ROMS\...`) são reposicionados para as raízes atuais. Comentários, formatação, codificação, BOM, configurações do usuário, controles, atalhos, perfis de controle e chaves não relacionadas permanecem intactos.
- **Nunca apaga nada**: arquivos existentes são corrigidos campo a campo ou restaurados sob demanda; nada é removido do disco. O backup da primeira alteração fica em `<arquivo>.bak` (ou `Backups\<emulador>\<arquivo>.bak` para arquivos de registro).
- **Gravação segura**: cada arquivo é escrito em um temporário na mesma pasta e movido para o destino. A codificação existente (UTF-8 com/sem BOM, UTF-16, ANSI) é preservada.
- **Templates editáveis**: ficam em `Templates\<emulador>\` na pasta do plugin. "Restaurar template" regera o arquivo a partir do template (mantendo o original como `.bak`).
- **Interface bilíngue**: inglês e português do Brasil. `Language: "auto"` segue a cultura da interface do Windows (`pt*` → `pt-BR`, caso contrário `en`); `"en"` e `"pt-BR"` também podem ser escolhidos nas configurações, e salvar as configurações aplica o novo idioma na hora (sem reiniciar).
- **Integração RomM somente leitura**: o plugin lê `RomsPath` do `settings.json` do plugin RomM LaunchBox Integration e nunca grava nesse arquivo.
- **Ferramentas autocontidas**: `Modes\` traz os XMLs e scripts-base dos modos (os scripts gerados ficam em `Modes\Generated\`, ignorado) e `Vendor\README.md` lista os instaladores/presets esperados em `Vendor\Dependencies`, `Vendor\Portals`, `Vendor\Controllers` e `Vendor\Controllers\X360CE`. Binários em `Vendor\` nunca são commitados nem vão para as releases.

### Resolução da raiz de ROM

Para cada emulador, a raiz base de ROM é resolvida nesta ordem e, em seguida, a subpasta de sistema do emulador abaixo de `romm\roms` é acrescentada (por exemplo `GBA`, `PS3`, `Switch`, `WiiU`; essas pastas espelham `\\Server-ByakkoKa\roms` e `Roms\romm\roms`):

1. Substituição por emulador `Emulators.<chave>.RomsPath`.
2. Substituição global do plugin `RomsPath`.
3. `settings.json` do plugin RomM → `RomsPath` + `\romm\roms` (quando `AdoptRommRomsPath` é `true`, o padrão).
4. Inferida de `ApplicationPath` em `LaunchBox\Data\Games.xml` que contenham `\Roms\romm\roms\`.
5. Layout padrão `<RaizDoLaunchBox>\Roms\romm\roms`.

A subpasta do sistema é acrescentada em qualquer origem e nunca é duplicada quando uma substituição já a inclui. Emuladores multi-sistema usam todas as pastas listadas na tabela da seção em inglês (Dolphin grava `Gamecube` e `Wii`; Flycast grava `Dreamcast`, `Naomi` e `Atomiswave`; MAME procura todas as pastas de arcade; VisualBoyAdvance-M grava `GBA`, `GB` e `GBC`; Kega Fusion mapeia `MegaDrive`, `MasterSystem`, `GameGear` e `Sega32X`). A pasta primária é exibida como a raiz de ROM do emulador na interface e nos relatórios.

A origem usada (substituição por emulador, configuração global, configurações do plugin RomM, detectada ou padrão) aparece na interface e nos relatórios. Os templates recebem a raiz base compartilhada em `{{RomRoot}}` e acrescentam sua própria pasta de sistema (ex.: `{{RomRoot}}\WiiU`), preservando a compatibilidade com os templates existentes e com consumidores externos de templates.

### Perfis de entrada e Visual Pinball

- `InputType` é `gamepad` (padrão) ou `arcade`; `Emulators.<chave>.InputType` sobrescreve quando definido. O Project64 usa isso para alternar entre o plugin de controle N-Rage e o plugin de entrada arcade.
- Tamanho da mesa (`[Player] PlayfieldWidth`/`PlayfieldHeight`) e `[Plugin.PinMAME] PinMAMEPath` vêm de `PinballWidth`/`PinballHeight`; `0` significa "usar a tela principal". Eles são gravados no `Emuladores\Pinball\VPinballX.ini` portátil quando existir ao lado do executável; caso contrário, em `%APPDATA%\VPinballX\VPinballX.ini`. Os valores legados `Width`/`Height` em `HKCU\SOFTWARE\Visual Pinball\DX9\Player` também são criados/atualizados para versões antigas do VPX.
- Os caminhos globais do VPinMAME em `HKCU\Software\Freeware\Visual PinMame\globals` (roms, samples, cfg, nvram, memcard, inp, hi, sta, artwork, snap, diff, wave, cheat, history, mameinfo) são reposicionados para `Emuladores\Pinball\VPinMAME`; valores globais que não são caminhos e chaves por jogo não são tocados. DLLs de plugin do VPinMAME/VPX nunca são copiadas ou baixadas. Se o VPX acusar que `Controller` está ausente, use **Gamebox: Ferramentas → Pinball** para registrar as DLLs existentes de 64 e 32 bits com `regsvr32` elevado.

### Emuladores suportados

A mesma tabela da seção em inglês vale para as chaves e destinos: `visualpinball`, `rpcs3`, `psvita`, `retroarch` (sem configuração gerenciada), `yuzu`, `teknoparrot`, `cemu`, `xemu`, `xenia`, `citra`, `dolphin`, `epsxe`, `flycast`, `fusion`, `mame`, `melonds`, `oswan`, `pcsx2`, `ppsspp`, `project64`, `ssf`, `virtualnes`, `visualboy` e `yabause`.

Por padrão somente emuladores Ativos são alterados. Os demais passam a ser configurados automaticamente quando o LaunchBox os cadastrar e o executável existir no disco.

### O que é corrigido

| Tipo de arquivo | Regra |
|-----------------|-------|
| INI / Qt INI | `chave=valor` qualificado por `[seção]`; chaves de caminho com `\` são reconhecidas pelo último componente. Chaves gerenciadas ausentes são inseridas em uma seção existente. |
| XML (Cemu, TeknoParrot) | Tags pareadas qualificadas pelo caminho completo do elemento; só o texto dos elementos correspondentes muda. |
| YAML (Vita3K, RPCS3) | `chave: valor`; valores existentes são corrigidos no lugar. |
| TOML (xemu, Xenia) | `chave = valor`, preservando aspas e comentários à direita. |
| Templates `.reg` | Valores cujo dado contém token são corrigidos; chave raiz ausente → todo o template é criado; chave existente → somente valores gerenciados com token são corrigidos e as camadas AppCompat são mescladas. |
| Project64 | As linhas `Controller Dll` / `Controller Dll Ver` são gerenciadas; ao mudar para arcade, uma linha `Controller Dll` antiga de gamepad é removida. |

Arquivos somente-semeadura (como `wrapper.json` do Vita3K) são criados apenas quando ausentes e nunca modificados depois. Linhas e valores não gerenciados nunca são reescritos.

### Instalação

1. Feche o LaunchBox.
2. Publique a build Release em `LaunchBox\Plugins\Gamebox Emulator Setup`:

   ```powershell
   .\scripts\Deploy-Plugin.ps1
   ```

   Ou informe outra pasta: `.\scripts\Deploy-Plugin.ps1 -PluginDir 'C:\LaunchBox\Plugins\Gamebox Emulator Setup'`.

   O script copia os binários do plugin, `EmulatorSetup.CLI.exe`, `Locales`, `Templates`, `Images`, `Modes` e `Vendor\README.md`, faz backup dos binários/templates/modes anteriores na pasta do plugin e cria um `settings.json` padrão apenas se ainda não existir. Ele nunca sobrescreve `settings.json`, `Logs`, `Backups` nem o conteúdo de `Vendor`. Use `-MigrateLegacyConfig` para copiar os antigos `_Config\_dependencias`, `_portais` e `_joystick` para `Vendor\` sem sobrescrever arquivos existentes.

3. Abra o LaunchBox. O menu Tools passa a ter **Gamebox: Configurações**, **Gamebox: Emulators** (o texto em inglês) / **Gamebox: Emuladores** conforme o idioma e **Gamebox: Ferramentas**.
4. Abra **Gamebox: Configurações**, confira o resumo do ambiente, use primeiro a **Simulação** e depois **Executar setup**.

A instalação manual pelo ZIP de release é a mesma: extraia a pasta `Gamebox Emulator Setup` em `LaunchBox\Plugins\`.

### Ferramentas de apoio (`Gamebox: Ferramentas`)

Os antigos scripts auxiliares de `_Config` foram refeitos dentro do plugin. Nada é baixado: os instaladores/presets esperados estão listados em `Vendor\README.md` e o usuário os coloca na pasta do plugin.

| Aba | O que faz |
|-----|-----------|
| **Dependências** | Lista os 15 instaladores de runtime/redistribuíveis de `Vendor\Dependencies` na ordem legada; executa os marcados (arquivos ausentes são reportados, nunca baixados). |
| **Portais de lojas** | Lista os 9 instaladores de lojas de `Vendor\Portals`; pacotes `.msi` rodam via `msiexec.exe /i "<arquivo>"`. |
| **Controles** | XPadder: adiciona `WIN7RTM` na camada AppCompat HKCU (mesclando, com backup do registro em `Backups\Controllers`), inicia o XPadder e cria `%APPDATA%\...\Startup\XPADDER.lnk`. X360CE: copia os presets de `Vendor\Controllers\X360CE\Settings` para `%PROGRAMDATA%\X360CE\Settings` (com backup antes de substituir), inicia o X360CE e cria `X360CE.lnk`. Instala também ViGEmBus + HidHide de `Vendor\Controllers` e PPJoy de `Apps\PPJoy\PPJoySetup-0.8.4.6.exe`. |
| **Pinball** | Mostra os arquivos existentes `VPinMAME64.dll` / `VPinMAME.dll`, a dependência `Bass64.dll` / `Bass.dll`, o estado do COM de 64/32 bits, a pasta `plugins`, o `VPinballX.ini` e `[Plugin.PinMAME] PinMAMEPath`. **Registrar COM do VPinMAME** executa `System32\regsvr32.exe /s` na DLL de 64 bits e `SysWOW64\regsvr32.exe /s` na DLL de 32 bits com elevação UAC (`runas`), usando `cmd /c "cd /d <VPinMAME> && regsvr32 ..."` para que as DLLs de dependência sejam resolvidas, e relê o registro para confirmar que o CLSID aponta para a DLL atual. DLLs/dependências ausentes são reportadas, nunca copiadas ou baixadas; a simulação nunca inicia o `regsvr32`. |
| **Modos da máquina** | Copia `Modes\Emulators.xml[.arcade|.lptswitch]` para `LaunchBox\Data\Emulators.xml` (backup em `Backups\Modes`), gera `Modes\Generated\ArcadeBoot.bat` / `LPTSwitchBoot.bat` trocando `%1` pela raiz de instalação, cria os atalhos de inicialização `BIGBOX.lnk`, `ArcadeBoot.lnk` e `LPTSwitchBoot.lnk` (`.lnk` padrão; atalhos legados sem extensão não são tocados) e copia os XMLs legados Windows/Windows MUGEN/Windows Rhythm Games para `LaunchBox\Data\Platforms\<nome>.xml` com backup. |

A **Simulação** global mostra todas as ações sem gravar arquivos, registro ou atalhos. Emuladores sem executável são reportados como *Ausente* e ignorados.

### Atualizações automáticas

O plugin pode se atualizar a partir das releases do GitHub (`phscezario/launchbox-emulator-setup-plugin`):

- Ao iniciar o LaunchBox (independente de `RunOnStartup`, nunca em `-recovery`), com `AutoUpdateEnabled` ativo, verifica a release mais recente e pergunta antes de baixar. **Gamebox: Configurações → Verificar atualizações** faz a mesma verificação manualmente.
- Após o download, **Atualizar agora** prepara o `EmulatorSetup.CLI.exe` fora da pasta do plugin; o CLI fecha o LaunchBox, substitui os arquivos, remove obsoletos, verifica a versão instalada e reinicia o LaunchBox. **Depois** mantém o download pendente e pergunta novamente na próxima inicialização.
- As regras de segurança são as mesmas do `Deploy-Plugin.ps1`: `settings.json` nunca é sobrescrito (só é criado se não existir), `Logs`, `Backups`, `Vendor` (exceto `Vendor\README.md`) e `Modes\Generated` nunca são substituídos nem apagados, e pastas de backup (`_backup_*`, `*.bak`) são preservadas.
- Templates existentes em `Templates\` são preservados por padrão (templates novos do pacote são adicionados). Marque a opção no diálogo ou ative `UpdateTemplates` para sobrescrevê-los; os arquivos anteriores são salvos em `Backups\Update_<timestamp>\Templates`.

### Configurações

O `settings.json` fica em `LaunchBox\Plugins\Gamebox Emulator Setup\`.

| Configuração | Padrão | Significado |
|--------------|--------|-------------|
| `InputType` | `gamepad` | `gamepad` ou `arcade`; valores inválidos voltam para `gamepad`. |
| `PinballWidth` / `PinballHeight` | `0` | Resolução do Visual Pinball; `0` usa a tela principal. |
| `RunOnStartup` | `true` | Executa o setup completo uma vez após iniciar o LaunchBox. |
| `AutoUpdateEnabled` | `true` | Verifica atualizações do plugin no GitHub Releases ao iniciar o LaunchBox. |
| `UpdateTemplates` | `false` | Padrão da opção "atualizar também os modelos" no diálogo; modelos existentes são preservados a menos que ativado. |
| `AdoptRommRomsPath` | `true` | Usa `RomsPath` do plugin RomM + `\romm\roms\<sistema>` quando não há substituição. |
| `RomsPath` | `""` | Substituição global da raiz base de ROM (a pasta do sistema do emulador é acrescentada). |
| `Language` | `auto` | `auto`, `en` ou `pt-BR`. |
| `Emulators` | `{}` | Substituições por emulador: `RomsPath` (raiz base ou caminho completo do sistema), `InputType`. |

Veja [`settings.example.json`](settings.example.json).

### Templates e tokens

Os templates ficam em `Templates\<emulador>\...` e espelham o caminho relativo dos arquivos de destino. São arquivos texto UTF-8 com os tokens:

| Token | Substituído por |
|-------|-----------------|
| `{{InstallRoot}}` | Raiz de instalação do LaunchBox (com `\`) |
| `{{InstallRootSlash}}` | Raiz de instalação com barras normais |
| `{{InstallRootEscaped}}` | Raiz de instalação com barras escapadas (`\\`) |
| `{{RomRoot}}` | Raiz base compartilhada de ROM usada pelos templates (com `\`); os templates acrescentam sua pasta de sistema (ex.: `\WiiU`) |
| `{{RomRootSlash}}` | Raiz base compartilhada de ROM com barras normais |
| `{{RomRootEscaped}}` | Raiz base compartilhada de ROM com barras escapadas (`\\`) |
| `{{Platform:Name}}` | Nome de pasta para uma plataforma do LaunchBox (ex.: `Wii U` → `WiiU`) |
| `{{PinballWidthHex}}` / `{{PinballHeightHex}}` | Largura/altura do Visual Pinball em hexadecimal de 8 dígitos |
| `{{PinballWidth}}` / `{{PinballHeight}}` | Largura/altura do Visual Pinball em decimal |
| `{{Project64Line1}}` / `{{Project64Line2}}` | Linhas de controle do Project64 para o perfil de entrada escolhido |

Caches, dumps de NAND, `yuzu\keys`, `psvita\sce_pfs-cache`, `telemetry_id`, `window_state.ini`, `get-config.bat` e `wrapper.json` propositalmente não são distribuídos em `Templates`.

### Linha de comando

O `EmulatorSetup.CLI.exe` usa o mesmo motor e serve para diagnóstico e automação:

```text
EmulatorSetup.CLI.exe list   [--root <raizInstalacao>] [--lang <codigo>]
EmulatorSetup.CLI.exe detect [--root <raizInstalacao>] [--lang <codigo>]
EmulatorSetup.CLI.exe repair [--root <raizInstalacao>] [--emulator <chave>]... [--dry-run] [--restore-template] [--lang <codigo>]
EmulatorSetup.CLI.exe --apply-update <pastaUpdate> <pastaPlugin> <launchBoxExe>
EmulatorSetup.CLI.exe --reconcile-dry-run <pastaPlugin> <pastaPacote> [update-templates]
```

- `--root` informa a raiz do LaunchBox (senão é descoberta pelo diretório atual ou pelo local do executável).
- `repair --dry-run` é estritamente somente leitura: não grava arquivos, registro, backups nem logs.
- Repita `--emulator <chave>` para aplicar somente esses emuladores (permitido para emuladores presentes, mesmo não cadastrados).
- `--apply-update` é o comando interno usado depois que o download é preparado; `--reconcile-dry-run` só imprime o plano de cópia/remoção de um pacote contra uma pasta do plugin.

### Estrutura do repositório

| Caminho | Conteúdo |
|---------|----------|
| `EmulatorSetup.Core` | Motor, catálogo, templates/correção, resolução de caminhos, registro, relatórios, idiomas, serviços das ferramentas |
| `EmulatorSetup.UI` | Formulários WinForms (configuração, lista, detalhe, visualizador de log, ferramentas) |
| `EmulatorSetup.Plugin` | Pontos de entrada do plugin LaunchBox/Big Box, menus e evento de inicialização |
| `EmulatorSetup.CLI` | Interface de linha de comando |
| `EmulatorSetup.Tests` | Testes xUnit (net48) |
| `Templates` | Templates editáveis por emulador com tokens |
| `Modes` | XMLs e scripts-base dos modos GAMEBOX/ARCADE/LPT Switch (scripts gerados em `Modes\Generated\`) |
| `Vendor` | Instaladores/presets do usuário (ignorados pelo Git, exceto `Vendor\README.md`) |
| `Images` | `ico.ico` e `ico.png` usados nos itens de menu |
| `scripts` | `Deploy-Plugin.ps1` |
| `lib\LaunchBox` | Referência `Unbroken.LaunchBox.Plugins.dll` |

### Compilação e testes

Pré-requisitos: .NET Framework 4.8 developer pack e .NET SDK (8.0 ou superior).

```powershell
dotnet build LaunchBoxEmulatorSetup.slnx -c Release
dotnet test EmulatorSetup.Tests\EmulatorSetup.Tests.csproj -c Release
```

Todos os projetos usam `net48`; a saída vai para `build\<Configuração>\`.

### Garantias de segurança

- Nunca apaga arquivos, chaves ou pastas.
- `--dry-run` / **Simulação** não grava nada (inclusive não cria a pasta de logs).
- Arquivos existentes são copiados uma única vez, com o conteúdo original, para `<arquivo>.bak`; backups de registro vão para `Backups\<emulador>\`.
- Restaurar template exige confirmação explícita e ainda faz backup do arquivo atual antes.
- O plugin nunca grava no `settings.json` do RomM LaunchBox Integration.
- Atualizações automáticas nunca sobrescrevem o `settings.json` do plugin, nunca apagam `Logs`, `Backups`, conteúdo de `Vendor`, `Modes\Generated`, `Templates`, arquivos `.bak` nem pastas `_backup_*`, e perguntam antes de reiniciar o LaunchBox.

### Licença

GPL-3.0. Veja [`LICENSE`](LICENSE).
