using System;
using System.Text.RegularExpressions;
using EmulatorSetup.Core.Engine;

namespace EmulatorSetup.Core.Paths
{
    /// <summary>
    /// Repairs paths left behind by the legacy drive letters/layouts. Only
    /// well-known legacy prefixes are rewritten; unrelated strings and
    /// unrelated keys are left exactly as they are.
    /// </summary>
    public static class PathRewriter
    {
        // Matches every legacy prefix in a single pass so a rewritten root can
        // never be re-matched by a later rule (e.g. D:/Roms/romm/roms -> ...):
        //   S:/Jogos/_GAMEBOX/Roms/romm/roms -> RomRoot
        //   S:/Jogos/ROMS or D:\ROMS         -> RomRoot
        //   D:\Jogos\Emuladores              -> <InstallRoot>\Emuladores
        //   D:\Jogos\_GAMEBOX                -> <InstallRoot>
        private static readonly Regex LegacyPattern = new Regex(
            @"(?<![A-Za-z0-9])(?:" +
            @"(?<romm>[A-Za-z]:(?<sep>[\\/]+)(?:Jogos|Jggos)[\\/]+_GAMEBOX[\\/]+Roms[\\/]+romm[\\/]+roms)" +
            @"|(?<rom>[A-Za-z]:(?<sep>[\\/]+)(?:(?:Jogos|Jggos)[\\/]+)?ROMS?)" +
            @"|(?<emul>[A-Za-z]:(?<sep>[\\/]+)(?:Jogos|Jggos)[\\/]+Emuladores)" +
            @"|(?<install>[A-Za-z]:(?<sep>[\\/]+)(?:Jogos|Jggos)[\\/]+_GAMEBOX)" +
            @")(?=[\\/]|$|[;""',\s])",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static string RewriteLegacyPaths(string text, SetupContext context)
        {
            return context == null
                ? text
                : RewriteLegacyPaths(text, context.InstallRoot, context.RomRoot);
        }

        public static string RewriteLegacyPaths(string text, string installRoot, string romRoot)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            var install = (installRoot ?? string.Empty).TrimEnd('\\', '/');
            var rom = (romRoot ?? string.Empty).TrimEnd('\\', '/');

            if (install.Length > 0 || rom.Length > 0)
            {
                text = LegacyPattern.Replace(text, m =>
                {
                    var separator = m.Groups["sep"].Value;
                    if (m.Groups["romm"].Success || m.Groups["rom"].Success)
                    {
                        return FormatRoot(rom, separator);
                    }

                    if (m.Groups["emul"].Success)
                    {
                        return FormatRoot(install, separator) + Sep(separator) + "Emuladores";
                    }

                    return FormatRoot(install, separator);
                });
            }

            return text;
        }

        /// <summary>
        /// Rewrites a single path value using the same legacy rules.
        /// </summary>
        public static string RewritePath(string path, SetupContext context)
        {
            return RewriteLegacyPaths(path, context);
        }

        private static string FormatRoot(string root, string matchedSeparator)
        {
            if (string.IsNullOrEmpty(root))
            {
                return root ?? string.Empty;
            }

            if (matchedSeparator.IndexOf('/') >= 0)
            {
                return root.Replace('\\', '/');
            }

            var native = root.Replace('/', '\\');
            if (matchedSeparator.Length >= 2)
            {
                return native.Replace("\\", "\\\\");
            }

            return native;
        }

        private static string Sep(string matchedSeparator)
        {
            return matchedSeparator.IndexOf('/') >= 0 ? "/" : "\\";
        }
    }
}
