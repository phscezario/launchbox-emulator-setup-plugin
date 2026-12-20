using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EmulatorSetup.Core.Configurators;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Patching;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Registry;

namespace EmulatorSetup.Core.Tools
{
    /// <summary>
    /// WinForms replacements for the controller/joystick helper scripts:
    /// XPadder compatibility/autostart, X360CE presets/launch/autostart,
    /// HidHide + ViGEmBus driver installers and PPJoy.
    /// </summary>
    public sealed class ControllerToolsService
    {
        private readonly LaunchBoxPaths _paths;
        private readonly IProcessRunner _runner;
        private readonly IRegistryStore _registry;
        private readonly IStartupShortcutWriter _shortcuts;

        public ControllerToolsService(
            LaunchBoxPaths paths,
            IProcessRunner runner = null,
            IRegistryStore registry = null,
            IStartupShortcutWriter shortcuts = null)
        {
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
            _runner = runner ?? new ShellProcessRunner();
            _registry = registry ?? new WindowsRegistryStore();
            _shortcuts = shortcuts ?? new WScriptShellShortcutWriter();
        }

        public string XpadderDir => Path.Combine(_paths.AppsDir, "XPADDER");
        public string XpadderExe => Path.Combine(XpadderDir, "Xpadder.exe");
        public string X360ceDir => Path.Combine(_paths.AppsDir, "x360ce");
        public string X360ceExe => Path.Combine(X360ceDir, "x360ce.exe");
        public string X360cePresetSourceDir => Path.Combine(_paths.ControllersDir, "X360CE", "Settings");
        public string X360ceProgramDataDir => Path.Combine(_paths.ProgramDataDir, "X360CE", "Settings");
        public string PpJoyInstaller => Path.Combine(_paths.AppsDir, "PPJoy", "PPJoySetup-0.8.4.6.exe");
        public string X360ceBackupDir => Path.Combine(_paths.BackupsDir, "Controllers", "X360CE");

        public bool XpadderExists => File.Exists(XpadderExe);
        public bool X360ceExists => File.Exists(X360ceExe);
        public bool X360cePresetsExist => Directory.Exists(X360cePresetSourceDir) &&
                                          Directory.GetFiles(X360cePresetSourceDir, "*", SearchOption.AllDirectories).Length > 0;
        public bool PpJoyExists => File.Exists(PpJoyInstaller);

        public IReadOnlyList<VendorItemStatus> ListControllerDrivers()
        {
            return VendorCatalog.ControllerDrivers
                .Select(item =>
                {
                    var path = Path.Combine(_paths.ControllersDir, item.FileName);
                    return new VendorItemStatus
                    {
                        Item = item,
                        FilePath = path,
                        Exists = File.Exists(path)
                    };
                })
                .ToList();
        }

        public ToolOutcome ApplyXpadderCompatibility(bool dryRun = false)
        {
            const string key = EmulatorCatalog.AppCompatLayersKey;
            const string flag = EmulatorCatalog.Win7RtmFlag;
            var item = "XPadder compatibility (WIN7RTM)";

            if (!File.Exists(XpadderExe))
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Missing,
                    TargetPath = XpadderExe,
                    Message = "tools.message.executableMissing"
                };
            }

            var existing = _registry.GetValue(key, XpadderExe);
            if (existing.Exists && RegistryApplier.ContainsFlag(existing.StringValue, flag))
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Unchanged,
                    TargetPath = @"HKCU\" + key + "\\" + XpadderExe,
                    Message = "tools.message.alreadyConfigured"
                };
            }

            if (dryRun)
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Planned,
                    TargetPath = @"HKCU\" + key + "\\" + XpadderExe,
                    Message = "tools.message.wouldUpdateRegistry"
                };
            }

            var current = existing.Exists && existing.Kind == RegValueKind.String
                ? (existing.StringValue ?? string.Empty).Trim()
                : string.Empty;
            var newValue = current.Length == 0 ? flag : current + " " + flag;

            string backupPath = null;
            if (_registry.KeyExists(key))
            {
                backupPath = Path.Combine(_paths.BackupsDir, "Controllers", "XpadderAppCompat.reg");
                _registry.BackupKey(key, backupPath);
            }

            _registry.SetValue(new RegistryValuePlan
            {
                SubKey = key,
                Name = XpadderExe,
                Kind = RegValueKind.String,
                StringData = newValue
            });

            return new ToolOutcome
            {
                Item = item,
                Status = ToolActionStatus.Done,
                TargetPath = @"HKCU\" + key + "\\" + XpadderExe,
                BackupPath = backupPath ?? string.Empty,
                Message = "tools.message.registryUpdated"
            };
        }

        public ToolOutcome LaunchXpadder(bool dryRun = false)
        {
            return LaunchExecutable("XPadder", XpadderExe, XpadderDir, dryRun);
        }

        public ToolOutcome CreateXpadderStartupShortcut(bool dryRun = false)
        {
            return CreateShortcut(new StartupShortcutRequest
            {
                Name = "XPADDER",
                TargetPath = XpadderExe,
                WorkingDirectory = XpadderDir,
                Description = "XPadder"
            }, dryRun);
        }

        public IReadOnlyList<ToolOutcome> CopyX360cePresets(bool dryRun = false)
        {
            var outcomes = new List<ToolOutcome>();
            if (!Directory.Exists(X360cePresetSourceDir))
            {
                outcomes.Add(new ToolOutcome
                {
                    Item = "X360CE presets",
                    Status = ToolActionStatus.Missing,
                    TargetPath = X360cePresetSourceDir,
                    Message = "tools.message.presetsMissing"
                });
                return outcomes;
            }

            var files = Directory.GetFiles(X360cePresetSourceDir, "*", SearchOption.AllDirectories);
            if (files.Length == 0)
            {
                outcomes.Add(new ToolOutcome
                {
                    Item = "X360CE presets",
                    Status = ToolActionStatus.Missing,
                    TargetPath = X360cePresetSourceDir,
                    Message = "tools.message.presetsMissing"
                });
                return outcomes;
            }

            foreach (var file in files.OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var relative = file.Substring(X360cePresetSourceDir.Length).TrimStart('\\', '/');
                var destination = Path.Combine(X360ceProgramDataDir, relative);
                var outcome = ToolFileOperations.CopyFileBytes(
                    file,
                    destination,
                    X360ceBackupDir,
                    dryRun,
                    "X360CE preset " + relative.Replace('\\', '/'));
                outcomes.Add(outcome);
            }

            return outcomes;
        }

        public ToolOutcome LaunchX360ce(bool dryRun = false)
        {
            return LaunchExecutable("X360CE", X360ceExe, X360ceDir, dryRun);
        }

        public ToolOutcome CreateX360ceStartupShortcut(bool dryRun = false)
        {
            return CreateShortcut(new StartupShortcutRequest
            {
                Name = "X360CE",
                TargetPath = X360ceExe,
                WorkingDirectory = X360ceDir,
                Description = "X360CE"
            }, dryRun);
        }

        public ToolSummary InstallControllerDrivers(bool dryRun = false)
        {
            var outcomes = VendorCatalog.ControllerDrivers
                .Select(item => VendorToolsService.InstallItemWithRunner(item, _paths.ControllersDir, _runner, dryRun))
                .ToList();
            return outcomes.AsSummary();
        }

        public ToolOutcome InstallPpJoy(bool dryRun = false)
        {
            var item = new VendorItem
            {
                Id = "ppjoy",
                Name = "PPJoy 0.8.4.6",
                FileName = "PPJoySetup-0.8.4.6.exe",
                Kind = VendorInstallerKind.Exe
            };
            return VendorToolsService.InstallItemWithRunner(
                item,
                Path.GetDirectoryName(PpJoyInstaller),
                _runner,
                dryRun);
        }

        private ToolOutcome LaunchExecutable(string item, string executable, string workingDirectory, bool dryRun)
        {
            if (!File.Exists(executable))
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Missing,
                    TargetPath = executable,
                    Message = "tools.message.executableMissing"
                };
            }

            if (dryRun)
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Planned,
                    TargetPath = executable,
                    Message = "tools.message.wouldLaunch"
                };
            }

            var result = _runner.Run(new ProcessRequest
            {
                FileName = executable,
                WorkingDirectory = workingDirectory,
                UseShellExecute = true,
                WaitForExit = false
            });

            if (!result.Succeeded)
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Failed,
                    TargetPath = executable,
                    ExitCode = result.ExitCode,
                    Message = string.IsNullOrWhiteSpace(result.ErrorMessage)
                        ? "tools.message.processFailed"
                        : result.ErrorMessage
                };
            }

            return new ToolOutcome
            {
                Item = item,
                Status = ToolActionStatus.Done,
                TargetPath = executable,
                Message = "tools.message.launched"
            };
        }

        private ToolOutcome CreateShortcut(StartupShortcutRequest request, bool dryRun)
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
