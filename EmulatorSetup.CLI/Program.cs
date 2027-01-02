using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using EmulatorSetup.Core.Configurators;
using EmulatorSetup.Core.Detection;
using EmulatorSetup.Core.Engine;
using EmulatorSetup.Core.Reporting;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Resolution;
using EmulatorSetup.Core.Storage;

namespace EmulatorSetup.CLI
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = new UTF8Encoding(false);
            }
            catch
            {
            }

            try
            {
                return Run(args ?? Array.Empty<string>());
            }
            catch (Exception ex)
            {
                try
                {
                    Console.Error.WriteLine(LocaleManager.Get("message.error", ex.Message));
                }
                catch
                {
                    Console.Error.WriteLine("Error: " + ex.Message);
                }

                return 1;
            }
        }

        private static int Run(string[] args)
        {
            if (args.Length > 0)
            {
                var first = args[0] ?? string.Empty;
                if (string.Equals(first, EmulatorSetup.Core.Updates.UpdateConstants.ApplyUpdateSwitch, StringComparison.OrdinalIgnoreCase))
                {
                    if (args.Length < 4)
                    {
                        Console.Error.WriteLine("Usage: EmulatorSetup.CLI --apply-update <updateDir> <pluginDir> <launchBoxExe>");
                        return 2;
                    }

                    return UpdateApplier.ApplyPluginUpdate(args[1], args[2], args[3]);
                }

                if (string.Equals(first, EmulatorSetup.Core.Updates.UpdateConstants.ReconcileDryRunSwitch, StringComparison.OrdinalIgnoreCase))
                {
                    if (args.Length < 3)
                    {
                        Console.Error.WriteLine("Usage: EmulatorSetup.CLI --reconcile-dry-run <pluginDir> <packageDir> [update-templates]");
                        return 2;
                    }

                    var includeTemplates = args.Length > 3 && string.Equals(args[3], "update-templates", StringComparison.OrdinalIgnoreCase);
                    return UpdateApplier.ReconcileDryRun(args[1], args[2], includeTemplates);
                }
            }

            var command = "help";
            string rootArgument = null;
            string languageArgument = null;
            var dryRun = false;
            var restoreTemplate = false;
            var emulatorKeys = new List<string>();
            var index = 0;

            if (args.Length > 0 && !args[0].StartsWith("-", StringComparison.Ordinal))
            {
                command = args[0].Trim().ToLowerInvariant();
                index = 1;
            }

            for (; index < args.Length; index++)
            {
                var arg = args[index] ?? string.Empty;
                switch (arg.ToLowerInvariant())
                {
                    case "--root":
                        rootArgument = NextValue(args, ref index, "--root");
                        break;
                    case "--lang":
                    case "--language":
                        languageArgument = NextValue(args, ref index, arg);
                        break;
                    case "--emulator":
                        var key = NextValue(args, ref index, "--emulator");
                        if (!string.IsNullOrWhiteSpace(key))
                        {
                            emulatorKeys.Add(key.Trim());
                        }
                        break;
                    case "--dry-run":
                        dryRun = true;
                        break;
                    case "--restore-template":
                        restoreTemplate = true;
                        break;
                    case "-h":
                    case "--help":
                    case "help":
                        command = "help";
                        break;
                }
            }

            var paths = ResolvePaths(rootArgument);
            InitializeLocale(paths, languageArgument);

            if (command == "help")
            {
                Console.WriteLine(LocaleManager.Get("cli.usage"));
                return 0;
            }

            if (paths == null)
            {
                Console.Error.WriteLine(LocaleManager.Get("cli.root_not_found"));
                return 2;
            }

            switch (command)
            {
                case "list":
                    return ListCommand(paths);
                case "detect":
                    return DetectCommand(paths);
                case "repair":
                    return RepairCommand(paths, emulatorKeys, dryRun, restoreTemplate);
                default:
                    Console.Error.WriteLine(LocaleManager.Get("cli.unknown_command", command));
                    Console.Error.WriteLine(LocaleManager.Get("cli.usage"));
                    return 2;
            }
        }

        private static string NextValue(string[] args, ref int index, string option)
        {
            if (index + 1 >= args.Length)
            {
                throw new ArgumentException("Missing value for " + option);
            }

            index++;
            return args[index];
        }

        private static LaunchBoxPaths ResolvePaths(string rootArgument)
        {
            if (!string.IsNullOrWhiteSpace(rootArgument))
            {
                return new LaunchBoxPaths(Path.GetFullPath(rootArgument.Trim().Trim('"')));
            }

            return LaunchBoxPaths.Discover(Directory.GetCurrentDirectory())
                ?? LaunchBoxPaths.DiscoverFromBaseDirectory();
        }

        private static void InitializeLocale(LaunchBoxPaths paths, string languageArgument)
        {
            try
            {
                var language = languageArgument;
                if (string.IsNullOrWhiteSpace(language) && paths != null)
                {
                    language = SettingsStore.Load(paths).Language;
                }

                var folder = paths != null && Directory.Exists(paths.LocalesDir)
                    ? paths.LocalesDir
                    : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Locales");
                LocaleManager.Initialize(folder, LocaleManager.ResolveLanguage(language));
            }
            catch
            {
            }
        }

        private static int ListCommand(LaunchBoxPaths paths)
        {
            var settings = SettingsStore.Load(paths);
            var romm = RommSettingsReader.Read(paths);
            var hint = GamesXmlReader.FindRomRootHint(paths);
            var detections = EmulatorDetector.DetectAll(paths, EmulatorCatalog.All);

            Console.WriteLine(LocaleManager.Get("cli.list.header"));
            foreach (var detection in detections)
            {
                var definition = detection.Definition;
                var name = EmulatorCatalog.GetDisplayName(definition);
                var status = detection.Status == EmulatorStatus.Active && !definition.ManagesConfiguration
                    ? LocaleManager.Get("status.noManagedConfig")
                    : RunReportFormatter.StatusLabel(detection.Status);

                var romRoot = "-";
                var input = "-";
                if (definition.ManagesConfiguration && detection.Status != EmulatorStatus.NotInstalled)
                {
                    var resolution = RomRootResolver.Resolve(settings, definition.Key, romm, paths, hint);
                    romRoot = resolution.Path + " (" + RunReportFormatter.SourceLabel(resolution.SourceKey) + ")";
                    input = RunReportFormatter.InputLabel(EmulatorSettingsResolver.ResolveInputType(settings, definition.Key));
                }

                Console.WriteLine($"{Pad(name, 24)} {Pad(status, 23)} {Pad(input, 9)} {romRoot}");
            }

            return 0;
        }

        private static int DetectCommand(LaunchBoxPaths paths)
        {
            var detections = EmulatorDetector.DetectAll(paths, EmulatorCatalog.All);
            Console.WriteLine(LocaleManager.Get("cli.detect.header"));
            foreach (var detection in detections)
            {
                var definition = detection.Definition;
                var name = EmulatorCatalog.GetDisplayName(definition);
                var status = RunReportFormatter.StatusLabel(detection.Status);
                var exe = string.IsNullOrWhiteSpace(detection.MatchedExecutablePath)
                    ? "-"
                    : detection.MatchedExecutablePath;
                var titles = detection.RegisteredTitles.Count == 0
                    ? "-"
                    : string.Join(" | ", detection.RegisteredTitles);
                Console.WriteLine($"{Pad(name, 30)} {Pad(status, 23)} exe: {exe}");
                Console.WriteLine($"{"", 30} LaunchBox: {titles}");
            }

            return 0;
        }

        private static int RepairCommand(LaunchBoxPaths paths, List<string> emulatorKeys, bool dryRun, bool restoreTemplate)
        {
            foreach (var key in emulatorKeys)
            {
                if (EmulatorCatalog.Find(key) == null)
                {
                    Console.Error.WriteLine(LocaleManager.Get("cli.unknown_emulator", key));
                    return 2;
                }
            }

            var bounds = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
            var options = new RunOptions
            {
                DryRun = dryRun,
                RestoreTemplate = restoreTemplate,
                ScreenWidth = bounds.Width > 0 ? bounds.Width : 1920,
                ScreenHeight = bounds.Height > 0 ? bounds.Height : 1080,
                OnlyEmulators = emulatorKeys.Count > 0 ? emulatorKeys : null
            };

            var runner = new SetupRunner(paths);
            var result = runner.Run(options);
            Console.WriteLine(RunReportFormatter.FormatRun(result));
            return result.ErrorCount > 0 ? 1 : 0;
        }

        private static string Pad(string value, int width)
        {
            value = value ?? string.Empty;
            return value.Length >= width ? value : value.PadRight(width);
        }
    }
}
