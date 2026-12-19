<#
.SYNOPSIS
    Copies a Release build of the Gamebox Emulator Setup plugin into the
    LaunchBox Plugins folder, backing up the previous binaries and templates
    first.

.DESCRIPTION
    The plugin ships binaries (DLLs/EXE) plus content folders (Locales,
    Templates, Images) that must be deployed together. Deploying only the DLLs
    leaves stale locales or templates behind.

    It never overwrites user data inside the plugin folder: settings.json,
    Logs and Backups are left untouched. A default settings.json is seeded
    only when the plugin folder does not have one yet.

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

.EXAMPLE
    .\scripts\Deploy-Plugin.ps1

.EXAMPLE
    .\scripts\Deploy-Plugin.ps1 -PluginDir 'C:\LaunchBox\Plugins\Gamebox Emulator Setup'
#>
Param(
    [string]$PluginDir = 'D:\Jogos\_GAMEBOX\LaunchBox\Plugins\Gamebox Emulator Setup',
    [string]$BuildDir = (Join-Path $PSScriptRoot '..\build\Release'),
    [switch]$SkipBackup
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

foreach ($dir in @('Locales', 'Templates')) {
    if (-not (Test-Path (Join-Path $BuildDir $dir))) {
        throw "Build output is missing the '$dir' folder in $BuildDir. Run a Release build first."
    }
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
        foreach ($dir in @('Locales', 'Templates', 'Images')) {
            if (Test-Path (Join-Path $PluginDir $dir)) { $anythingToBackup = $true; break }
        }
    }

    if ($anythingToBackup) {
        New-Item -ItemType Directory -Path $backup | Out-Null
        foreach ($f in $files) {
            $existing = Join-Path $PluginDir $f
            if (Test-Path $existing) { Copy-Item $existing $backup -Force }
        }
        foreach ($dir in @('Locales', 'Templates', 'Images')) {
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
}
foreach ($dir in $contentSources.Keys) {
    $src = $contentSources[$dir]
    $dest = Join-Path $PluginDir $dir
    New-Item -ItemType Directory -Path $dest -Force | Out-Null
    Copy-Item (Join-Path $src '*') $dest -Recurse -Force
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
