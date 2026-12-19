using System;
using System.IO;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Rendering;

namespace EmulatorSetup.Core.Engine
{
    /// <summary>
    /// Everything a configurator needs while building targets and rendering
    /// templates for one emulator.
    /// </summary>
    public sealed class SetupContext
    {
        public LaunchBoxPaths Paths { get; set; }
        public PluginSettings Settings { get; set; }
        public EmulatorDefinition Definition { get; set; }
        public TemplateStore Templates { get; set; }
        public string RomRoot { get; set; } = string.Empty;
        public string InputType { get; set; } = EmulatorInputTypes.Gamepad;

        /// <summary>Effective Visual Pinball width (never zero: falls back to the primary screen).</summary>
        public int PinballWidth { get; set; }

        /// <summary>Effective Visual Pinball height (never zero: falls back to the primary screen).</summary>
        public int PinballHeight { get; set; }

        public string InstallRoot => Paths?.InstallRoot ?? string.Empty;

        public RenderContext CreateRenderContext() => new RenderContext
        {
            InstallRoot = InstallRoot,
            RomRoot = RomRoot ?? string.Empty,
            InputType = InputSuffix,
            PinballWidth = PinballWidth,
            PinballHeight = PinballHeight
        };

        public string Render(string templateText)
        {
            var renderer = CreateRenderContext();
            return renderer.Render(templateText);
        }

        public string InputSuffix => EmulatorInputTypes.Normalize(InputType) == EmulatorInputTypes.Arcade
            ? EmulatorInputTypes.Arcade
            : EmulatorInputTypes.Gamepad;

        public bool InputIsArcade => InputSuffix == EmulatorInputTypes.Arcade;

        /// <summary>Resolves a path relative to the LaunchBox install root.</summary>
        public string ResolveTarget(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                return InstallRoot;
            }

            var normalized = relativePath
                .Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar)
                .TrimStart(Path.DirectorySeparatorChar);

            return Path.GetFullPath(Path.Combine(InstallRoot, normalized));
        }

        public string EmulatorDir => Path.Combine(InstallRoot, LaunchBoxPaths.EmulatorsFolderName);

        /// <summary>Combines a path below %APPDATA%.</summary>
        public string AppData(params string[] parts) => CombineUnder(Paths.AppDataDir, parts);

        /// <summary>Combines a path below %LOCALAPPDATA%.</summary>
        public string LocalAppData(params string[] parts) => CombineUnder(Paths.LocalAppDataDir, parts);

        /// <summary>Combines a path below the user's Documents folder.</summary>
        public string Documents(params string[] parts) => CombineUnder(Paths.DocumentsDir, parts);

        private static string CombineUnder(string root, string[] parts)
        {
            var result = root ?? string.Empty;
            if (parts != null)
            {
                foreach (var part in parts)
                {
                    if (!string.IsNullOrEmpty(part))
                    {
                        result = Path.Combine(result, part);
                    }
                }
            }

            return Path.GetFullPath(result);
        }
    }
}
