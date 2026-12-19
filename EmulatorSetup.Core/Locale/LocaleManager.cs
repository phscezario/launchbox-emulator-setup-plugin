using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace EmulatorSetup.Core.Locale
{
    /// <summary>
    /// Internationalization for the plugin. Mirrors the RomM LaunchBox plugin's
    /// LocaleManager: JSON files named by language code in a Locales folder,
    /// each with a "Language" display name and a "Strings" dictionary. Missing
    /// keys fall back to English.
    /// </summary>
    public static class LocaleManager
    {
        private static Dictionary<string, string> _strings = new Dictionary<string, string>();
        private static Dictionary<string, string> _fallback = new Dictionary<string, string>();
        private static volatile bool _initialized;
        private static string _localeFolder;
        private static string _languageCode;
        private static readonly object InitLock = new object();

        /// <summary>
        /// Resolves the "auto" setting to a concrete locale code using the current
        /// UI culture (pt* -> pt-BR, everything else -> en).
        /// </summary>
        public static string ResolveLanguage(string setting)
        {
            if (string.IsNullOrWhiteSpace(setting) || setting.Trim().Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                var culture = CultureInfo.CurrentUICulture ?? CultureInfo.CurrentCulture;
                var name = culture?.Name ?? string.Empty;
                return name.StartsWith("pt", StringComparison.OrdinalIgnoreCase) ? "pt-BR" : "en";
            }

            return setting.Trim();
        }

        public static List<KeyValuePair<string, string>> GetAvailableLanguages(string localeFolder)
        {
            var result = new List<KeyValuePair<string, string>>();
            if (!Directory.Exists(localeFolder))
            {
                return result;
            }

            foreach (var file in Directory.GetFiles(localeFolder, "*.json"))
            {
                try
                {
                    var data = JsonConvert.DeserializeObject<LocaleFile>(File.ReadAllText(file));
                    if (data != null && !string.IsNullOrEmpty(data.Language))
                    {
                        var code = Path.GetFileNameWithoutExtension(file);
                        result.Add(new KeyValuePair<string, string>(code, data.Language));
                    }
                }
                catch
                {
                }
            }

            return result.OrderBy(kvp => kvp.Value, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static void Initialize(string localeFolder, string languageCode)
        {
            lock (InitLock)
            {
                _localeFolder = localeFolder;
                _languageCode = languageCode;
                _fallback = LoadLanguage(Path.Combine(localeFolder, "en.json"));

                if (!string.IsNullOrEmpty(languageCode) &&
                    !languageCode.Equals("en", StringComparison.OrdinalIgnoreCase))
                {
                    _strings = LoadLanguage(Path.Combine(localeFolder, languageCode + ".json"));
                    if (_strings.Count == 0)
                    {
                        _strings = new Dictionary<string, string>(_fallback);
                    }
                }
                else
                {
                    _strings = new Dictionary<string, string>(_fallback);
                }

                _initialized = true;
            }
        }

        /// <summary>Resets initialization state (used by tests).</summary>
        public static void Reset()
        {
            lock (InitLock)
            {
                _initialized = false;
                _strings = new Dictionary<string, string>();
                _fallback = new Dictionary<string, string>();
                _localeFolder = null;
                _languageCode = null;
            }
        }

        public static string CurrentLanguage => _languageCode ?? "en";

        public static string Get(string key)
        {
            EnsureInitialized();

            if (_strings.TryGetValue(key, out var value))
            {
                return value;
            }

            if (_fallback.TryGetValue(key, out var fallbackValue))
            {
                return fallbackValue;
            }

            return "[" + key + "]";
        }

        public static string GetOrDefault(string key, string fallback)
        {
            var value = Get(key);
            return string.IsNullOrWhiteSpace(value) || value == "[" + key + "]" ? fallback : value;
        }

        public static string Get(string key, params object[] args)
        {
            var template = Get(key);
            try
            {
                return string.Format(CultureInfo.InvariantCulture, template, args);
            }
            catch
            {
                return template;
            }
        }

        private static void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            lock (InitLock)
            {
                if (_initialized)
                {
                    return;
                }

                string folder = null;
                string language = "auto";
                try
                {
                    var paths = Paths.LaunchBoxPaths.DiscoverFromBaseDirectory();
                    if (paths != null)
                    {
                        if (Directory.Exists(paths.LocalesDir))
                        {
                            folder = paths.LocalesDir;
                        }

                        if (File.Exists(paths.SettingsFile))
                        {
                            language = Storage.SettingsStore.LoadFromFile(paths.SettingsFile).Language ?? "auto";
                        }
                    }
                }
                catch
                {
                }

                if (folder == null)
                {
                    var candidates = new[]
                    {
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Locales"),
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "Plugins", Paths.LaunchBoxPaths.PluginFolderName, "Locales")
                    };

                    folder = candidates.FirstOrDefault(Directory.Exists) ?? candidates[0];
                }

                try
                {
                    Initialize(folder, ResolveLanguage(language));
                }
                catch
                {
                    _fallback = new Dictionary<string, string>();
                    _strings = new Dictionary<string, string>();
                    _initialized = true;
                }
            }
        }

        private static Dictionary<string, string> LoadLanguage(string filePath)
        {
            var result = new Dictionary<string, string>();
            if (!File.Exists(filePath))
            {
                return result;
            }

            try
            {
                var data = JsonConvert.DeserializeObject<LocaleFile>(File.ReadAllText(filePath));
                if (data?.Strings != null)
                {
                    foreach (var pair in data.Strings)
                    {
                        result[pair.Key] = pair.Value;
                    }
                }
            }
            catch
            {
            }

            return result;
        }

        private sealed class LocaleFile
        {
            public string Language { get; set; }
            public Dictionary<string, string> Strings { get; set; }
        }
    }
}
