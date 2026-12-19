using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Paths;

namespace EmulatorSetup.Core.Detection
{
    public sealed class RegisteredLaunchBoxEmulator
    {
        public string Title { get; set; } = string.Empty;
        public string ApplicationPath { get; set; } = string.Empty;
    }

    public static class EmulatorsXmlReader
    {
        public static List<RegisteredLaunchBoxEmulator> Read(LaunchBoxPaths paths)
        {
            var result = new List<RegisteredLaunchBoxEmulator>();
            try
            {
                if (!File.Exists(paths.EmulatorsXml))
                {
                    return result;
                }

                var doc = XDocument.Load(paths.EmulatorsXml, LoadOptions.None);
                foreach (var element in doc.Descendants().Where(e => string.Equals(e.Name.LocalName, "Emulator", StringComparison.OrdinalIgnoreCase)))
                {
                    var title = ChildValue(element, "Title");
                    var appPath = ChildValue(element, "ApplicationPath");
                    if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(appPath))
                    {
                        continue;
                    }

                    result.Add(new RegisteredLaunchBoxEmulator { Title = title, ApplicationPath = appPath });
                }
            }
            catch
            {
            }

            return result;
        }

        private static string ChildValue(XElement parent, string localName)
        {
            return parent.Elements()
                .FirstOrDefault(e => string.Equals(e.Name.LocalName, localName, StringComparison.OrdinalIgnoreCase))
                ?.Value?.Trim() ?? string.Empty;
        }
    }

    public static class EmulatorDetector
    {
        public static List<EmulatorDetection> DetectAll(LaunchBoxPaths paths, IEnumerable<EmulatorDefinition> catalog)
        {
            var registered = EmulatorsXmlReader.Read(paths);
            return catalog.Select(def => Detect(paths, def, registered)).ToList();
        }

        public static EmulatorDetection Detect(LaunchBoxPaths paths, EmulatorDefinition definition, IReadOnlyList<RegisteredLaunchBoxEmulator> registered = null)
        {
            registered = registered ?? EmulatorsXmlReader.Read(paths);
            var detection = new EmulatorDetection { Definition = definition };

            foreach (var candidate in definition.ExecutableCandidates ?? new List<string>())
            {
                var full = Path.Combine(paths.InstallRoot, candidate.Replace('/', '\\').TrimStart('\\'));
                if (File.Exists(full))
                {
                    detection.ExecutablePresent = true;
                    detection.MatchedExecutablePath = full;
                    break;
                }
            }

            foreach (var emulator in registered)
            {
                if (Matches(emulator, definition))
                {
                    detection.Registered = true;
                    if (!string.IsNullOrWhiteSpace(emulator.Title))
                    {
                        detection.RegisteredTitles.Add(emulator.Title);
                    }

                    if (!string.IsNullOrWhiteSpace(emulator.ApplicationPath))
                    {
                        detection.RegisteredApplicationPaths.Add(emulator.ApplicationPath);
                    }
                }
            }

            if (detection.Registered && detection.ExecutablePresent)
            {
                detection.Status = EmulatorStatus.Active;
            }
            else if (detection.ExecutablePresent)
            {
                detection.Status = EmulatorStatus.PresentNotRegistered;
            }
            else
            {
                detection.Status = EmulatorStatus.NotInstalled;
            }

            return detection;
        }

        private static bool Matches(RegisteredLaunchBoxEmulator emulator, EmulatorDefinition definition)
        {
            var title = (emulator.Title ?? string.Empty).Trim();
            if (title.Length > 0)
            {
                foreach (var fragment in definition.RegistrationTitles ?? new List<string>())
                {
                    if (!string.IsNullOrWhiteSpace(fragment) &&
                        title.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
            }

            var appPath = NormalizeAppPath(emulator.ApplicationPath);
            if (appPath.Length > 0)
            {
                foreach (var candidate in definition.ExecutableCandidates ?? new List<string>())
                {
                    var normalizedCandidate = NormalizeAppPath(candidate);
                    if (appPath.Equals(normalizedCandidate, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }

                    var file = Path.GetFileName(normalizedCandidate);
                    if (file.Length > 0 && appPath.EndsWith("\\" + file, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static string NormalizeAppPath(string path)
        {
            var value = (path ?? string.Empty).Trim().Trim('"').Replace('/', '\\');
            while (value.StartsWith(".\\", StringComparison.Ordinal))
            {
                value = value.Substring(2);
            }

            while (value.StartsWith("..\\", StringComparison.Ordinal))
            {
                value = value.Substring(3);
            }

            return value;
        }
    }
}
