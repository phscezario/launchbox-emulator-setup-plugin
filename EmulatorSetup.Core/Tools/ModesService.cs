using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EmulatorSetup.Core.Paths;

namespace EmulatorSetup.Core.Tools
{
    public sealed class PlatformXmlOption
    {
        public string ModeFileName { get; set; }
        public string PlatformName { get; set; }
        public string VariantLabelKey { get; set; }
    }

    /// <summary>
    /// Machine modes migrated from _Config\_gamebox: resets Emulators.xml,
    /// prepares GAMEBOX / ARCADE / LPT Switch startup, generates the boot
    /// scripts from the tracked templates and optionally copies the legacy
    /// Windows platform XML files.
    /// </summary>
    public sealed class ModesService
    {
        public const string EmulatorsXmlFileName = "Emulators.xml";
        public const string EmulatorsArcadeFileName = "Emulators.xml.arcade";
        public const string EmulatorsLptSwitchFileName = "Emulators.xml.lptswitch";
        public const string ArcadeBaseFile = "ArcadeBaseFile.bat";
        public const string ArcadeGeneratedFile = "ArcadeBoot.bat";
        public const string LptSwitchBaseFile = "LPTSwitchBaseFile.bat";
        public const string LptSwitchGeneratedFile = "LPTSwitchBoot.bat";
        public const string BigBoxLoaderName = "_Loader BigBox.exe";

        public static readonly IReadOnlyList<PlatformXmlOption> PlatformXmlOptions = new List<PlatformXmlOption>
        {
            new PlatformXmlOption { ModeFileName = "Windows.xml", PlatformName = "Windows", VariantLabelKey = "tools.modes.xml.windows" },
            new PlatformXmlOption { ModeFileName = "Windows.xml.arcade", PlatformName = "Windows", VariantLabelKey = "tools.modes.xml.windowsArcade" },
            new PlatformXmlOption { ModeFileName = "Windows MUGEN.xml", PlatformName = "Windows MUGEN", VariantLabelKey = "tools.modes.xml.mugen" },
            new PlatformXmlOption { ModeFileName = "Windows MUGEN.xml.arcade", PlatformName = "Windows MUGEN", VariantLabelKey = "tools.modes.xml.mugenArcade" },
            new PlatformXmlOption { ModeFileName = "Windows Rhythm Games.xml", PlatformName = "Windows Rhythm Games", VariantLabelKey = "tools.modes.xml.rhythm" },
            new PlatformXmlOption { ModeFileName = "Windows Rhythm Games.xml.arcade", PlatformName = "Windows Rhythm Games", VariantLabelKey = "tools.modes.xml.rhythmArcade" }
        };

        private readonly LaunchBoxPaths _paths;
        private readonly IStartupShortcutWriter _shortcuts;

        public ModesService(LaunchBoxPaths paths, IStartupShortcutWriter shortcuts = null)
        {
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
            _shortcuts = shortcuts ?? new WScriptShellShortcutWriter();
        }

        private string EmulatorsDataPath => _paths.EmulatorsXml;
        private string ModesBackupDir => _paths.ModesBackupsDir;
        private string PlatformBackupDir => Path.Combine(_paths.BackupsDir, "Modes", "Platforms");
        private string GeneratedBackupDir => Path.Combine(_paths.BackupsDir, "Modes", "Generated");
        public string ArcadeBootPath => Path.Combine(_paths.GeneratedModesDir, ArcadeGeneratedFile);
        public string LptSwitchBootPath => Path.Combine(_paths.GeneratedModesDir, LptSwitchGeneratedFile);
        public string BigBoxLoaderPath => Path.Combine(_paths.InstallRoot, BigBoxLoaderName);

        public ToolOutcome ResetEmulators(bool dryRun = false)
            => CopyEmulatorsXml(EmulatorsXmlFileName, dryRun, "LaunchBox emulators (default)");

        public ToolSummary ApplyGameboxMode(bool dryRun = false)
        {
            var outcomes = new List<ToolOutcome>
            {
                CopyEmulatorsXml(EmulatorsXmlFileName, dryRun, "GAMEBOX Emulators.xml")
            };

            outcomes.Add(CreateStartupShortcut(new StartupShortcutRequest
            {
                Name = "BIGBOX",
                TargetPath = BigBoxLoaderPath,
                WorkingDirectory = _paths.InstallRoot,
                Description = "GAMEBOX BigBox"
            }, dryRun));

            return outcomes.AsSummary();
        }

        public ToolSummary ApplyArcadeMode(bool dryRun = false)
        {
            var outcomes = new List<ToolOutcome>
            {
                CopyEmulatorsXml(EmulatorsArcadeFileName, dryRun, "ARCADE Emulators.xml"),
                GenerateBootScript(ArcadeBaseFile, ArcadeGeneratedFile, dryRun, "ARCADE boot script")
            };

            outcomes.Add(CreateStartupShortcut(new StartupShortcutRequest
            {
                Name = "ArcadeBoot",
                TargetPath = ArcadeBootPath,
                WorkingDirectory = _paths.InstallRoot,
                Description = "ARCADE startup"
            }, dryRun));

            return outcomes.AsSummary();
        }

        public ToolSummary ApplyLptSwitchMode(bool dryRun = false)
        {
            var outcomes = new List<ToolOutcome>
            {
                CopyEmulatorsXml(EmulatorsLptSwitchFileName, dryRun, "LPT Switch Emulators.xml"),
                GenerateBootScript(LptSwitchBaseFile, LptSwitchGeneratedFile, dryRun, "LPT Switch boot script")
            };

            outcomes.Add(CreateStartupShortcut(new StartupShortcutRequest
            {
                Name = "LPTSwitchBoot",
                TargetPath = LptSwitchBootPath,
                WorkingDirectory = _paths.InstallRoot,
                Description = "LPT Switch startup"
            }, dryRun));

            return outcomes.AsSummary();
        }

        public ToolOutcome CopyPlatformXml(PlatformXmlOption option, bool dryRun = false)
        {
            if (option == null)
            {
                throw new ArgumentNullException(nameof(option));
            }

            var source = Path.Combine(_paths.ModesDir, option.ModeFileName);
            var destination = Path.Combine(_paths.LaunchBoxDir, "Data", "Platforms", option.PlatformName + ".xml");
            return ToolFileOperations.CopyFileBytes(
                source,
                destination,
                PlatformBackupDir,
                dryRun,
                option.PlatformName + " platform XML");
        }

        public ToolOutcome GenerateBootScript(string baseFileName, string generatedFileName, bool dryRun = false, string itemName = null)
        {
            var source = Path.Combine(_paths.ModesDir, baseFileName);
            var destination = Path.Combine(_paths.GeneratedModesDir, generatedFileName);
            return ToolFileOperations.CopyTextFile(
                source,
                destination,
                GeneratedBackupDir,
                dryRun,
                itemName ?? generatedFileName,
                content => content.Replace("%1", _paths.InstallRoot));
        }

        private ToolOutcome CopyEmulatorsXml(string modeFileName, bool dryRun, string itemName)
        {
            var source = Path.Combine(_paths.ModesDir, modeFileName);
            return ToolFileOperations.CopyFileBytes(source, EmulatorsDataPath, ModesBackupDir, dryRun, itemName);
        }

        private ToolOutcome CreateStartupShortcut(StartupShortcutRequest request, bool dryRun)
        {
            if (!File.Exists(request.TargetPath))
            {
                return new ToolOutcome
                {
                    Item = request.Name + " startup shortcut",
                    Status = ToolActionStatus.Missing,
                    TargetPath = request.TargetPath,
                    Message = "tools.message.targetMissing"
                };
            }

            var linkPath = Path.Combine(_paths.StartupDir, request.Name + ".lnk");
            if (dryRun)
            {
                return new ToolOutcome
                {
                    Item = request.Name + " startup shortcut",
                    Status = ToolActionStatus.Planned,
                    TargetPath = linkPath,
                    Message = "tools.message.wouldCreateShortcut"
                };
            }

            try
            {
                var backup = File.Exists(linkPath)
                    ? ToolFileOperations.BackupOnce(linkPath, Path.Combine(_paths.BackupsDir, "Shortcuts"))
                    : null;
                _shortcuts.Create(linkPath, request);
                return new ToolOutcome
                {
                    Item = request.Name + " startup shortcut",
                    Status = ToolActionStatus.Done,
                    TargetPath = linkPath,
                    BackupPath = backup ?? string.Empty,
                    Message = "tools.message.shortcutCreated"
                };
            }
            catch (Exception ex)
            {
                return new ToolOutcome
                {
                    Item = request.Name + " startup shortcut",
                    Status = ToolActionStatus.Failed,
                    TargetPath = linkPath,
                    Message = ex.Message
                };
            }
        }
    }
}
