using System.Collections.Generic;
using System.IO;
using System.Linq;
using EmulatorSetup.Core.Configurators;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Storage;
using Newtonsoft.Json.Linq;
using Xunit;

namespace EmulatorSetup.Tests
{
    public sealed class LocaleTests
    {
        private static string LocaleFolder => Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "Locales");

        [Fact]
        public void English_and_portuguese_files_have_the_same_keys()
        {
            var en = LoadStrings("en.json");
            var pt = LoadStrings("pt-BR.json");

            Assert.NotEmpty(en);
            Assert.Equal(en.Keys.OrderBy(k => k), pt.Keys.OrderBy(k => k));
        }

        [Fact]
        public void Both_locale_files_have_language_name_and_strings_dictionary()
        {
            foreach (var file in new[] { "en.json", "pt-BR.json" })
            {
                var root = JObject.Parse(File.ReadAllText(Path.Combine(LocaleFolder, file)));
                Assert.False(string.IsNullOrWhiteSpace((string)root["Language"]));
                Assert.Equal(JTokenType.Object, root["Strings"].Type);
            }
        }

        [Fact]
        public void Every_catalog_emulator_has_a_localized_name_in_both_languages()
        {
            var en = LoadStrings("en.json");
            var pt = LoadStrings("pt-BR.json");
            foreach (var definition in EmulatorCatalog.All)
            {
                var key = "emulator." + definition.Key + ".name";
                Assert.True(en.ContainsKey(key), "Missing en key " + key);
                Assert.True(pt.ContainsKey(key), "Missing pt key " + key);
            }
        }

        [Fact]
        public void Resolve_language_auto_uses_current_ui_culture()
        {
            var original = System.Globalization.CultureInfo.CurrentUICulture;
            try
            {
                System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("pt-BR");
                Assert.Equal("pt-BR", LocaleManager.ResolveLanguage("auto"));
                Assert.Equal("pt-BR", LocaleManager.ResolveLanguage(""));

                System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo("en-US");
                Assert.Equal("en", LocaleManager.ResolveLanguage("auto"));
                Assert.Equal("pt-BR", LocaleManager.ResolveLanguage("pt-BR"));
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentUICulture = original;
            }
        }

        [Fact]
        public void Initialize_loads_portuguese_and_falls_back_to_english_for_missing_keys()
        {
            try
            {
                LocaleManager.Initialize(LocaleFolder, "pt-BR");
                Assert.Equal("Execução {0} {1}", LocaleManager.Get("report.header"));
                Assert.Equal("Gamebox: Emuladores", LocaleManager.Get("menu.emulators"));
                Assert.Equal("[missing.key]", LocaleManager.Get("missing.key"));

                LocaleManager.Initialize(LocaleFolder, "en");
                Assert.Equal("Run {0} {1}", LocaleManager.Get("report.header"));
            }
            finally
            {
                LocaleManager.Initialize(LocaleFolder, "en");
            }
        }

        [Fact]
        public void Available_languages_lists_both_shipped_locales()
        {
            var languages = LocaleManager.GetAvailableLanguages(LocaleFolder);
            Assert.Contains(languages, l => l.Key == "en" && l.Value == "English");
            Assert.Contains(languages, l => l.Key == "pt-BR" && l.Value == "Português (Brasil)");
        }

        [Fact]
        public void Missing_key_in_selected_language_falls_back_to_english()
        {
            var folder = Path.Combine(Path.GetTempPath(), "emulator-setup-locale-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(
                    Path.Combine(folder, "en.json"),
                    "{\"Language\":\"English\",\"Strings\":{\"only.english\":\"English fallback\"}}");
                File.WriteAllText(
                    Path.Combine(folder, "pt-BR.json"),
                    "{\"Language\":\"Português (Brasil)\",\"Strings\":{\"only.portuguese\":\"Português\"}}");

                LocaleManager.Initialize(folder, "pt-BR");
                Assert.Equal("Português", LocaleManager.Get("only.portuguese"));
                Assert.Equal("English fallback", LocaleManager.Get("only.english"));
                Assert.Equal("[missing.key]", LocaleManager.Get("missing.key"));
            }
            finally
            {
                LocaleManager.Initialize(LocaleFolder, "en");
                try
                {
                    Directory.Delete(folder, recursive: true);
                }
                catch
                {
                }
            }
        }

        [Fact]
        public void Unknown_language_file_falls_back_to_english()
        {
            var folder = Path.Combine(Path.GetTempPath(), "emulator-setup-locale-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(
                    Path.Combine(folder, "en.json"),
                    "{\"Language\":\"English\",\"Strings\":{\"greeting\":\"Hello\"}}");

                LocaleManager.Initialize(folder, "xx-YY");
                Assert.Equal("Hello", LocaleManager.Get("greeting"));
            }
            finally
            {
                LocaleManager.Initialize(LocaleFolder, "en");
                try
                {
                    Directory.Delete(folder, recursive: true);
                }
                catch
                {
                }
            }
        }

        private static Dictionary<string, string> LoadStrings(string file)
        {
            var root = JObject.Parse(File.ReadAllText(Path.Combine(LocaleFolder, file)));
            return root["Strings"].Children<JProperty>()
                .ToDictionary(p => p.Name, p => (string)p.Value);
        }
    }

    public sealed class SettingsTests
    {
        [Fact]
        public void Defaults_match_shipped_settings_json_contract()
        {
            var settings = new PluginSettings();
            settings.Normalize();

            Assert.Equal("gamepad", settings.InputType);
            Assert.Equal(0, settings.PinballWidth);
            Assert.Equal(0, settings.PinballHeight);
            Assert.True(settings.RunOnStartup);
            Assert.True(settings.AutoUpdateEnabled);
            Assert.False(settings.UpdateTemplates);
            Assert.True(settings.AdoptRommRomsPath);
            Assert.Equal(string.Empty, settings.RomsPath);
            Assert.Equal("auto", settings.Language);
            Assert.Empty(settings.Emulators);
        }

        [Fact]
        public void Load_without_file_returns_defaults_and_never_creates_file()
        {
            using (var box = new TempLaunchBox())
            {
                var settings = SettingsStore.Load(box.Paths);
                Assert.Equal("gamepad", settings.InputType);
                Assert.False(File.Exists(box.Paths.SettingsFile));
                Assert.False(Directory.Exists(box.Paths.PluginDir));
            }
        }

        [Fact]
        public void Save_then_load_roundtrips_overrides_with_case_insensitive_keys()
        {
            using (var box = new TempLaunchBox())
            {
                var settings = new PluginSettings
                {
                    InputType = "ARCADE",
                    PinballWidth = 1280,
                    PinballHeight = 720,
                    Language = "pt-BR",
                    RomsPath = @"D:\RomRoot"
                };
                settings.SetOverride("yuzu", new EmulatorOverride { InputType = "gamepad", RomsPath = @"D:\Yuzu" });
                settings.SetOverride("snes9x", new EmulatorOverride { InputType = "gamepad" });

                SettingsStore.Save(box.Paths, settings);

                // User file keeps every key, including an empty override collection.
                var json = File.ReadAllText(box.Paths.SettingsFile);
                Assert.Contains("\"Emulators\"", json);

                var loaded = SettingsStore.Load(box.Paths);
                Assert.Equal("arcade", loaded.InputType);
                Assert.Equal(1280, loaded.PinballWidth);
                Assert.Equal(720, loaded.PinballHeight);
                Assert.Equal("pt-BR", loaded.Language);
                Assert.Equal(@"D:\RomRoot", loaded.RomsPath);
                Assert.Equal(@"D:\Yuzu", loaded.GetOverride("YUZU").RomsPath);
                Assert.Null(loaded.GetOverride("visualpinball"));
            }
        }

        [Fact]
        public void Update_settings_roundtrip_and_clone()
        {
            using (var box = new TempLaunchBox())
            {
                var settings = new PluginSettings
                {
                    AutoUpdateEnabled = false,
                    UpdateTemplates = true
                };

                SettingsStore.Save(box.Paths, settings);

                var loaded = SettingsStore.Load(box.Paths);
                Assert.False(loaded.AutoUpdateEnabled);
                Assert.True(loaded.UpdateTemplates);

                var clone = loaded.Clone();
                Assert.False(clone.AutoUpdateEnabled);
                Assert.True(clone.UpdateTemplates);
            }
        }

        [Fact]
        public void Normalize_drops_empty_overrides_and_invalid_input_types()
        {
            var settings = new PluginSettings();
            settings.Emulators["a"] = new EmulatorOverride { InputType = "bogus", RomsPath = "  " };
            settings.Emulators["b"] = null;
            settings.Emulators["c"] = new EmulatorOverride { InputType = "ARCADE", RomsPath = "  C:\\Roms  " };
            settings.InputType = "weird";
            settings.PinballWidth = -5;

            settings.Normalize();

            Assert.Equal("gamepad", settings.InputType);
            Assert.Equal(0, settings.PinballWidth);
            Assert.False(settings.Emulators.ContainsKey("a"));
            Assert.False(settings.Emulators.ContainsKey("b"));
            Assert.Equal("arcade", settings.Emulators["c"].InputType);
            Assert.Equal(@"C:\Roms", settings.Emulators["c"].RomsPath);
        }

        [Fact]
        public void SetOverride_null_removes_case_insensitive_existing_entry()
        {
            var settings = new PluginSettings();
            settings.SetOverride("Yuzu", new EmulatorOverride { InputType = "arcade" });
            settings.SetOverride("yuzu", null);
            Assert.Empty(settings.Emulators);
        }

        [Fact]
        public void Corrupt_settings_file_falls_back_to_defaults()
        {
            using (var box = new TempLaunchBox())
            {
                Directory.CreateDirectory(box.Paths.PluginDir);
                File.WriteAllText(box.Paths.SettingsFile, "{ not json");
                var loaded = SettingsStore.Load(box.Paths);
                Assert.Equal("gamepad", loaded.InputType);
                Assert.True(loaded.RunOnStartup);
            }
        }
    }
}
