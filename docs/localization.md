# Localization

The plugin supports multiple languages through a JSON-based localization system,
mirroring the RomM LaunchBox plugin's `LocaleManager`.

## Supported Languages

| Language | Code | File | Status |
|----------|------|------|--------|
| English | `en` | `EmulatorSetup.Core/Locales/en.json` | Default |
| Portuguese (Brazil) | `pt-BR` | `EmulatorSetup.Core/Locales/pt-BR.json` | Complete |

## How It Works

### Locale Manager

`LocaleManager` (`EmulatorSetup.Core/Locale/LocaleManager.cs`) handles:

1. Loading JSON locale files from the `Locales/` folder
2. Resolving `Language: "auto"` from the Windows UI culture (`pt*` -> `pt-BR`, otherwise `en`)
3. Providing string lookup by key, with `{0}` format arguments
4. Falling back to English if a key is missing in the selected language
5. Listing the shipped languages for the Settings dropdown (`GetAvailableLanguages`)

### Usage in Code

```csharp
// Get a translated string
string title = LocaleManager.Get("form.configure.title");

// With formatting
string saved = LocaleManager.Get("configure.saved");
string report = LocaleManager.Get("report.header", timestamp, mode);
```

All UI forms, menu items, reports, tool results and self-update prompts use
`LocaleManager.Get` / `GetOrDefault`. Internal log lines and the updater's
hidden console output stay in English.

### Language Selection

Users change the language in **Gamebox: Settings** (combo box with `auto`, plus
every JSON file found in `Locales/`). The selection is stored in `settings.json`:

```json
{
  "Language": "pt-BR"
}
```

Saving settings re-initializes `LocaleManager` and refreshes the open Settings
form immediately (no LaunchBox restart needed). Forms and dialogs opened later
use the new language; LaunchBox menu captions are resolved when LaunchBox asks
for them.

### Locale File Structure

Each locale file has a display name and a flat `Strings` dictionary:

```json
{
  "Language": "English",
  "Strings": {
    "menu.configure": "Gamebox: Settings",
    "configure.saved": "Settings saved.",
    "update.available": "A new version of the plugin is available: {0} (installed: {1})."
  }
}
```

### Key Naming Convention

Keys use dotted camelCase and are grouped by feature:

| Prefix | Feature | Example |
|--------|---------|---------|
| `menu.` | Tools menu entries | `menu.configure`, `menu.emulators`, `menu.tools` |
| `form.` | Form titles | `form.configure.title`, `form.tools.title` |
| `settings.` | Settings form | `settings.language`, `settings.auto_update` |
| `configure.` | Settings actions / environment | `configure.save_settings`, `configure.saved` |
| `report.` | Setup reports | `report.header`, `report.summary` |
| `action.` / `status.` / `detail.` / `skip.` | Report details | `detail.updatedFields`, `skip.notRegistered` |
| `emulator.` | Emulator display names | `emulator.yuzu.name` |
| `tools.` | Gamebox: Tools form and outcomes | `tools.tab.dependencies`, `tools.message.created` |
| `update.` | Self-update flow | `update.available`, `update.status.copying` |
| `cli.` | CLI help / list headers | `cli.usage`, `cli.list.header` |

Some keys are composed at runtime, for example
`LocaleManager.Get("tools.message." + key)`, `emulator.<key>.name`, and the
`tools.pinball.*` status formats.

## Adding a New Language

### 1. Create the Locale File

Create a new JSON file in `EmulatorSetup.Core/Locales/`:

```
EmulatorSetup.Core/Locales/
├── en.json
├── pt-BR.json
└── {language-code}.json
```

### 2. Copy English Strings

Copy `en.json` as a starting point:

```powershell
Copy-Item EmulatorSetup.Core\Locales\en.json EmulatorSetup.Core\Locales\{language-code}.json
```

### 3. Translate the Strings

Translate `Language` and every value while keeping the keys identical:

```json
{
  "Language": "Español",
  "Strings": {
    "menu.configure": "Gamebox: Configuración"
  }
}
```

### 4. Build and Deploy

The locale file is included automatically by the `.csproj` glob:

```xml
<Content Include="Locales\**\*.json">
  <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
</Content>
```

`scripts\Deploy-Plugin.ps1` also copies the whole `Locales` folder.

### 5. Test

1. Build the solution and run `dotnet test EmulatorSetup.Tests\EmulatorSetup.Tests.csproj -c Release`
2. Set `"Language": "{language-code}"` in `settings.json` (or pick it in Settings)
3. Verify all strings display correctly

## Fallback Behavior

If a key is missing in the current language:

1. `LocaleManager` falls back to the English (`en`) locale
2. If the key is missing in English too, `"[key]"` is returned
3. If a selected language file is absent or unreadable, the plugin falls back to English

This prevents crashes from missing translations.

## Adding New Strings

When adding new UI strings:

1. Add the key to `en.json` with the English text
2. Add the key to `pt-BR.json` with the Portuguese translation
3. Use `LocaleManager.Get("key")` in code

Keep both files in parity: `LocaleTests.English_and_portuguese_files_have_the_same_keys`
fails if a key exists in only one of them.
