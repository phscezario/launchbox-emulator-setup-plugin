using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace EmulatorSetup.Core.Rendering
{
    public enum RootKind
    {
        Install,
        Rom
    }

    public enum RootStyle
    {
        Native,
        Slash,
        Escaped
    }

    public static class EmulatorInputTypes
    {
        public const string Gamepad = "gamepad";
        public const string Arcade = "arcade";

        public static string Normalize(string value)
        {
            if (!string.IsNullOrWhiteSpace(value) &&
                value.Trim().Equals(Arcade, System.StringComparison.OrdinalIgnoreCase))
            {
                return Arcade;
            }

            return Gamepad;
        }

        public static bool IsValid(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            var trimmed = value.Trim();
            return trimmed.Equals(Gamepad, System.StringComparison.OrdinalIgnoreCase)
                || trimmed.Equals(Arcade, System.StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Everything needed to render a template: the two roots, the chosen input
    /// profile and the Visual Pinball resolution.
    /// </summary>
    public sealed class RenderContext
    {
        public const string TokenInstallRoot = "{{InstallRoot}}";
        public const string TokenInstallRootSlash = "{{InstallRootSlash}}";
        public const string TokenInstallRootEscaped = "{{InstallRootEscaped}}";
        public const string TokenRomRoot = "{{RomRoot}}";
        public const string TokenRomRootSlash = "{{RomRootSlash}}";
        public const string TokenRomRootEscaped = "{{RomRootEscaped}}";

        public string InstallRoot { get; set; } = string.Empty;
        public string RomRoot { get; set; } = string.Empty;
        public string InputType { get; set; } = EmulatorInputTypes.Gamepad;
        public int PinballWidth { get; set; }
        public int PinballHeight { get; set; }

        public string Root(RootKind kind) => kind == RootKind.Install ? InstallRoot : RomRoot;

        public string Root(RootKind kind, RootStyle style) => FormatRoot(Root(kind), style);

        public static string FormatRoot(string root, RootStyle style)
        {
            root = (root ?? string.Empty).TrimEnd('\\', '/');
            if (style == RootStyle.Slash)
            {
                return root.Replace('\\', '/');
            }

            var native = root.Replace('/', '\\');
            return style == RootStyle.Escaped ? native.Replace("\\", "\\\\") : native;
        }

        public string Render(string template)
        {
            if (string.IsNullOrEmpty(template))
            {
                return template ?? string.Empty;
            }

            var result = template
                .Replace(TokenInstallRootSlash, FormatRoot(InstallRoot, RootStyle.Slash))
                .Replace(TokenInstallRootEscaped, FormatRoot(InstallRoot, RootStyle.Escaped))
                .Replace(TokenInstallRoot, FormatRoot(InstallRoot, RootStyle.Native))
                .Replace(TokenRomRootSlash, FormatRoot(RomRoot, RootStyle.Slash))
                .Replace(TokenRomRootEscaped, FormatRoot(RomRoot, RootStyle.Escaped))
                .Replace(TokenRomRoot, FormatRoot(RomRoot, RootStyle.Native))
                .Replace("{{PinballWidthHex}}", Hex8(PinballWidth))
                .Replace("{{PinballHeightHex}}", Hex8(PinballHeight))
                .Replace("{{PinballWidth}}", PinballWidth.ToString(CultureInfo.InvariantCulture))
                .Replace("{{PinballHeight}}", PinballHeight.ToString(CultureInfo.InvariantCulture))
                .Replace("{{Project64Line1}}", Project64ControllerLine1)
                .Replace("{{Project64Line2}}", Project64ControllerLine2);

            // {{Platform:Name}} -> platform folder name (kept for template authors).
            result = PlatformTokenRegex.Replace(result, m => Paths.PlatformLayout.GetFolderName(m.Groups[1].Value));

            return result;
        }

        public bool IsArcade => EmulatorInputTypes.Normalize(InputType) == EmulatorInputTypes.Arcade;

        public string Project64ControllerLine1 => IsArcade
            ? "Controller Dll Ver=Project64 input plugin: 3.0.1.5664-2df3434"
            : "Controller Dll=Input\\PJ64_NRage.dll";

        public string Project64ControllerLine2 => IsArcade
            ? string.Empty
            : "Controller Dll Ver=N-Rage For Project64: 3.0.1.5664-2df3434";

        private static readonly Regex PlatformTokenRegex = new Regex(@"\{\{Platform:([^}]+)\}\}", RegexOptions.Compiled);

        private static string Hex8(int value)
        {
            if (value < 0)
            {
                value = 0;
            }

            return value.ToString("x8");
        }
    }
}
