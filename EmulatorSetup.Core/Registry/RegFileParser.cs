using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using EmulatorSetup.Core.Models;

namespace EmulatorSetup.Core.Registry
{
    public interface IRegistryStore
    {
        bool KeyExists(string subKey);
        RegistryValueData GetValue(string subKey, string name);
        void SetValue(RegistryValuePlan value);

        /// <summary>Exports HKCU\subKey to a .reg backup file. Returns true on success.</summary>
        bool BackupKey(string subKey, string filePath);
    }

    /// <summary>
    /// Parses Windows Registry Editor 5.00 files (.reg) as shipped in the
    /// Templates folder. Only HKEY_CURRENT_USER sections are supported.
    /// </summary>
    public static class RegFileParser
    {
        private static readonly Regex SectionRegex = new Regex(@"^\s*\[(?<key>[^\]]+)\]\s*$", RegexOptions.Compiled);
        private static readonly Regex StringRegex = new Regex(@"^\s*(?:""(?<name>(?:[^""\\]|\\.)*)""|(?<def>@))\s*=\s*""(?<data>(?:[^""\\]|\\.)*)""\s*$", RegexOptions.Compiled);
        private static readonly Regex DwordRegex = new Regex(@"^\s*""(?<name>(?:[^""\\]|\\.)*)""\s*=\s*dword:(?<data>[0-9a-fA-F]{1,8})\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex DwordRawRegex = new Regex(@"^\s*""(?<name>(?:[^""\\]|\\.)*)""\s*=\s*dword:(?<data>.+?)\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex HexRegex = new Regex(@"^\s*""(?<name>(?:[^""\\]|\\.)*)""\s*=\s*hex(?:\([0-9a-fA-F]+\))?:(?<data>[0-9a-fA-F,\s]+)\s*$", RegexOptions.Compiled);
        private const string HkcuPrefix = "HKEY_CURRENT_USER\\";

        public static RegistryPlan BuildPlan(string renderedText, string rawTemplateText, string rootSubKey, string backupName, string templatePath)
        {
            var sections = Parse(renderedText);
            var managed = FindManagedRawValues(rawTemplateText);
            foreach (var section in sections)
            {
                foreach (var value in section.Values)
                {
                    if (managed.TryGetValue(Key(section.SubKey, value.Name), out var rawValue))
                    {
                        value.Managed = true;
                        value.RawValueTemplate = rawValue;
                    }
                }
            }

            return new RegistryPlan
            {
                RootSubKey = rootSubKey,
                BackupName = backupName,
                SeedAllWhenRootMissing = true,
                TemplatePath = templatePath,
                Sections = sections
            };
        }

        public static List<RegSectionPlan> Parse(string text)
        {
            var sections = new List<RegSectionPlan>();
            RegSectionPlan current = null;

            foreach (var rawLine in (text ?? string.Empty).Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith(";", StringComparison.Ordinal) ||
                    line.StartsWith("Windows Registry Editor", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var sectionMatch = SectionRegex.Match(line);
                if (sectionMatch.Success)
                {
                    current = null;
                    var key = sectionMatch.Groups["key"].Value.Trim();
                    if (!key.StartsWith(HkcuPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    current = new RegSectionPlan { SubKey = key.Substring(HkcuPrefix.Length).TrimEnd('\\') };
                    sections.Add(current);
                    continue;
                }

                if (current == null)
                {
                    continue;
                }

                var stringMatch = StringRegex.Match(rawLine);
                if (stringMatch.Success)
                {
                    var name = stringMatch.Groups["def"].Success ? string.Empty : Unescape(stringMatch.Groups["name"].Value);
                    current.Values.Add(new RegistryValuePlan
                    {
                        SubKey = current.SubKey,
                        Name = name,
                        Kind = RegValueKind.String,
                        StringData = Unescape(stringMatch.Groups["data"].Value)
                    });
                    continue;
                }

                var dwordMatch = DwordRegex.Match(rawLine);
                if (dwordMatch.Success)
                {
                    var hex = dwordMatch.Groups["data"].Value;
                    var value = Convert.ToUInt32(hex, 16);
                    current.Values.Add(new RegistryValuePlan
                    {
                        SubKey = current.SubKey,
                        Name = Unescape(dwordMatch.Groups["name"].Value),
                        Kind = RegValueKind.Dword,
                        DwordData = unchecked((int)value)
                    });
                    continue;
                }

                var hexMatch = HexRegex.Match(rawLine);
                if (hexMatch.Success)
                {
                    current.Values.Add(new RegistryValuePlan
                    {
                        SubKey = current.SubKey,
                        Name = Unescape(hexMatch.Groups["name"].Value),
                        Kind = RegValueKind.Binary,
                        BinaryData = ParseHexBytes(hexMatch.Groups["data"].Value)
                    });
                }
            }

            return sections;
        }

        /// <summary>
        /// Returns (subkey, name) -> raw value text for every registry value whose
        /// raw template line contains a token. Those are the managed values for an
        /// existing key. Escaped-style root tokens are normalized to the plain
        /// token names because the in-memory registry string uses single backslashes.
        /// </summary>
        private static Dictionary<string, string> FindManagedRawValues(string rawTemplateText)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string currentSubKey = null;
            var lines = (rawTemplateText ?? string.Empty).Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
            foreach (var rawLine in lines)
            {
                var line = rawLine.Trim();
                var sectionMatch = SectionRegex.Match(line);
                if (sectionMatch.Success)
                {
                    var key = sectionMatch.Groups["key"].Value.Trim();
                    currentSubKey = key.StartsWith(HkcuPrefix, StringComparison.OrdinalIgnoreCase)
                        ? key.Substring(HkcuPrefix.Length).TrimEnd('\\')
                        : null;
                    continue;
                }

                if (currentSubKey == null || line.IndexOf("{{", StringComparison.Ordinal) < 0)
                {
                    continue;
                }

                var stringMatch = StringRegex.Match(rawLine);
                if (stringMatch.Success)
                {
                    var name = stringMatch.Groups["def"].Success ? string.Empty : Unescape(stringMatch.Groups["name"].Value);
                    var rawValue = NormalizeRawTemplateValue(Unescape(stringMatch.Groups["data"].Value));
                    result[Key(currentSubKey, name)] = rawValue;
                    continue;
                }

                var dwordMatch = DwordRawRegex.Match(rawLine);
                if (dwordMatch.Success)
                {
                    var name = Unescape(dwordMatch.Groups["name"].Value);
                    result[Key(currentSubKey, name)] = "dword:" + dwordMatch.Groups["data"].Value;
                }
            }

            return result;
        }

        private static string NormalizeRawTemplateValue(string rawValue)
        {
            return (rawValue ?? string.Empty)
                .Replace("{{InstallRootEscaped}}", "{{InstallRoot}}")
                .Replace("{{RomRootEscaped}}", "{{RomRoot}}");
        }

        private static string Key(string subKey, string name) => (subKey ?? string.Empty) + "\u0000" + (name ?? string.Empty);

        private static string Unescape(string value)
        {
            if (value == null || value.IndexOf('\\') < 0)
            {
                return value ?? string.Empty;
            }

            var sb = new StringBuilder(value.Length);
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (c == '\\' && i + 1 < value.Length)
                {
                    var next = value[i + 1];
                    if (next == '\\' || next == '"')
                    {
                        sb.Append(next);
                        i++;
                        continue;
                    }
                }

                sb.Append(c);
            }

            return sb.ToString();
        }

        private static byte[] ParseHexBytes(string data)
        {
            var parts = (data ?? string.Empty).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            var bytes = new List<byte>();
            foreach (var part in parts)
            {
                var token = part.Trim();
                if (token.Length == 0)
                {
                    continue;
                }

                if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    token = token.Substring(2);
                }

                if (byte.TryParse(token, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var b))
                {
                    bytes.Add(b);
                }
            }

            return bytes.ToArray();
        }

        /// <summary>Minimal .reg writer used for tests and diagnostics.</summary>
        public static string Serialize(IEnumerable<RegSectionPlan> sections)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Windows Registry Editor Version 5.00");
            sb.AppendLine();
            foreach (var section in sections)
            {
                sb.AppendLine("[HKEY_CURRENT_USER\\" + section.SubKey + "]");
                foreach (var value in section.Values)
                {
                    var name = Escape(value.Name ?? string.Empty);
                    if (value.Kind == RegValueKind.Dword)
                    {
                        sb.AppendLine($"\"{name}\"=dword:{unchecked((uint)value.DwordData):x8}");
                    }
                    else if (value.Kind == RegValueKind.Binary)
                    {
                        var hex = BitConverter.ToString(value.BinaryData ?? Array.Empty<byte>()).Replace("-", ",").ToLowerInvariant();
                        sb.AppendLine($"\"{name}\"=hex:{hex}");
                    }
                    else
                    {
                        sb.AppendLine($"\"{name}\"=\"{Escape(value.StringData ?? string.Empty)}\"");
                    }
                }

                sb.AppendLine();
            }

            return sb.ToString();
        }

        private static string Escape(string value) => (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
