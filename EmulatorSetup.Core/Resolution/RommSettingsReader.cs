using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Paths;

namespace EmulatorSetup.Core.Resolution
{
    /// <summary>
    /// Read-only reader for the RomM LaunchBox Integration plugin's settings.json.
    /// This class never writes that file.
    /// </summary>
    public static class RommSettingsReader
    {
        public static RommSettingsInfo Read(LaunchBoxPaths paths)
        {
            var info = new RommSettingsInfo { FilePath = paths.RommSettingsFile };
            try
            {
                if (!File.Exists(paths.RommSettingsFile))
                {
                    return info;
                }

                info.Found = true;
                var json = File.ReadAllText(paths.RommSettingsFile);
                var root = Newtonsoft.Json.Linq.JObject.Parse(json);
                var token = root["RomsPath"];
                if (token != null && token.Type != Newtonsoft.Json.Linq.JTokenType.Null)
                {
                    info.RomsPath = (token.ToString() ?? string.Empty).Trim();
                }
            }
            catch (Exception ex)
            {
                info.Error = ex.Message;
            }

            return info;
        }
    }

    public static class RomRootResolver
    {
        public const string RommSubPath = @"romm\roms";

        public static RomRootResolution Resolve(
            PluginSettings settings,
            string emulatorKey,
            RommSettingsInfo romm,
            LaunchBoxPaths paths,
            string detectedRomRootHint = null)
        {
            settings = settings ?? new PluginSettings();

            // 1. Per-emulator override.
            var perEmulator = settings.GetOverride(emulatorKey);
            if (perEmulator != null && !string.IsNullOrWhiteSpace(perEmulator.RomsPath))
            {
                return new RomRootResolution
                {
                    Path = Normalize(perEmulator.RomsPath),
                    Source = RomRootSource.Override
                };
            }

            // 2. Global user override in the plugin's own settings.json.
            if (!string.IsNullOrWhiteSpace(settings.RomsPath))
            {
                return new RomRootResolution
                {
                    Path = Normalize(settings.RomsPath),
                    Source = RomRootSource.Global
                };
            }

            // 3. RomM plugin settings RomsPath + \romm\roms (read-only).
            if (settings.AdoptRommRomsPath && romm != null && romm.Found && !string.IsNullOrWhiteSpace(romm.RomsPath))
            {
                return new RomRootResolution
                {
                    Path = AppendRommRoms(romm.RomsPath),
                    Source = RomRootSource.Romm
                };
            }

            // 4. Inferred from LaunchBox games' ApplicationPath (\Roms\romm\roms\).
            if (!string.IsNullOrWhiteSpace(detectedRomRootHint))
            {
                return new RomRootResolution
                {
                    Path = Normalize(detectedRomRootHint),
                    Source = RomRootSource.Detected
                };
            }

            // 5. Default layout below the LaunchBox install root.
            return new RomRootResolution
            {
                Path = Path.Combine(paths.InstallRoot, "Roms", "romm", "roms"),
                Source = RomRootSource.Default
            };
        }

        public static string AppendRommRoms(string romsPath)
        {
            var normalized = Normalize(romsPath);
            if (normalized.EndsWith(@"\romm\roms", StringComparison.OrdinalIgnoreCase))
            {
                return normalized;
            }

            return Path.Combine(normalized, "romm", "roms");
        }

        public static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            var trimmed = path.Trim().Trim('"').Trim();
            try
            {
                return Path.GetFullPath(trimmed).TrimEnd('\\', '/');
            }
            catch
            {
                return trimmed.TrimEnd('\\', '/');
            }
        }
    }

    /// <summary>
    /// Finds a ROM root inside LaunchBox game paths: any segment matching
    /// \Roms\romm\roms\ yields the absolute root that ends at "roms".
    /// </summary>
    public static class LaunchBoxRommHint
    {
        private static readonly Regex RootPattern = new Regex(
            @"^(?<root>[A-Za-z]:[\\/](?:.*?[\\/])?Roms[\\/]romm[\\/]roms)(?=[\\/]|$)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static string Find(IEnumerable<string> applicationPaths)
        {
            if (applicationPaths == null)
            {
                return null;
            }

            foreach (var raw in applicationPaths)
            {
                var found = FindInPath(raw);
                if (!string.IsNullOrEmpty(found))
                {
                    return found;
                }
            }

            return null;
        }

        public static string FindInPath(string applicationPath)
        {
            if (string.IsNullOrWhiteSpace(applicationPath))
            {
                return null;
            }

            var match = RootPattern.Match(applicationPath.Trim());
            if (!match.Success)
            {
                return null;
            }

            return match.Groups["root"].Value.Replace('/', '\\').TrimEnd('\\');
        }
    }
}
