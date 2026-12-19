using System;
using System.IO;
using Newtonsoft.Json;
using EmulatorSetup.Core.IO;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Paths;

namespace EmulatorSetup.Core.Storage
{
    /// <summary>
    /// Loads and saves the plugin's own settings.json. This never touches the
    /// RomM plugin settings.json.
    /// </summary>
    public static class SettingsStore
    {
        private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Include
        };

        public static PluginSettings Load(LaunchBoxPaths paths)
        {
            try
            {
                if (!File.Exists(paths.SettingsFile))
                {
                    var defaults = new PluginSettings();
                    defaults.Normalize();
                    return defaults;
                }

                var settings = LoadFromFile(paths.SettingsFile);
                settings.Normalize();
                return settings;
            }
            catch
            {
                var fallback = new PluginSettings();
                fallback.Normalize();
                return fallback;
            }
        }

        public static PluginSettings LoadFromFile(string filePath)
        {
            if (!File.Exists(filePath))
            {
                return new PluginSettings();
            }

            var json = File.ReadAllText(filePath);
            var settings = JsonConvert.DeserializeObject<PluginSettings>(json, SerializerSettings) ?? new PluginSettings();
            settings.Normalize();
            return settings;
        }

        public static string Serialize(PluginSettings settings)
        {
            var clone = (settings ?? new PluginSettings()).Clone();
            clone.Normalize();
            return JsonConvert.SerializeObject(clone, SerializerSettings);
        }

        public static void Save(LaunchBoxPaths paths, PluginSettings settings)
        {
            var json = Serialize(settings);
            SafeFileWriter.WriteAllText(paths.SettingsFile, json);
        }
    }
}
