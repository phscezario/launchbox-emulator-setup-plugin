<#
.SYNOPSIS
    Copies a Release build of the Gamebox Emulator Setup plugin into the
    LaunchBox Plugins folder, backing up the previous binaries and templates
    first.

.DESCRIPTION
    The plugin ships binaries (DLLs/EXE) plus content folders (Locales,
    Templates, Images, Modes) that must be deployed together. Deploying only
    the DLLs leaves stale locales or templates behind.

    It never overwrites user data inside the plugin folder: settings.json,
    Logs, Backups and the rest of Vendor are left untouched. A default
    settings.json is seeded only when the plugin folder does not have one yet,
    and Vendor\README.md is refreshed without deleting or replacing any
    installers the user dropped into Vendor.

    Note: LaunchBox itself keeps the templates under
    "<PluginDir>\Templates". Editing a template there affects only future
    repairs or "Restore template" actions, never existing config files until
    you apply them.

.PARAMETER PluginDir
    Target plugin folder. Defaults to the known LaunchBox install.

.PARAMETER BuildDir
    Source build output. Defaults to <repo>\build\Release.

.PARAMETER SkipBackup
    Skip creating the timestamped _backup_ folder.

.PARAMETER MigrateLegacyConfig
    Copy the support installers/presets from the legacy _Config folder into
    Vendor\Dependencies, Vendor\Portals and Vendor\Controllers. Existing files
    in Vendor are never overwritten or deleted.

.PARAMETER LegacyConfigDir
    Legacy _Config folder used with -MigrateLegacyConfig. Defaults to
    <LaunchBoxInstallRoot>\_Config derived from -PluginDir.

.EXAMPLE
    .\scripts\Deploy-Plugin.ps1

.EXAMPLE
    .\scripts\Deploy-Plugin.ps1 -PluginDir 'C:\LaunchBox\Plugins\Gamebox Emulator Setup'
#>
Param(
    [string]$PluginDir = 'D:\Jogos\_GAMEBOX\LaunchBox\Plugins\Gamebox Emulator Setup',
    [string]$BuildDir = (Join-Path $PSScriptRoot '..\build\Release'),
    [switch]$SkipBackup,
    [switch]$MigrateLegacyConfig,
    [string]$LegacyConfigDir = ''
)

$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$BuildDir = (Resolve-Path $BuildDir).Path

if (Get-Process LaunchBox -ErrorAction SilentlyContinue) {
    throw 'LaunchBox is running. Close it before deploying.'
}

# Binaries and per-assembly configs that make up the plugin.
$files = @(
    'EmulatorSetup.Plugin.dll',
    'EmulatorSetup.Plugin.dll.config',
    'EmulatorSetup.Core.dll',
    'EmulatorSetup.UI.dll',
    'EmulatorSetup.CLI.exe',
    'EmulatorSetup.CLI.exe.config',
    'Newtonsoft.Json.dll'
)

foreach ($f in $files) {
    if (-not (Test-Path (Join-Path $BuildDir $f))) {
        throw "Build output is missing '$f' in $BuildDir. Run a Release build first."
    }
}

foreach ($dir in @('Locales', 'Templates', 'Modes')) {
    if (-not (Test-Path (Join-Path $BuildDir $dir))) {
        throw "Build output is missing the '$dir' folder in $BuildDir. Run a Release build first."
    }
}

$vendorReadmeSource = Join-Path $repoRoot 'Vendor\README.md'
if (-not (Test-Path $vendorReadmeSource)) {
    $vendorReadmeSource = Join-Path $BuildDir 'Vendor\README.md'
}
if (-not (Test-Path $vendorReadmeSource)) {
    throw "Vendor\README.md not found (looked in '$repoRoot\Vendor' and '$BuildDir\Vendor')."
}

$imagesSource = Join-Path $repoRoot 'Images'
if (-not (Test-Path $imagesSource)) {
    $imagesSource = Join-Path $BuildDir 'Images'
}
if (-not (Test-Path $imagesSource)) {
    throw "Images folder not found (looked in '$repoRoot\Images' and '$BuildDir\Images')."
}

New-Item -ItemType Directory -Path $PluginDir -Force | Out-Null

if (-not $SkipBackup) {
    $backup = Join-Path $PluginDir ('_backup_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
    $anythingToBackup = $false
    foreach ($f in $files) {
        if (Test-Path (Join-Path $PluginDir $f)) { $anythingToBackup = $true; break }
    }
    if (-not $anythingToBackup) {
        foreach ($dir in @('Locales', 'Templates', 'Images', 'Modes')) {
            if (Test-Path (Join-Path $PluginDir $dir)) { $anythingToBackup = $true; break }
        }
    }

    if ($anythingToBackup) {
        New-Item -ItemType Directory -Path $backup | Out-Null
        foreach ($f in $files) {
            $existing = Join-Path $PluginDir $f
            if (Test-Path $existing) { Copy-Item $existing $backup -Force }
        }
        foreach ($dir in @('Locales', 'Templates', 'Images', 'Modes')) {
            $existing = Join-Path $PluginDir $dir
            if (Test-Path $existing) { Copy-Item $existing $backup -Recurse -Force }
        }
        Write-Host "Backup: $backup"
    }
}

# Binaries.
foreach ($f in $files) {
    Copy-Item (Join-Path $BuildDir $f) $PluginDir -Force
}

# Content folders must be deployed with the binaries.
$contentSources = @{
    'Locales'   = Join-Path $BuildDir 'Locales'
    'Templates' = Join-Path $BuildDir 'Templates'
    'Images'    = $imagesSource
    'Modes'     = (Join-Path $BuildDir 'Modes')
}
foreach ($dir in $contentSources.Keys) {
    $src = $contentSources[$dir]
    $dest = Join-Path $PluginDir $dir
    New-Item -ItemType Directory -Path $dest -Force | Out-Null
    Copy-Item (Join-Path $src '*') $dest -Recurse -Force
}

# Vendor is a user-managed folder: refresh only its tracked README, never
# delete or overwrite the installers/presets the user placed there.
$vendorDest = Join-Path $PluginDir 'Vendor'
New-Item -ItemType Directory -Path $vendorDest -Force | Out-Null
Copy-Item $vendorReadmeSource (Join-Path $vendorDest 'README.md') -Force
Write-Host "Preserved Vendor contents and refreshed Vendor\README.md"

if ($MigrateLegacyConfig) {
    if ([string]::IsNullOrWhiteSpace($LegacyConfigDir)) {
        $installRoot = Split-Path (Split-Path (Split-Path $PluginDir -Parent) -Parent) -Parent
        $LegacyConfigDir = Join-Path $installRoot '_Config'
    }

    if (-not (Test-Path -LiteralPath $LegacyConfigDir)) {
        Write-Warning "Legacy _Config folder not found: $LegacyConfigDir (nothing migrated)."
    } else {
        $migrations = @(
            @{ Source = (Join-Path $LegacyConfigDir '_dependencias'); Destination = (Join-Path $vendorDest 'Dependencies') },
            @{ Source = (Join-Path $LegacyConfigDir '_portais'); Destination = (Join-Path $vendorDest 'Portals') },
            @{ Source = (Join-Path $LegacyConfigDir '_joystick'); Destination = (Join-Path $vendorDest 'Controllers') }
        )

        $migrated = 0
        $skipped = 0
        foreach ($mapping in $migrations) {
            if (-not (Test-Path -LiteralPath $mapping.Source)) {
                Write-Warning "Legacy folder not found: $($mapping.Source)"
                continue
            }

            $sourceRoot = (Resolve-Path -LiteralPath $mapping.Source).Path
            New-Item -ItemType Directory -Path $mapping.Destination -Force | Out-Null
            Get-ChildItem -LiteralPath $sourceRoot -Recurse -File -Force | ForEach-Object {
                $relative = $_.FullName.Substring($sourceRoot.Length).TrimStart('\')
                $target = Join-Path $mapping.Destination $relative
                if (Test-Path -LiteralPath $target) {
                    $skipped++
                } else {
                    New-Item -ItemType Directory -Path (Split-Path $target -Parent) -Force | Out-Null
                    Copy-Item -LiteralPath $_.FullName -Destination $target
                    $migrated++
                }
            }
        }

        Write-Host "Migrated $migrated legacy support file(s) into Vendor; $skipped existing file(s) kept untouched."
    }
}

# Seed the default settings only on first deploy. Never overwrite the user's
# settings.json (it holds ROM path overrides, language and input preferences).
$settingsPath = Join-Path $PluginDir 'settings.json'
if (-not (Test-Path $settingsPath)) {
    Copy-Item (Join-Path $repoRoot 'settings.json') $settingsPath -Force
    Write-Host "Seeded default settings: $settingsPath"
}

# Validate the deployed locales are present and parse as JSON.
foreach ($locale in @('en.json', 'pt-BR.json')) {
    $path = Join-Path $PluginDir "Locales\$locale"
    if (-not (Test-Path $path)) {
        throw "Deployed locale is missing: $path"
    }
    $null = Get-Content $path -Raw -Encoding UTF8 | ConvertFrom-Json
}

Write-Host "Deployed to: $PluginDir"
Get-ChildItem $PluginDir -File |
    Where-Object { $_.Extension -in '.dll', '.exe', '.json', '.config' } |
    Select-Object Name, LastWriteTime, Length |
    Sort-Object Name |
    Format-Table -AutoSize
