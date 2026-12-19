using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using EmulatorSetup.Core.Paths;

namespace EmulatorSetup.Core.Resolution
{
    /// <summary>
    /// Reads ApplicationPath values from LaunchBox\Data\Games.xml. Used only as
    /// a fallback hint for the ROM root when neither a per-emulator override nor
    /// the RomM plugin settings provide one.
    /// </summary>
    public static class GamesXmlReader
    {
        public static List<string> ReadApplicationPaths(LaunchBoxPaths paths)
        {
            var result = new List<string>();
            try
            {
                var file = Path.Combine(paths.InstallRoot, "LaunchBox", "Data", "Games.xml");
                if (!File.Exists(file))
                {
                    return result;
                }

                var doc = XDocument.Load(file, LoadOptions.None);
                foreach (var element in doc.Descendants())
                {
                    if (string.Equals(element.Name.LocalName, "ApplicationPath", StringComparison.OrdinalIgnoreCase))
                    {
                        var value = element.Value?.Trim();
                        if (!string.IsNullOrEmpty(value))
                        {
                            result.Add(value);
                        }
                    }
                }
            }
            catch
            {
            }

            return result;
        }

        public static string FindRomRootHint(LaunchBoxPaths paths)
        {
            return LaunchBoxRommHint.Find(ReadApplicationPaths(paths));
        }
    }
}
