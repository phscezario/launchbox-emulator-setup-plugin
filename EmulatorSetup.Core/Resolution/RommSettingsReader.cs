using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using EmulatorSetup.Core.Configurators;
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
            var definition = EmulatorCatalog.Find(emulatorKey);
            var systemFolders = definition?.RommSubfolders ?? new List<string>();
            var primaryFolder = definition?.RommSubfolder ?? string.Empty;

            // 1. Per-emulator override.
            var perEmulator = settings.GetOverride(emulatorKey);
            if (perEmulator != null && !string.IsNullOrWhiteSpace(perEmulator.RomsPath))
            {
                SplitBaseAndSystem(perEmulator.RomsPath, systemFolders, primaryFolder, out var overrideBase, out var overridePath);
                return Create(overridePath, overrideBase, RomRootSource.Override);
            }

            // 2. Global user override in the plugin's own settings.json.
            if (!string.IsNullOrWhiteSpace(settings.RomsPath))
            {
                SplitBaseAndSystem(settings.RomsPath, systemFolders, primaryFolder, out var globalBase, out var globalPath);
                return Create(globalPath, globalBase, RomRootSource.Global);
            }

            // 3. RomM plugin settings RomsPath + \romm\roms\<system> (read-only).
            if (settings.AdoptRommRomsPath && romm != null && romm.Found && !string.IsNullOrWhiteSpace(romm.RomsPath))
            {
                var rommBase = AppendRommRoms(romm.RomsPath);
                return Create(
                    AppendSystemFolder(rommBase, primaryFolder),
                    rommBase,
                    RomRootSource.Romm);
            }

            // 4. Inferred from LaunchBox games' ApplicationPath (\Roms\romm\roms\).
            if (!string.IsNullOrWhiteSpace(detectedRomRootHint))
            {
                SplitBaseAndSystem(detectedRomRootHint, systemFolders, primaryFolder, out var detectedBase, out var detectedPath);
                return Create(detectedPath, detectedBase, RomRootSource.Detected);
            }

            // 5. Default layout below the LaunchBox install root.
            var defaultBase = Path.Combine(paths.InstallRoot, "Roms", "romm", "roms");
            return Create(
                AppendSystemFolder(defaultBase, primaryFolder),
                defaultBase,
                RomRootSource.Default);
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

        /// <summary>
        /// Resolves the per-emulator RomM root: RomsPath + \romm\roms\<system>.
        /// Accepts a RomsPath that already includes \romm\roms or a system subfolder.
        /// </summary>
        public static string AppendRommRoms(string romsPath, string systemFolder)
        {
            var normalized = Normalize(romsPath);
            var folder = NormalizeSystemFolder(systemFolder);
            const string marker = @"\romm\roms";
            var index = normalized.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (index >= 0)
            {
                var end = index + marker.Length;
                if (end == normalized.Length || normalized[end] == '\\')
                {
                    var basePath = normalized.Substring(0, end);
                    return AppendSystemFolder(basePath, folder);
                }
            }

            return AppendSystemFolder(AppendRommRoms(normalized), folder);
        }

        /// <summary>
        /// Appends the emulator's system folder below a ROM base root without
        /// duplicating it when the path already ends with that folder.
        /// </summary>
        public static string AppendSystemFolder(string root, string systemFolder)
        {
            var normalized = Normalize(root);
            var folder = NormalizeSystemFolder(systemFolder);
            if (normalized.Length == 0 || folder.Length == 0)
            {
                return normalized;
            }

            if (normalized.EndsWith("\\" + folder, StringComparison.OrdinalIgnoreCase))
            {
                return normalized;
            }

            return Path.Combine(normalized, folder);
        }

        private static RomRootResolution Create(string path, string basePath, RomRootSource source)
        {
            return new RomRootResolution
            {
                Path = path,
                BasePath = basePath,
                Source = source
            };
        }

        private static void SplitBaseAndSystem(
            string raw,
            IEnumerable<string> systemFolders,
            string primaryFolder,
            out string basePath,
            out string path)
        {
            var normalized = Normalize(raw);
            if (normalized.Length == 0)
            {
                basePath = normalized;
                path = normalized;
                return;
            }

            // An override may already point at one of this emulator's system
            // folders (e.g. E:\Roms\Wii or D:\Roms\romm\roms\CPS). Strip only
            // that final folder to recover the shared base used by templates.
            if (systemFolders != null)
            {
                foreach (var systemFolder in systemFolders)
                {
                    var folder = NormalizeSystemFolder(systemFolder);
                    if (folder.Length == 0)
                    {
                        continue;
                    }

                    var suffix = "\\" + folder;
                    if (normalized.Length > suffix.Length &&
                        normalized.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    {
                        path = normalized;
                        basePath = normalized.Substring(0, normalized.Length - suffix.Length).TrimEnd('\\', '/');
                        return;
                    }
                }
            }

            var primary = NormalizeSystemFolder(primaryFolder);
            if (!string.IsNullOrEmpty(primary))
            {
                basePath = normalized;
                path = AppendSystemFolder(normalized, primary);
                return;
            }

            basePath = normalized;
            path = normalized;
        }

        private static string NormalizeSystemFolder(string systemFolder)
        {
            return (systemFolder ?? string.Empty).Trim().Trim('\\', '/');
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
