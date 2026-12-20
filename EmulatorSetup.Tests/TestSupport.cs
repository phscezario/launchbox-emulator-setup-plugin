using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml.Linq;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Registry;
using EmulatorSetup.Core.Storage;

namespace EmulatorSetup.Tests
{
    /// <summary>
    /// Isolated LaunchBox install root plus isolated user profile folders so
    /// tests never read or write the real machine configuration.
    /// </summary>
    internal sealed class TempLaunchBox : IDisposable
    {
        public string Root { get; }
        public string AppData { get; }
        public string LocalAppData { get; }
        public string Documents { get; }
        public string ProgramData { get; }
        public string TemplatesDir { get; }
        public LaunchBoxPaths Paths { get; }

        public TempLaunchBox(bool copyTemplatesToPlugin = false)
        {
            var id = Guid.NewGuid().ToString("N");
            var baseDir = Path.Combine(Path.GetTempPath(), "emulator-setup-tests", id);
            Root = Path.Combine(baseDir, "root");
            AppData = Path.Combine(baseDir, "appdata");
            LocalAppData = Path.Combine(baseDir, "localappdata");
            Documents = Path.Combine(baseDir, "documents");
            ProgramData = Path.Combine(baseDir, "programdata");

            Directory.CreateDirectory(Path.Combine(Root, "LaunchBox", "Data"));
            Directory.CreateDirectory(AppData);
            Directory.CreateDirectory(LocalAppData);
            Directory.CreateDirectory(Documents);
            Directory.CreateDirectory(ProgramData);

            var templatesSource = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates");
            TemplatesDir = copyTemplatesToPlugin
                ? Path.Combine(Root, "LaunchBox", "Plugins", LaunchBoxPaths.PluginFolderName, "Templates")
                : templatesSource;

            if (copyTemplatesToPlugin)
            {
                CopyDirectory(templatesSource, TemplatesDir);
            }

            Paths = new LaunchBoxPaths(Root, AppData, LocalAppData, Documents, AppDomain.CurrentDomain.BaseDirectory, ProgramData);
        }

        public string Exe(string relativePath)
        {
            var full = Path.Combine(Root, relativePath.Replace('/', '\\').TrimStart('\\'));
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllBytes(full, Array.Empty<byte>());
            return full;
        }

        public string RootFile(string relativePath, string content = null)
        {
            var full = Path.Combine(Root, relativePath.Replace('/', '\\').TrimStart('\\'));
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllText(full, content ?? string.Empty, new UTF8Encoding(false));
            return full;
        }

        public string AppDataFile(string relativePath, string content = null)
        {
            var full = Path.Combine(AppData, relativePath.Replace('/', '\\').TrimStart('\\'));
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllText(full, content ?? string.Empty, new UTF8Encoding(false));
            return full;
        }

        public string DocumentsFile(string relativePath, string content = null)
        {
            var full = Path.Combine(Documents, relativePath.Replace('/', '\\').TrimStart('\\'));
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllText(full, content ?? string.Empty, new UTF8Encoding(false));
            return full;
        }

        public string LocalAppDataFile(string relativePath, string content = null)
        {
            var full = Path.Combine(LocalAppData, relativePath.Replace('/', '\\').TrimStart('\\'));
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllText(full, content ?? string.Empty, new UTF8Encoding(false));
            return full;
        }

        public void Register(params (string Title, string ApplicationPath)[] emulators)
        {
            var root = new XElement("LaunchBox",
                new XElement("EmulatorPlatforms"),
                new XElement("Emulators"));
            var emulatorsElement = root.Element("Emulators");
            foreach (var item in emulators)
            {
                emulatorsElement.Add(new XElement("Emulator",
                    new XElement("Title", item.Title),
                    new XElement("ApplicationPath", item.ApplicationPath)));
            }

            var file = Path.Combine(Root, "LaunchBox", "Data", "Emulators.xml");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            new XDocument(new XDeclaration("1.0", "utf-8", null), root).Save(file);
        }

        public void WriteLaunchBoxGames(params string[] applicationPaths)
        {
            var root = new XElement("LaunchBox", new XElement("Games"));
            var games = root.Element("Games");
            foreach (var path in applicationPaths)
            {
                games.Add(new XElement("Game",
                    new XElement("Title", Path.GetFileNameWithoutExtension(path)),
                    new XElement("ApplicationPath", path)));
            }

            var file = Path.Combine(Root, "LaunchBox", "Data", "Games.xml");
            new XDocument(new XDeclaration("1.0", "utf-8", null), root).Save(file);
        }

        public void WriteRommSettings(string romsPath)
        {
            var dir = Path.Combine(Root, "LaunchBox", "Plugins", LaunchBoxPaths.RommPluginFolderName);
            Directory.CreateDirectory(dir);
            File.WriteAllText(
                Path.Combine(dir, "settings.json"),
                "{\n  \"RomsPath\": \"" + (romsPath ?? string.Empty).Replace("\\", "\\\\") + "\"\n}\n",
                new UTF8Encoding(false));
        }

        public void WriteSettings(PluginSettings settings)
        {
            Directory.CreateDirectory(Paths.PluginDir);
            File.WriteAllText(Paths.SettingsFile, SettingsStore.Serialize(settings), new UTF8Encoding(false));
        }

        public string Template(string relativeTemplatePath)
        {
            return File.ReadAllText(Path.Combine(TemplatesDir, relativeTemplatePath.Replace('/', '\\')), Encoding.UTF8);
        }

        public static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                var rel = file.Substring(source.Length).TrimStart('\\', '/');
                var target = Path.Combine(destination, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(file, target, overwrite: true);
            }
        }

        public void Dispose()
        {
            try
            {
                var parent = Path.GetDirectoryName(Root);
                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
                {
                    Directory.Delete(parent, recursive: true);
                }
            }
            catch
            {
            }
        }
    }

    internal sealed class FakeRegistryStore : IRegistryStore
    {
        private readonly Dictionary<string, bool> _keys = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, RegistryValueData> _values = new Dictionary<string, RegistryValueData>(StringComparer.OrdinalIgnoreCase);
        private readonly List<RegistryValuePlan> _writes = new List<RegistryValuePlan>();
        private readonly List<string> _backups = new List<string>();
        private readonly List<string> _backedSubKeys = new List<string>();

        public IReadOnlyList<RegistryValuePlan> Writes => _writes;
        public IReadOnlyList<string> Backups => _backups;
        public IReadOnlyList<string> BackedSubKeys => _backedSubKeys;
        public bool BackupResult { get; set; } = true;

        public void EnsureKey(string subKey)
        {
            // Registry keys exist implicitly when a descendant exists.
            var current = (subKey ?? string.Empty).Trim('\\');
            while (true)
            {
                _keys[current] = true;
                if (current.Length == 0)
                {
                    break;
                }

                var slash = current.LastIndexOf('\\');
                current = slash < 0 ? string.Empty : current.Substring(0, slash);
            }
        }

        public void SeedValue(string subKey, string name, string value)
        {
            EnsureKey(subKey);
            _values[Key(subKey, name)] = new RegistryValueData
            {
                Exists = true,
                Kind = RegValueKind.String,
                StringValue = value
            };
        }

        public void SeedDword(string subKey, string name, int value)
        {
            EnsureKey(subKey);
            _values[Key(subKey, name)] = new RegistryValueData
            {
                Exists = true,
                Kind = RegValueKind.Dword,
                DwordValue = value
            };
        }

        public void SeedBinary(string subKey, string name, byte[] value)
        {
            EnsureKey(subKey);
            _values[Key(subKey, name)] = new RegistryValueData
            {
                Exists = true,
                Kind = RegValueKind.Binary,
                BinaryValue = value
            };
        }

        public RegistryValueData Peek(string subKey, string name)
        {
            return _values.TryGetValue(Key(subKey, name), out var value)
                ? value
                : new RegistryValueData { Kind = RegValueKind.Other };
        }

        public bool KeyExists(string subKey)
        {
            return _keys.TryGetValue(subKey ?? string.Empty, out var exists) && exists;
        }

        public RegistryValueData GetValue(string subKey, string name)
        {
            return _values.TryGetValue(Key(subKey, name), out var value)
                ? value
                : new RegistryValueData { Kind = RegValueKind.Other };
        }

        public void SetValue(RegistryValuePlan value)
        {
            _writes.Add(value.Clone());
            EnsureKey(value.SubKey);
            _values[Key(value.SubKey, value.Name)] = new RegistryValueData
            {
                Exists = true,
                Kind = value.Kind,
                StringValue = value.StringData,
                DwordValue = value.DwordData,
                BinaryValue = value.BinaryData
            };
        }

        public bool BackupKey(string subKey, string filePath)
        {
            _backedSubKeys.Add(subKey);
            _backups.Add(filePath);
            if (!BackupResult)
            {
                return false;
            }

            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            if (!File.Exists(filePath))
            {
                File.WriteAllText(filePath, "Windows Registry Editor Version 5.00\r\n");
            }

            return true;
        }

        private static string Key(string subKey, string name)
            => (subKey ?? string.Empty) + "\u0000" + (name ?? string.Empty);
    }

    internal static class TestLocale
    {
        private static readonly object Gate = new object();
        private static bool _initialized;

        public static void EnsureInitialized()
        {
            lock (Gate)
            {
                if (_initialized)
                {
                    return;
                }

                LocaleManager.Initialize(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Locales"), "en");
                _initialized = true;
            }
        }
    }
}
