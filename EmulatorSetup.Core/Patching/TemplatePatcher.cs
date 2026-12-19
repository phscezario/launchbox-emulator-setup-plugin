using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using EmulatorSetup.Core.Engine;
using EmulatorSetup.Core.Models;

namespace EmulatorSetup.Core.Patching
{
    public sealed class PatchOutcome
    {
        public string Text { get; set; } = string.Empty;
        public List<FieldChange> Changes { get; } = new List<FieldChange>();
        public int ManagedFieldCount { get; set; }
        public int InsertedFieldCount { get; set; }
    }

    internal enum LineKind
    {
        Ini,
        Yaml,
        Xml
    }

    internal sealed class TemplateField
    {
        public LineKind Kind;
        public string Section;
        public string XmlPath;
        public string Key;
        public string RawCore;
        public string RenderedCore;
        public string RenderedLineText;
        public string Display;
        public bool IsProject64PluginLine;
    }

    internal sealed class LineLocator
    {
        public int Index;
        public LineKind Kind;
        public string Section;
        public string XmlPath;
        public string Key;
        public int CoreStart;
        public int CoreEnd;
        public string Core;
    }

    internal sealed class SourceLine
    {
        public string Text;
        public string Newline;
    }

    internal sealed class KvParts
    {
        public string Key;
        public int CoreStart;
        public int CoreEnd;
        public char Quote;
        public string Core;
    }

    /// <summary>
    /// Patches an existing config file with the managed fields of a template:
    /// only lines whose template counterpart contains a token are touched,
    /// unrelated keys and formatting are preserved, and missing managed keys
    /// are inserted into their existing INI/TOML section when possible.
    /// </summary>
    public static class TemplatePatcher
    {
        private static readonly Regex XmlPairedRegex = new Regex(
            @"^\s*<(?<tag>[A-Za-z_][A-Za-z0-9_\.\-]*)>(?<val>.*?)</\k<tag>>\s*$", RegexOptions.Compiled);

        private static readonly Regex XmlOpenRegex = new Regex(
            @"^\s*<(?<tag>[A-Za-z_][A-Za-z0-9_\.\-]*)(?:\s[^>]*)?>\s*$", RegexOptions.Compiled);

        private static readonly Regex XmlCloseRegex = new Regex(
            @"^\s*</(?<tag>[A-Za-z_][A-Za-z0-9_\.\-]*)>\s*$", RegexOptions.Compiled);

        private static readonly Regex SectionRegex = new Regex(
            @"^\s*\[(?<name>[^\[\]]+)\]\s*$", RegexOptions.Compiled);

        private static readonly Regex YamlRegex = new Regex(
            @"^(?<lead>\s*)(?<key>[^\s#][^:]*:)(?<gap>[ \t]+)(?<val>.*?)(?<trail>\s*)$", RegexOptions.Compiled);

        public static PatchOutcome Patch(string existingText, string rawTemplate, string renderedTemplate, SetupContext context)
        {
            existingText = existingText ?? string.Empty;
            rawTemplate = rawTemplate ?? string.Empty;
            renderedTemplate = renderedTemplate ?? string.Empty;

            var outcome = new PatchOutcome();
            var lines = SplitLines(existingText);
            var newline = DetectNewline(existingText);

            var fields = ParseTemplateFields(rawTemplate, renderedTemplate);
            outcome.ManagedFieldCount = fields.Count;

            if (fields.Count == 0)
            {
                outcome.Text = existingText;
                return outcome;
            }

            foreach (var field in fields)
            {
                var locators = ComputeLocators(lines);
                var matches = locators.Where(l => LocatorMatches(l, field)).ToList();

                if (matches.Count > 0)
                {
                    // Process from bottom to top so line indices stay valid.
                    matches.Sort((a, b) => b.Index.CompareTo(a.Index));
                    foreach (var locator in matches)
                    {
                        var line = lines[locator.Index].Text;
                        var resolved = PathValueResolver.Resolve(locator.Core, field.RenderedCore, field.RawCore, context);
                        if (string.Equals(resolved, locator.Core, StringComparison.Ordinal))
                        {
                            continue;
                        }

                        var writeValue = field.Kind == LineKind.Xml ? XmlEscape(resolved) : resolved;
                        var updated = line.Substring(0, locator.CoreStart) + writeValue + line.Substring(locator.CoreEnd);
                        if (string.Equals(updated, line, StringComparison.Ordinal))
                        {
                            continue;
                        }

                        lines[locator.Index].Text = updated;
                        outcome.Changes.Add(new FieldChange
                        {
                            Location = field.Display,
                            OldValue = locator.Core,
                            NewValue = resolved
                        });
                    }

                    continue;
                }

                // Key missing from the existing file: insert it into the existing
                // INI/TOML section (never for XML/YAML, where placement is structural).
                if (field.Kind == LineKind.Ini && !string.IsNullOrEmpty(field.RenderedLineText))
                {
                    var insertIndex = FindIniInsertIndex(lines, field.Section);
                    if (insertIndex >= 0)
                    {
                        if (insertIndex > 0 && string.IsNullOrEmpty(lines[insertIndex - 1].Newline))
                        {
                            lines[insertIndex - 1].Newline = newline;
                        }

                        lines.Insert(insertIndex, new SourceLine { Text = field.RenderedLineText, Newline = newline });
                        outcome.InsertedFieldCount++;
                        outcome.Changes.Add(new FieldChange
                        {
                            Location = field.Display,
                            OldValue = string.Empty,
                            NewValue = FormatDisplayValue(field.RenderedCore, field.Kind)
                        });
                    }
                }
            }

            // Project64: in arcade mode only the "Controller Dll Ver" line is part
            // of the managed profile; a leftover gamepad "Controller Dll" line is
            // removed so the two controller plugins do not conflict.
            if (rawTemplate.IndexOf("{{Project64Line2}}", StringComparison.Ordinal) >= 0 &&
                context != null && context.InputIsArcade)
            {
                var locators = ComputeLocators(lines);
                var stale = locators
                    .Where(l => l.Kind == LineKind.Ini &&
                                string.Equals(l.Section ?? string.Empty, "Plugin", StringComparison.OrdinalIgnoreCase) &&
                                string.Equals(l.Key, "Controller Dll", StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(l => l.Index)
                    .ToList();
                foreach (var locator in stale)
                {
                    lines.RemoveAt(locator.Index);
                    outcome.Changes.Add(new FieldChange
                    {
                        Location = "[Plugin] Controller Dll",
                        OldValue = locator.Core,
                        NewValue = string.Empty
                    });
                }
            }

            outcome.Text = JoinLines(lines);
            return outcome;
        }

        /// <summary>Parses the managed fields of a template pair. Exposed for tests.</summary>
        internal static List<TemplateField> ParseTemplateFields(string rawTemplate, string renderedTemplate)
        {
            var result = new List<TemplateField>();
            var rawLines = SplitLines(rawTemplate);
            var renderedLines = SplitLines(renderedTemplate);
            var count = Math.Min(rawLines.Count, renderedLines.Count);

            string section = null;
            var xmlStack = new List<string>();

            for (var i = 0; i < count; i++)
            {
                var rawLine = rawLines[i].Text;
                var renderedLine = renderedLines[i].Text;
                var rawTrim = rawLine.Trim().TrimStart('\uFEFF');
                var renderedTrim = renderedLine.Trim().TrimStart('\uFEFF');

                if (rawTrim.Length == 0)
                {
                    continue;
                }

                // Project64 controller plugin placeholders.
                if (rawTrim.StartsWith("{{Project64Line", StringComparison.Ordinal))
                {
                    if (renderedTrim.Length > 0)
                    {
                        var renderedParts = ParseKv(renderedLine);
                        if (renderedParts != null)
                        {
                            result.Add(new TemplateField
                            {
                                Kind = LineKind.Ini,
                                Section = section,
                                Key = renderedParts.Key,
                                RawCore = renderedParts.Core,
                                RenderedCore = renderedParts.Core,
                                RenderedLineText = renderedLine,
                                Display = FormatLocation(section, renderedParts.Key),
                                IsProject64PluginLine = true
                            });
                        }
                    }

                    continue;
                }

                if (rawTrim.StartsWith(";", StringComparison.Ordinal) ||
                    rawTrim.StartsWith("#", StringComparison.Ordinal) ||
                    rawTrim.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                if (rawTrim.StartsWith("[", StringComparison.Ordinal))
                {
                    var sectionMatch = SectionRegex.Match(rawLine);
                    if (sectionMatch.Success)
                    {
                        section = sectionMatch.Groups["name"].Value.Trim();
                    }

                    continue;
                }

                if (rawTrim.StartsWith("<", StringComparison.Ordinal))
                {
                    var paired = XmlPairedRegex.Match(rawLine);
                    if (paired.Success)
                    {
                        var tag = paired.Groups["tag"].Value;
                        var rawValue = paired.Groups["val"].Value;
                        var renderedMatch = XmlPairedRegex.Match(renderedLine);
                        var renderedValue = renderedMatch.Success ? renderedMatch.Groups["val"].Value : rawValue;
                        if (rawLine.IndexOf("{{", StringComparison.Ordinal) >= 0)
                        {
                            var xmlPath = string.Join("/", xmlStack);
                            result.Add(new TemplateField
                            {
                                Kind = LineKind.Xml,
                                XmlPath = xmlPath,
                                Key = tag,
                                RawCore = rawValue,
                                RenderedCore = renderedValue,
                                RenderedLineText = renderedLine,
                                Display = xmlPath.Length > 0 ? xmlPath + "/" + tag : tag
                            });
                        }

                        continue;
                    }

                    var close = XmlCloseRegex.Match(rawLine);
                    if (close.Success)
                    {
                        PopTag(xmlStack, close.Groups["tag"].Value);
                        continue;
                    }

                    if (!rawTrim.EndsWith("/>", StringComparison.Ordinal))
                    {
                        var open = XmlOpenRegex.Match(rawLine);
                        if (open.Success)
                        {
                            xmlStack.Add(open.Groups["tag"].Value);
                        }
                    }

                    continue;
                }

                if (rawLine.IndexOf('=') >= 0)
                {
                    if (rawLine.IndexOf("{{", StringComparison.Ordinal) < 0)
                    {
                        continue;
                    }

                    var rawParts = ParseKv(rawLine);
                    var renderedParts = ParseKv(renderedLine);
                    if (rawParts == null || renderedParts == null)
                    {
                        continue;
                    }

                    result.Add(new TemplateField
                    {
                        Kind = LineKind.Ini,
                        Section = section,
                        Key = rawParts.Key,
                        RawCore = rawParts.Core,
                        RenderedCore = renderedParts.Core,
                        RenderedLineText = renderedLine,
                        Display = FormatLocation(section, rawParts.Key)
                    });
                    continue;
                }

                if (rawLine.IndexOf("{{", StringComparison.Ordinal) >= 0)
                {
                    var rawYaml = YamlRegex.Match(rawLine);
                    var renderedYaml = YamlRegex.Match(renderedLine);
                    if (rawYaml.Success && renderedYaml.Success)
                    {
                        var key = rawYaml.Groups["key"].Value.Trim();
                        result.Add(new TemplateField
                        {
                            Kind = LineKind.Yaml,
                            Key = key,
                            RawCore = rawYaml.Groups["val"].Value,
                            RenderedCore = renderedYaml.Groups["val"].Value,
                            RenderedLineText = renderedLine,
                            Display = key
                        });
                    }
                }
            }

            return result;
        }

        private static List<LineLocator> ComputeLocators(List<SourceLine> lines)
        {
            var locators = new List<LineLocator>();
            string section = null;
            var xmlStack = new List<string>();

            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i].Text;
                var trimmed = line.Trim().TrimStart('\uFEFF');
                if (trimmed.Length == 0)
                {
                    continue;
                }

                if (trimmed.StartsWith(";", StringComparison.Ordinal) ||
                    trimmed.StartsWith("#", StringComparison.Ordinal) ||
                    trimmed.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                if (trimmed.StartsWith("[", StringComparison.Ordinal))
                {
                    var sectionMatch = SectionRegex.Match(line);
                    if (sectionMatch.Success)
                    {
                        section = sectionMatch.Groups["name"].Value.Trim();
                    }

                    continue;
                }

                if (trimmed.StartsWith("<", StringComparison.Ordinal))
                {
                    var paired = XmlPairedRegex.Match(line);
                    if (paired.Success)
                    {
                        var valueGroup = paired.Groups["val"];
                        locators.Add(new LineLocator
                        {
                            Index = i,
                            Kind = LineKind.Xml,
                            XmlPath = string.Join("/", xmlStack),
                            Key = paired.Groups["tag"].Value,
                            CoreStart = valueGroup.Index,
                            CoreEnd = valueGroup.Index + valueGroup.Length,
                            Core = XmlUnescape(valueGroup.Value)
                        });
                        continue;
                    }

                    var close = XmlCloseRegex.Match(line);
                    if (close.Success)
                    {
                        PopTag(xmlStack, close.Groups["tag"].Value);
                        continue;
                    }

                    if (!trimmed.EndsWith("/>", StringComparison.Ordinal))
                    {
                        var open = XmlOpenRegex.Match(line);
                        if (open.Success)
                        {
                            xmlStack.Add(open.Groups["tag"].Value);
                        }
                    }

                    continue;
                }

                if (line.IndexOf('=') >= 0)
                {
                    var parts = ParseKv(line);
                    if (parts != null)
                    {
                        locators.Add(new LineLocator
                        {
                            Index = i,
                            Kind = LineKind.Ini,
                            Section = section,
                            Key = parts.Key,
                            CoreStart = parts.CoreStart,
                            CoreEnd = parts.CoreEnd,
                            Core = parts.Core
                        });
                    }

                    continue;
                }

                var yaml = YamlRegex.Match(line);
                if (yaml.Success)
                {
                    var valueGroup = yaml.Groups["val"];
                    locators.Add(new LineLocator
                    {
                        Index = i,
                        Kind = LineKind.Yaml,
                        Key = yaml.Groups["key"].Value.Trim(),
                        CoreStart = valueGroup.Index,
                        CoreEnd = valueGroup.Index + valueGroup.Length,
                        Core = valueGroup.Value
                    });
                }
            }

            return locators;
        }

        private static bool LocatorMatches(LineLocator locator, TemplateField field)
        {
            if (locator.Kind != field.Kind)
            {
                return false;
            }

            if (!string.Equals(locator.Key ?? string.Empty, field.Key ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (field.Kind == LineKind.Xml)
            {
                return string.Equals(locator.XmlPath ?? string.Empty, field.XmlPath ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            }

            if (field.Kind == LineKind.Yaml)
            {
                return true;
            }

            return string.Equals(locator.Section ?? string.Empty, field.Section ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        private static int FindIniInsertIndex(List<SourceLine> lines, string section)
        {
            if (section == null)
            {
                for (var i = 0; i < lines.Count; i++)
                {
                    var t = lines[i].Text.Trim();
                    if (SectionRegex.IsMatch(t))
                    {
                        return i;
                    }
                }

                return lines.Count;
            }

            var header = -1;
            for (var i = 0; i < lines.Count; i++)
            {
                var match = SectionRegex.Match(lines[i].Text);
                if (!match.Success)
                {
                    continue;
                }

                if (header < 0)
                {
                    if (string.Equals(match.Groups["name"].Value.Trim(), section, StringComparison.OrdinalIgnoreCase))
                    {
                        header = i;
                    }
                }
                else
                {
                    return TrimBlankBefore(lines, i, header);
                }
            }

            return header < 0 ? -1 : TrimBlankBefore(lines, lines.Count, header);
        }

        private static int TrimBlankBefore(List<SourceLine> lines, int end, int header)
        {
            while (end - 1 > header && string.IsNullOrWhiteSpace(lines[end - 1].Text))
            {
                end--;
            }

            return end;
        }

        private static KvParts ParseKv(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return null;
            }

            var eq = line.IndexOf('=');
            if (eq < 0)
            {
                return null;
            }

            var key = line.Substring(0, eq).Trim().TrimStart('\uFEFF');
            if (key.Length == 0 || key.StartsWith(";", StringComparison.Ordinal) || key.StartsWith("#", StringComparison.Ordinal))
            {
                return null;
            }

            var length = line.Length;
            var i = eq + 1;
            while (i < length && (line[i] == ' ' || line[i] == '\t'))
            {
                i++;
            }

            var valueStart = i;
            var end = length;
            while (end > valueStart && char.IsWhiteSpace(line[end - 1]))
            {
                end--;
            }

            if (valueStart >= end)
            {
                return new KvParts { Key = key, CoreStart = valueStart, CoreEnd = valueStart, Quote = '\0', Core = string.Empty };
            }

            var quote = line[valueStart];
            if (quote == '"' || quote == '\'')
            {
                var close = -1;
                for (var j = valueStart + 1; j < end; j++)
                {
                    var c = line[j];
                    if (quote == '"' && c == '\\' && j + 1 < end)
                    {
                        j++;
                        continue;
                    }

                    if (c == quote)
                    {
                        close = j;
                        break;
                    }
                }

                if (close > valueStart)
                {
                    return new KvParts
                    {
                        Key = key,
                        CoreStart = valueStart + 1,
                        CoreEnd = close,
                        Quote = quote,
                        Core = line.Substring(valueStart + 1, close - valueStart - 1)
                    };
                }
            }

            return new KvParts
            {
                Key = key,
                CoreStart = valueStart,
                CoreEnd = end,
                Quote = '\0',
                Core = line.Substring(valueStart, end - valueStart)
            };
        }

        private static void PopTag(List<string> stack, string tag)
        {
            for (var i = stack.Count - 1; i >= 0; i--)
            {
                if (string.Equals(stack[i], tag, StringComparison.OrdinalIgnoreCase))
                {
                    stack.RemoveRange(i, stack.Count - i);
                    return;
                }
            }
        }

        private static string FormatLocation(string section, string key)
            => string.IsNullOrEmpty(section) ? key : "[" + section + "] " + key;

        private static string FormatDisplayValue(string core, LineKind kind)
            => kind == LineKind.Xml ? XmlEscape(core ?? string.Empty) : (core ?? string.Empty);

        private static string XmlEscape(string value)
        {
            return (value ?? string.Empty)
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;");
        }

        private static string XmlUnescape(string value)
        {
            return (value ?? string.Empty)
                .Replace("&lt;", "<")
                .Replace("&gt;", ">")
                .Replace("&quot;", "\"")
                .Replace("&apos;", "'")
                .Replace("&amp;", "&");
        }

        internal static List<SourceLine> SplitLines(string text)
        {
            var list = new List<SourceLine>();
            if (string.IsNullOrEmpty(text))
            {
                return list;
            }

            var i = 0;
            var start = 0;
            while (i < text.Length)
            {
                var c = text[i];
                if (c == '\r' || c == '\n')
                {
                    var nl = c == '\r' && i + 1 < text.Length && text[i + 1] == '\n'
                        ? "\r\n"
                        : c.ToString();
                    list.Add(new SourceLine { Text = text.Substring(start, i - start), Newline = nl });
                    i += nl.Length;
                    start = i;
                }
                else
                {
                    i++;
                }
            }

            if (start < text.Length)
            {
                list.Add(new SourceLine { Text = text.Substring(start), Newline = string.Empty });
            }

            return list;
        }

        private static string JoinLines(List<SourceLine> lines)
        {
            var sb = new StringBuilder();
            foreach (var line in lines)
            {
                sb.Append(line.Text);
                sb.Append(line.Newline);
            }

            return sb.ToString();
        }

        private static string DetectNewline(string text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                for (var i = 0; i < text.Length; i++)
                {
                    if (text[i] == '\r')
                    {
                        return i + 1 < text.Length && text[i + 1] == '\n' ? "\r\n" : "\r";
                    }

                    if (text[i] == '\n')
                    {
                        return "\n";
                    }
                }
            }

            return "\r\n";
        }
    }
}
