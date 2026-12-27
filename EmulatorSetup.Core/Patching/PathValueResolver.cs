using System;
using System.Text;
using System.Text.RegularExpressions;
using EmulatorSetup.Core.Engine;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Rendering;

namespace EmulatorSetup.Core.Patching
{
    /// <summary>
    /// Rebase rules for a single managed path value found in an existing config
    /// file or registry value:
    /// <list type="bullet">
    /// <item>Values whose template has no root token are enforced as rendered (scalars).</item>
    /// <item>Empty existing values take the rendered value.</item>
    /// <item>Legacy drive/layout prefixes are rewritten to the current roots.</item>
    /// <item>Values matching the template's literal skeleton (or ending with the
    /// expected tail) are rebased onto the current root, keeping the separator
    /// style the existing value already used.</item>
    /// <item>Anything else is left alone except the generic legacy repair.</item>
    /// </list>
    /// </summary>
    public static class PathValueResolver
    {
        private static readonly Regex RootTokenRegex = new Regex(
            @"\{\{(InstallRoot|RomRoot)(Slash|Escaped)?\}\}", RegexOptions.Compiled);

        public static bool HasRootToken(string rawTemplateValue)
            => !string.IsNullOrEmpty(rawTemplateValue) && RootTokenRegex.IsMatch(rawTemplateValue);

        public static string Resolve(string existingCore, string renderedCore, string rawTemplateValue, SetupContext context)
        {
            existingCore = existingCore ?? string.Empty;
            renderedCore = renderedCore ?? string.Empty;
            rawTemplateValue = rawTemplateValue ?? string.Empty;

            if (!HasRootToken(rawTemplateValue))
            {
                return renderedCore;
            }

            if (existingCore.Length == 0)
            {
                return renderedCore;
            }

            if (string.Equals(existingCore, renderedCore, StringComparison.Ordinal))
            {
                return existingCore;
            }

            var rewritten = PathRewriter.RewriteLegacyPaths(existingCore, context);
            if (string.Equals(rewritten, renderedCore, StringComparison.Ordinal))
            {
                return renderedCore;
            }

            var tokens = RootTokenRegex.Matches(rawTemplateValue);
            var startsWithToken = tokens.Count > 0 && tokens[0].Index == 0;

            if (!(startsWithToken && tokens.Count == 1))
            {
                // Several tokens or a token embedded after a literal prefix:
                // match the literal skeleton against the existing value.
                if (MatchesSkeleton(existingCore, rawTemplateValue) || MatchesSkeleton(rewritten, rawTemplateValue))
                {
                    return renderedCore;
                }
            }

            if (startsWithToken)
            {
                var token = tokens[0];
                var rootKind = token.Groups[1].Value == "RomRoot" ? RootKind.Rom : RootKind.Install;
                var style = ParseStyle(token.Groups[2].Value);
                var rootValue = rootKind == RootKind.Rom
                    ? (context?.RomRoot ?? string.Empty)
                    : (context?.InstallRoot ?? string.Empty);
                var prefix = RenderContext.FormatRoot(rootValue, style);

                if (prefix.Length > 0 && renderedCore.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    var tail = renderedCore.Substring(prefix.Length);
                    if (tail.Length > 0)
                    {
                        var normTail = NormalizeSeparators(tail);
                        var normExisting = NormalizeSeparators(rewritten);
                        if (normTail.Length > 0 &&
                            normExisting.Length > normTail.Length &&
                            normExisting.EndsWith(normTail, StringComparison.OrdinalIgnoreCase))
                        {
                            var existingStyle = DetectStyle(rewritten);
                            var candidate = RenderContext.FormatRoot(rootValue, existingStyle) + ConvertTail(tail, existingStyle);
                            if (!string.Equals(candidate, rewritten, StringComparison.Ordinal))
                            {
                                return candidate;
                            }
                        }
                    }
                }
            }

            return rewritten;
        }

        private static bool MatchesSkeleton(string value, string rawTemplateValue)
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            var pattern = BuildSkeletonPattern(rawTemplateValue);
            try
            {
                return Regex.IsMatch(value, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);
            }
            catch
            {
                return false;
            }
        }

        private static string BuildSkeletonPattern(string rawTemplateValue)
        {
            var sb = new StringBuilder("^");
            var pos = 0;
            var index = 0;
            foreach (Match match in RootTokenRegex.Matches(rawTemplateValue))
            {
                if (match.Index > pos)
                {
                    sb.Append(Regex.Escape(rawTemplateValue.Substring(pos, match.Index - pos)));
                }

                sb.Append("(?<r").Append(index++).Append(">.+?)");
                pos = match.Index + match.Length;
            }

            if (pos < rawTemplateValue.Length)
            {
                sb.Append(Regex.Escape(rawTemplateValue.Substring(pos)));
            }

            sb.Append("$");
            return sb.ToString();
        }

        private static RootStyle ParseStyle(string suffix)
        {
            if (string.Equals(suffix, "Slash", StringComparison.OrdinalIgnoreCase))
            {
                return RootStyle.Slash;
            }

            if (string.Equals(suffix, "Escaped", StringComparison.OrdinalIgnoreCase))
            {
                return RootStyle.Escaped;
            }

            return RootStyle.Native;
        }

        private static RootStyle DetectStyle(string value)
        {
            // A UNC path starts with "\\" but uses single separators; only a
            // doubled separator beyond that (or a quadrupled UNC prefix) means
            // the value uses the escaped .reg style.
            var start = value.StartsWith("\\\\", StringComparison.Ordinal) &&
                        !value.StartsWith("\\\\\\\\", StringComparison.Ordinal)
                ? 2
                : 0;
            if (value.IndexOf("\\\\", start, StringComparison.Ordinal) >= 0)
            {
                return RootStyle.Escaped;
            }

            if (value.IndexOf('/') >= 0)
            {
                return RootStyle.Slash;
            }

            return RootStyle.Native;
        }

        private static string NormalizeSeparators(string value)
        {
            var text = (value ?? string.Empty).Replace("\\\\", "/").Replace('\\', '/');
            while (text.IndexOf("//", StringComparison.Ordinal) >= 0)
            {
                text = text.Replace("//", "/");
            }

            return text;
        }

        private static string ConvertTail(string renderedTail, RootStyle style)
        {
            var normalized = NormalizeSeparators(renderedTail);
            switch (style)
            {
                case RootStyle.Slash: return normalized;
                case RootStyle.Escaped: return normalized.Replace("/", "\\\\");
                default: return normalized.Replace('/', '\\');
            }
        }
    }
}
