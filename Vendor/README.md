# Vendor

This folder is intentionally **not tracked in Git** and is **not shipped in the
release ZIP**. Put the third-party installers and presets you want the plugin's
**Gamebox: Tools** window to use here. The plugin never deletes or overwrites
files in `Vendor`.

Expected layout:

```text
Vendor\
  Dependencies\        <- emulator runtime prerequisites
    vcredist2005_x86.exe
    vcredist2005_x64.exe
    vcredist2008_x86.exe
    vcredist2008_x64.exe
    vcredist2010_x86.exe
    vcredist2010_x64.exe
    vcredist2012_x86.exe
    vcredist2012_x64.exe
    vcredist2013_x86.exe
    vcredist2013_x64.exe
    vcredist2015_2017_2019_2022_x86.exe
    vcredist2015_2017_2019_2022_x64.exe
    directx_Jun2010_redist.exe
    dotnet-sdk-3.1.426-win-x64.exe
    dotnet-sdk-6.0.413-win-x64.exe
  Portals\             <- game store installers
    SteamSetup.exe
    EpicInstaller.msi
    Battle.net-Setup.exe
    AmazonGamesSetup.exe
    UbisoftConnectInstaller.exe
    GOG_Galaxy_2.0.exe
    EAappInstaller.exe
    legacy-games-launcher.exe
    Rockstar-Games-Launcher.exe
  Controllers\         <- controller drivers and X360CE presets
    HidHide_1.2.128_x64.exe
    ViGEmBus_1.21.442_x64_x86_arm64.exe
    X360CE\
      Settings\
        x360ce.Options.xml
        x360ce.PadSettings.xml
        x360ce.UserDevices.xml
        x360ce.UserSettings.xml
```

Items not listed above are ignored. Missing files are shown as unavailable in
the window and are never downloaded automatically.

The old `_Config\_dependencias`, `_Config\_portais` and `_Config\_joystick`
folders can be migrated into this layout with:

```powershell
.\scripts\Deploy-Plugin.ps1 -MigrateLegacyConfig
```

The PPJoy installer still lives with the applications it belongs to:
`Apps\PPJoy\PPJoySetup-0.8.4.6.exe`.
