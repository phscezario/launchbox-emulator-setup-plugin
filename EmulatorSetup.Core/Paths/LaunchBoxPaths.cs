using System;
using System.IO;

namespace EmulatorSetup.Core.Paths
{
    /// <summary>
    /// Resolves every path the plugin, CLI and tests work with from a single
    /// LaunchBox install root. User profile folders are injectable so tests can
    /// run against a throw-away root without touching the real AppData.
    /// </summary>
    public sealed class LaunchBoxPaths
    {
        public const string PluginFolderName = "Gamebox Emulator Setup";
        public const string RommPluginFolderName = "RomM LaunchBox Integration";
        public const string EmulatorsFolderName = "Emuladores";
        public const string TemplatesFolderName = "Templates";
        public const string LocalesFolderName = "Locales";
        public const string ImagesFolderName = "Images";
        public const string ModesFolderName = "Modes";
        public const string GeneratedFolderName = "Generated";
        public const string VendorFolderName = "Vendor";
        public const string DependenciesFolderName = "Dependencies";
        public const string PortalsFolderName = "Portals";
        public const string ControllersFolderName = "Controllers";
        public const string LogsFolderName = "Logs";
        public const string BackupsFolderName = "Backups";
        public const string SettingsFileName = "settings.json";
        public const string EmulatorsXmlRelativePath = @"LaunchBox\Data\Emulators.xml";

        public string InstallRoot { get; }
        public string LaunchBoxDir => Path.Combine(InstallRoot, "LaunchBox");
        public string PluginsDir => Path.Combine(LaunchBoxDir, "Plugins");
        public string PluginDir => Path.Combine(PluginsDir, PluginFolderName);
        public string TemplatesDir => Path.Combine(PluginDir, TemplatesFolderName);
        public string LocalesDir => Path.Combine(PluginDir, LocalesFolderName);
        public string ImagesDir => Path.Combine(PluginDir, ImagesFolderName);
        public string ModesDir => Path.Combine(PluginDir, ModesFolderName);
        public string GeneratedModesDir => Path.Combine(ModesDir, GeneratedFolderName);
        public string VendorDir => Path.Combine(PluginDir, VendorFolderName);
        public string DependenciesDir => Path.Combine(VendorDir, DependenciesFolderName);
        public string PortalsDir => Path.Combine(VendorDir, PortalsFolderName);
        public string ControllersDir => Path.Combine(VendorDir, ControllersFolderName);
        public string LogsDir => Path.Combine(PluginDir, LogsFolderName);
        public string BackupsDir => Path.Combine(PluginDir, BackupsFolderName);
        public string ModesBackupsDir => Path.Combine(BackupsDir, "Modes");
        public string SettingsFile => Path.Combine(PluginDir, SettingsFileName);
        public string EmulatorsDir => Path.Combine(InstallRoot, EmulatorsFolderName);
        public string AppsDir => Path.Combine(InstallRoot, "Apps");
        public string EmulatorsXml => Path.Combine(InstallRoot, EmulatorsXmlRelativePath);
        public string RommSettingsFile => Path.Combine(PluginsDir, RommPluginFolderName, SettingsFileName);

        public string AppDataDir { get; }
        public string LocalAppDataDir { get; }
        public string DocumentsDir { get; }
        public string ProgramDataDir { get; }
        public string StartupDir => Path.Combine(AppDataDir, "Microsoft", "Windows", "Start Menu", "Programs", "Startup");
        public string AppBaseDir { get; }

        public LaunchBoxPaths(
            string installRoot,
            string appDataDir = null,
            string localAppDataDir = null,
            string documentsDir = null,
            string appBaseDir = null,
            string programDataDir = null)
        {
            if (string.IsNullOrWhiteSpace(installRoot))
            {
                throw new ArgumentException("Install root is required.", nameof(installRoot));
            }

            InstallRoot = NormalizeRoot(installRoot);
            AppDataDir = NormalizeRoot(appDataDir ?? GetFolder(Environment.SpecialFolder.ApplicationData, "APPDATA"));
            LocalAppDataDir = NormalizeRoot(localAppDataDir ?? GetFolder(Environment.SpecialFolder.LocalApplicationData, "LOCALAPPDATA"));
            DocumentsDir = NormalizeRoot(documentsDir ?? GetFolder(Environment.SpecialFolder.MyDocuments, "USERPROFILE"));
            ProgramDataDir = NormalizeRoot(programDataDir ?? GetFolder(Environment.SpecialFolder.CommonApplicationData, "PROGRAMDATA"));
            AppBaseDir = NormalizeRoot(appBaseDir ?? AppDomain.CurrentDomain.BaseDirectory);
        }

        public LaunchBoxPaths WithUserFolders(string appDataDir, string localAppDataDir, string documentsDir)
            => new LaunchBoxPaths(InstallRoot, appDataDir ?? AppDataDir, localAppDataDir ?? LocalAppDataDir, documentsDir ?? DocumentsDir, AppBaseDir, ProgramDataDir);

        public LaunchBoxPaths WithInstallRoot(string installRoot)
            => new LaunchBoxPaths(installRoot, AppDataDir, LocalAppDataDir, DocumentsDir, AppBaseDir, ProgramDataDir);

        /// <summary>
        /// Walks up from <paramref name="startDirectory"/> looking for the folder
        /// that contains a "LaunchBox" directory. Returns null when none is found.
        /// </summary>
        public static LaunchBoxPaths Discover(string startDirectory = null)
        {
            var dir = startDirectory;
            if (string.IsNullOrWhiteSpace(dir))
            {
                dir = AppDomain.CurrentDomain.BaseDirectory;
            }

            try
            {
                var current = new DirectoryInfo(Path.GetFullPath(dir));
                for (var depth = 0; depth < 10 && current != null; depth++)
                {
                    if (Directory.Exists(Path.Combine(current.FullName, "LaunchBox")))
                    {
                        return new LaunchBoxPaths(current.FullName);
                    }

                    current = current.Parent;
                }
            }
            catch
            {
            }

            return null;
        }

        public static LaunchBoxPaths DiscoverFromBaseDirectory() => Discover(AppDomain.CurrentDomain.BaseDirectory);

        private static string NormalizeRoot(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            try
            {
                return Path.GetFullPath(path.Trim().Trim('"')).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch
            {
                return path.Trim().Trim('"').TrimEnd('\\', '/');
            }
        }

        private static string GetFolder(Environment.SpecialFolder folder, string envFallback)
        {
            try
            {
                var value = Environment.GetFolderPath(folder);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }
            catch
            {
            }

            return Environment.GetEnvironmentVariable(envFallback) ?? string.Empty;
        }
    }
}
