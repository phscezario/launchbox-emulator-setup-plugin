using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using EmulatorSetup.Core.Configurators;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Tools;
using Xunit;

namespace EmulatorSetup.Tests
{
    public sealed class VendorToolsTests
    {
        private sealed class RecordingProcessRunner : IProcessRunner
        {
            public List<ProcessRequest> Requests { get; } = new List<ProcessRequest>();
            public Queue<ProcessResult> Results { get; } = new Queue<ProcessResult>();
            public ProcessResult DefaultResult { get; set; } = new ProcessResult { Started = true, ExitCode = 0 };

            public ProcessResult Run(ProcessRequest request)
            {
                Requests.Add(request);
                return Results.Count > 0 ? Results.Dequeue() : DefaultResult;
            }
        }

        private static string WriteFile(string path, string content = "x")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, content, new UTF8Encoding(false));
            return path;
        }

        [Fact]
        public void Dependency_catalog_keeps_legacy_order_and_filenames()
        {
            var deps = VendorCatalog.Dependencies;
            Assert.Equal(15, deps.Count);
            Assert.Equal("vcredist2005_x86.exe", deps[0].FileName);
            Assert.Equal("vcredist2015_2017_2019_2022_x86.exe", deps[10].FileName);
            Assert.Equal("vcredist2015_2017_2019_2022_x64.exe", deps[11].FileName);
            Assert.Equal("directx_Jun2010_redist.exe", deps[12].FileName);
            Assert.Equal("dotnet-sdk-3.1.426-win-x64.exe", deps[13].FileName);
            Assert.Equal("dotnet-sdk-6.0.413-win-x64.exe", deps[14].FileName);
        }

        [Fact]
        public void Portal_catalog_marks_epic_as_msi()
        {
            var portals = VendorCatalog.Portals;
            Assert.Equal(9, portals.Count);
            var epic = portals.Single(p => p.Id == "epic");
            Assert.Equal(VendorInstallerKind.Msi, epic.Kind);
            Assert.Equal("EpicInstaller.msi", epic.FileName);
            Assert.All(portals.Where(p => p.Id != "epic"), p => Assert.Equal(VendorInstallerKind.Exe, p.Kind));
        }

        [Fact]
        public void Vendor_service_lists_present_and_missing_files()
        {
            using (var box = new TempLaunchBox())
            {
                WriteFile(Path.Combine(box.Paths.DependenciesDir, "vcredist2005_x86.exe"));
                WriteFile(Path.Combine(box.Paths.PortalsDir, "SteamSetup.exe"));

                var service = new VendorToolsService(box.Paths, new RecordingProcessRunner());
                var deps = service.ListDependencies();
                Assert.Equal(15, deps.Count);
                Assert.True(deps.Single(d => d.Item.Id == "vcredist2005_x86").Exists);
                Assert.False(deps.Single(d => d.Item.Id == "vcredist2005_x64").Exists);

                var portals = service.ListPortals();
                Assert.True(portals.Single(d => d.Item.Id == "steam").Exists);
                Assert.False(portals.Single(d => d.Item.Id == "epic").Exists);
            }
        }

        [Fact]
        public void Vendor_dry_run_never_calls_runner_or_requires_writes()
        {
            using (var box = new TempLaunchBox())
            {
                WriteFile(Path.Combine(box.Paths.DependenciesDir, "vcredist2005_x86.exe"));
                var runner = new RecordingProcessRunner();
                var service = new VendorToolsService(box.Paths, runner);

                var summary = service.InstallDependencies(new[] { "vcredist2005_x86" }, dryRun: true);

                var outcome = Assert.Single(summary.Outcomes);
                Assert.Equal(ToolActionStatus.Planned, outcome.Status);
                Assert.Empty(runner.Requests);

                var missing = service.InstallPortal("steam", dryRun: true);
                Assert.Equal(ToolActionStatus.Missing, Assert.Single(missing.Outcomes).Status);
                Assert.Empty(runner.Requests);
            }
        }

        [Fact]
        public void Vendor_dependencies_install_in_catalog_order_not_selection_order()
        {
            using (var box = new TempLaunchBox())
            {
                var x86 = WriteFile(Path.Combine(box.Paths.DependenciesDir, "vcredist2005_x86.exe"));
                var x64 = WriteFile(Path.Combine(box.Paths.DependenciesDir, "vcredist2005_x64.exe"));
                var runner = new RecordingProcessRunner();
                var service = new VendorToolsService(box.Paths, runner);

                var summary = service.InstallDependencies(new[] { "vcredist2005_x64", "vcredist2005_x86" });

                Assert.Equal(2, summary.Outcomes.Count);
                Assert.Equal("Visual C++ 2005 Redistributable (x86)", summary.Outcomes[0].Item);
                Assert.Equal("Visual C++ 2005 Redistributable (x64)", summary.Outcomes[1].Item);
                Assert.Equal(2, runner.Requests.Count);
                Assert.Equal(x86, runner.Requests[0].FileName);
                Assert.Equal(x64, runner.Requests[1].FileName);
                Assert.True(runner.Requests[0].UseShellExecute);
                Assert.True(runner.Requests[0].WaitForExit);
                Assert.All(summary.Outcomes, o => Assert.Equal(ToolActionStatus.Done, o.Status));
            }
        }

        [Fact]
        public void Vendor_msi_portal_runs_through_msiexec_i()
        {
            using (var box = new TempLaunchBox())
            {
                var msi = WriteFile(Path.Combine(box.Paths.PortalsDir, "EpicInstaller.msi"));
                var runner = new RecordingProcessRunner();
                var service = new VendorToolsService(box.Paths, runner);

                var summary = service.InstallPortal("epic");

                var request = Assert.Single(runner.Requests);
                Assert.Equal("msiexec.exe", request.FileName);
                Assert.Equal("/i \"" + msi + "\"", request.Arguments);
                Assert.Equal(box.Paths.PortalsDir, request.WorkingDirectory);
                Assert.True(request.UseShellExecute);
                var outcome = Assert.Single(summary.Outcomes);
                Assert.Equal(ToolActionStatus.Done, outcome.Status);
                Assert.Equal(msi, outcome.TargetPath);
            }
        }

        [Fact]
        public void Vendor_missing_installer_is_reported_without_running()
        {
            using (var box = new TempLaunchBox())
            {
                var runner = new RecordingProcessRunner();
                var service = new VendorToolsService(box.Paths, runner);

                var summary = service.InstallDependencies(new[] { "vcredist2005_x86" });

                var outcome = Assert.Single(summary.Outcomes);
                Assert.Equal(ToolActionStatus.Missing, outcome.Status);
                Assert.Empty(runner.Requests);
                Assert.True(summary.HasProblems);
            }
        }

        [Fact]
        public void Vendor_process_failure_is_propagated()
        {
            using (var box = new TempLaunchBox())
            {
                WriteFile(Path.Combine(box.Paths.DependenciesDir, "vcredist2005_x86.exe"));
                var runner = new RecordingProcessRunner();
                runner.Results.Enqueue(new ProcessResult { Started = true, ExitCode = 5, ErrorMessage = "failed" });
                var service = new VendorToolsService(box.Paths, runner);

                var summary = service.InstallDependencies(new[] { "vcredist2005_x86" });

                var outcome = Assert.Single(summary.Outcomes);
                Assert.Equal(ToolActionStatus.Failed, outcome.Status);
                Assert.Equal(5, outcome.ExitCode);
                Assert.Equal("failed", outcome.Message);
            }
        }
    }

    public sealed class ModesServiceTests
    {
        private sealed class RecordingShortcutWriter : IStartupShortcutWriter
        {
            public List<ShortcutCall> Calls { get; } = new List<ShortcutCall>();

            public void Create(string linkPath, StartupShortcutRequest shortcut)
            {
                Calls.Add(new ShortcutCall { LinkPath = linkPath, Request = shortcut });
                Directory.CreateDirectory(Path.GetDirectoryName(linkPath));
                File.WriteAllText(linkPath, "shortcut", new UTF8Encoding(false));
            }
        }

        private sealed class ShortcutCall
        {
            public string LinkPath { get; set; }
            public StartupShortcutRequest Request { get; set; }
        }

        private static void WriteText(string path, string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, content, new UTF8Encoding(false));
        }

        private static void WriteModes(TempLaunchBox box)
        {
            var modes = box.Paths.ModesDir;
            WriteText(Path.Combine(modes, "Emulators.xml"), "<default />");
            WriteText(Path.Combine(modes, "Emulators.xml.arcade"), "<arcade />");
            WriteText(Path.Combine(modes, "Emulators.xml.lptswitch"), "<lpt />");
            WriteText(Path.Combine(modes, "ArcadeBaseFile.bat"), "@echo off\r\nstart /d \"%1\\Apps\\XPADDER\\\" Xpadder.exe");
            WriteText(Path.Combine(modes, "LPTSwitchBaseFile.bat"), "@echo off\r\nstart \"\" \"%1\\Apps\\x360ce\\x360ce.exe\" /WindowState=Minimized");
            WriteText(Path.Combine(modes, "Windows MUGEN.xml.arcade"), "<mugen />");
        }

        [Fact]
        public void Reset_emulators_backs_up_original_once_and_skips_identical()
        {
            using (var box = new TempLaunchBox())
            {
                WriteModes(box);
                var data = WriteTextTo(box.Paths.EmulatorsXml, "<old />");
                var service = new ModesService(box.Paths, new RecordingShortcutWriter());

                var first = service.ResetEmulators();
                Assert.Equal(ToolActionStatus.Done, first.Status);
                Assert.Equal("<default />", File.ReadAllText(data));
                Assert.True(File.Exists(first.BackupPath));
                Assert.Equal("<old />", File.ReadAllText(first.BackupPath));

                var second = service.ResetEmulators();
                Assert.Equal(ToolActionStatus.Unchanged, second.Status);
                Assert.Equal("<old />", File.ReadAllText(first.BackupPath));
            }
        }

        private static string WriteTextTo(string path, string content)
        {
            WriteText(path, content);
            return path;
        }

        [Fact]
        public void Modes_dry_run_is_read_only()
        {
            using (var box = new TempLaunchBox())
            {
                WriteModes(box);
                var data = WriteTextTo(box.Paths.EmulatorsXml, "<old />");
                var writer = new RecordingShortcutWriter();
                var service = new ModesService(box.Paths, writer);

                var reset = service.ResetEmulators(dryRun: true);
                Assert.Equal(ToolActionStatus.Planned, reset.Status);
                Assert.Equal("<old />", File.ReadAllText(data));
                Assert.False(Directory.Exists(box.Paths.ModesBackupsDir));

                var arcade = service.ApplyArcadeMode(dryRun: true);
                Assert.Contains(arcade.Outcomes, o => o.Status == ToolActionStatus.Planned);
                Assert.Equal("<old />", File.ReadAllText(data));
                Assert.False(File.Exists(service.ArcadeBootPath));
                Assert.Empty(writer.Calls);
            }
        }

        [Fact]
        public void Arcade_mode_copies_xml_generates_bat_and_creates_shortcut()
        {
            using (var box = new TempLaunchBox())
            {
                WriteModes(box);
                var data = WriteTextTo(box.Paths.EmulatorsXml, "<old />");
                var writer = new RecordingShortcutWriter();
                var service = new ModesService(box.Paths, writer);

                var summary = service.ApplyArcadeMode();

                Assert.False(summary.HasProblems);
                Assert.Equal("<arcade />", File.ReadAllText(data));
                var bat = File.ReadAllText(service.ArcadeBootPath);
                Assert.Contains(box.Root, bat);
                Assert.DoesNotContain("%1", bat);
                var call = Assert.Single(writer.Calls);
                Assert.Equal(Path.Combine(box.Paths.StartupDir, "ArcadeBoot.lnk"), call.LinkPath);
                Assert.Equal(service.ArcadeBootPath, call.Request.TargetPath);
                Assert.Equal(box.Root, call.Request.WorkingDirectory);
            }
        }

        [Fact]
        public void Lpt_switch_mode_generates_bat_and_shortcut()
        {
            using (var box = new TempLaunchBox())
            {
                WriteModes(box);
                var writer = new RecordingShortcutWriter();
                var service = new ModesService(box.Paths, writer);

                var summary = service.ApplyLptSwitchMode();

                Assert.False(summary.HasProblems);
                Assert.Equal("<lpt />", File.ReadAllText(box.Paths.EmulatorsXml));
                Assert.Contains(box.Root, File.ReadAllText(service.LptSwitchBootPath));
                var call = Assert.Single(writer.Calls);
                Assert.Equal("LPTSwitchBoot", call.Request.Name);
                Assert.Equal(service.LptSwitchBootPath, call.Request.TargetPath);
            }
        }

        [Fact]
        public void Gamebox_mode_requires_loader_for_shortcut_but_still_applies_config()
        {
            using (var box = new TempLaunchBox())
            {
                WriteModes(box);
                var writer = new RecordingShortcutWriter();
                var service = new ModesService(box.Paths, writer);

                var withoutLoader = service.ApplyGameboxMode();
                Assert.Equal("<default />", File.ReadAllText(box.Paths.EmulatorsXml));
                Assert.Contains(withoutLoader.Outcomes, o => o.Item.StartsWith("BIGBOX") && o.Status == ToolActionStatus.Missing);
                Assert.Empty(writer.Calls);

                WriteText(service.BigBoxLoaderPath, "exe");
                var withLoader = service.ApplyGameboxMode();
                Assert.False(withLoader.HasProblems);
                var call = Assert.Single(writer.Calls);
                Assert.Equal(Path.Combine(box.Paths.StartupDir, "BIGBOX.lnk"), call.LinkPath);
                Assert.Equal(service.BigBoxLoaderPath, call.Request.TargetPath);
            }
        }

        [Fact]
        public void Platform_xml_copy_backs_up_existing_platform_file()
        {
            using (var box = new TempLaunchBox())
            {
                WriteModes(box);
                var platformFile = Path.Combine(box.Paths.LaunchBoxDir, "Data", "Platforms", "Windows MUGEN.xml");
                WriteText(platformFile, "<old />");
                var option = ModesService.PlatformXmlOptions.Single(o => o.ModeFileName == "Windows MUGEN.xml.arcade");
                var service = new ModesService(box.Paths, new RecordingShortcutWriter());

                var outcome = service.CopyPlatformXml(option);

                Assert.Equal(ToolActionStatus.Done, outcome.Status);
                Assert.Equal("<mugen />", File.ReadAllText(platformFile));
                Assert.True(File.Exists(outcome.BackupPath));
                Assert.Equal("<old />", File.ReadAllText(outcome.BackupPath));
            }
        }
    }

    public sealed class ControllerToolsTests
    {
        private sealed class RecordingProcessRunner : IProcessRunner
        {
            public List<ProcessRequest> Requests { get; } = new List<ProcessRequest>();
            public ProcessResult Result { get; set; } = new ProcessResult { Started = true, ExitCode = 0 };

            public ProcessResult Run(ProcessRequest request)
            {
                Requests.Add(request);
                return Result;
            }
        }

        private sealed class RecordingShortcutWriter : IStartupShortcutWriter
        {
            public List<string> LinkPaths { get; } = new List<string>();
            public List<StartupShortcutRequest> Requests { get; } = new List<StartupShortcutRequest>();

            public void Create(string linkPath, StartupShortcutRequest shortcut)
            {
                LinkPaths.Add(linkPath);
                Requests.Add(shortcut);
                Directory.CreateDirectory(Path.GetDirectoryName(linkPath));
                File.WriteAllText(linkPath, "shortcut", new UTF8Encoding(false));
            }
        }

        private static void WriteText(string path, string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, content, new UTF8Encoding(false));
        }

        [Fact]
        public void Xpadder_compatibility_flag_merges_and_backs_up_registry()
        {
            using (var box = new TempLaunchBox())
            {
                WriteText(Path.Combine(box.Root, "Apps", "XPADDER", "Xpadder.exe"), "exe");
                var registry = new FakeRegistryStore();
                registry.EnsureKey(EmulatorCatalog.AppCompatLayersKey);
                registry.SeedValue(EmulatorCatalog.AppCompatLayersKey, Path.Combine(box.Root, "Apps", "XPADDER", "Xpadder.exe"), "~ HIGHDPIAWARE");
                var service = new ControllerToolsService(box.Paths, new RecordingProcessRunner(), registry, new RecordingShortcutWriter());

                var dryRun = service.ApplyXpadderCompatibility(dryRun: true);
                Assert.Equal(ToolActionStatus.Planned, dryRun.Status);
                Assert.Empty(registry.Writes);
                Assert.Empty(registry.Backups);

                var actual = service.ApplyXpadderCompatibility();
                Assert.Equal(ToolActionStatus.Done, actual.Status);
                var write = Assert.Single(registry.Writes);
                Assert.Equal(EmulatorCatalog.AppCompatLayersKey, write.SubKey);
                Assert.Equal(Path.Combine(box.Root, "Apps", "XPADDER", "Xpadder.exe"), write.Name);
                Assert.Equal("~ HIGHDPIAWARE WIN7RTM", write.StringData);
                Assert.True(File.Exists(actual.BackupPath));

                var repeat = service.ApplyXpadderCompatibility();
                Assert.Equal(ToolActionStatus.Unchanged, repeat.Status);
                Assert.Single(registry.Writes);
            }
        }

        [Fact]
        public void Xpadder_compatibility_requires_executable()
        {
            using (var box = new TempLaunchBox())
            {
                var registry = new FakeRegistryStore();
                var service = new ControllerToolsService(box.Paths, new RecordingProcessRunner(), registry, new RecordingShortcutWriter());

                var outcome = service.ApplyXpadderCompatibility();

                Assert.Equal(ToolActionStatus.Missing, outcome.Status);
                Assert.Empty(registry.Writes);
            }
        }

        [Fact]
        public void X360ce_presets_copy_into_programdata_with_backup_and_dry_run_is_read_only()
        {
            using (var box = new TempLaunchBox())
            {
                WriteText(Path.Combine(box.Paths.ControllersDir, "X360CE", "Settings", "x360ce.PadSettings.xml"), "<new />");
                var destination = Path.Combine(box.Paths.ProgramDataDir, "X360CE", "Settings", "x360ce.PadSettings.xml");
                WriteText(destination, "<old />");
                var service = new ControllerToolsService(box.Paths, new RecordingProcessRunner(), new FakeRegistryStore(), new RecordingShortcutWriter());

                var dryRun = service.CopyX360cePresets(dryRun: true);
                Assert.Equal(ToolActionStatus.Planned, Assert.Single(dryRun).Status);
                Assert.Equal("<old />", File.ReadAllText(destination));

                var actual = service.CopyX360cePresets();
                var outcome = Assert.Single(actual);
                Assert.Equal(ToolActionStatus.Done, outcome.Status);
                Assert.Equal("<new />", File.ReadAllText(destination));
                Assert.True(File.Exists(outcome.BackupPath));
                Assert.Equal("<old />", File.ReadAllText(outcome.BackupPath));

                var repeat = service.CopyX360cePresets();
                Assert.Equal(ToolActionStatus.Unchanged, Assert.Single(repeat).Status);
            }
        }

        [Fact]
        public void X360ce_presets_missing_source_is_reported()
        {
            using (var box = new TempLaunchBox())
            {
                var service = new ControllerToolsService(box.Paths, new RecordingProcessRunner(), new FakeRegistryStore(), new RecordingShortcutWriter());
                var outcome = Assert.Single(service.CopyX360cePresets());
                Assert.Equal(ToolActionStatus.Missing, outcome.Status);
            }
        }

        [Fact]
        public void Controller_launch_uses_shell_and_does_not_wait_for_exit()
        {
            using (var box = new TempLaunchBox())
            {
                WriteText(Path.Combine(box.Root, "Apps", "XPADDER", "Xpadder.exe"), "exe");
                WriteText(Path.Combine(box.Root, "Apps", "x360ce", "x360ce.exe"), "exe");
                var runner = new RecordingProcessRunner();
                var service = new ControllerToolsService(box.Paths, runner, new FakeRegistryStore(), new RecordingShortcutWriter());

                var dryRun = service.LaunchXpadder(dryRun: true);
                Assert.Equal(ToolActionStatus.Planned, dryRun.Status);
                Assert.Empty(runner.Requests);

                Assert.Equal(ToolActionStatus.Done, service.LaunchXpadder().Status);
                Assert.Equal(ToolActionStatus.Done, service.LaunchX360ce().Status);
                Assert.Equal(2, runner.Requests.Count);
                Assert.Equal(service.XpadderExe, runner.Requests[0].FileName);
                Assert.Equal(service.XpadderDir, runner.Requests[0].WorkingDirectory);
                Assert.False(runner.Requests[0].WaitForExit);
                Assert.True(runner.Requests[0].UseShellExecute);
                Assert.Equal(service.X360ceExe, runner.Requests[1].FileName);
            }
        }

        [Fact]
        public void Controller_startup_shortcut_targets_executable_and_backs_up_existing_link()
        {
            using (var box = new TempLaunchBox())
            {
                WriteText(Path.Combine(box.Root, "Apps", "XPADDER", "Xpadder.exe"), "exe");
                var existing = Path.Combine(box.Paths.StartupDir, "XPADDER.lnk");
                WriteText(existing, "old shortcut");
                var writer = new RecordingShortcutWriter();
                var service = new ControllerToolsService(box.Paths, new RecordingProcessRunner(), new FakeRegistryStore(), writer);

                var outcome = service.CreateXpadderStartupShortcut();

                Assert.Equal(ToolActionStatus.Done, outcome.Status);
                var link = Assert.Single(writer.LinkPaths);
                Assert.Equal(existing, link);
                Assert.Equal(service.XpadderExe, Assert.Single(writer.Requests).TargetPath);
                Assert.True(File.Exists(outcome.BackupPath));
                Assert.Equal("old shortcut", File.ReadAllText(outcome.BackupPath));
            }
        }

        [Fact]
        public void Controller_drivers_install_in_legacy_order_and_ppjoy_from_apps()
        {
            using (var box = new TempLaunchBox())
            {
                WriteText(Path.Combine(box.Paths.ControllersDir, "ViGEmBus_1.21.442_x64_x86_arm64.exe"), "x");
                WriteText(Path.Combine(box.Paths.ControllersDir, "HidHide_1.2.128_x64.exe"), "x");
                WriteText(Path.Combine(box.Root, "Apps", "PPJoy", "PPJoySetup-0.8.4.6.exe"), "x");
                var runner = new RecordingProcessRunner();
                var service = new ControllerToolsService(box.Paths, runner, new FakeRegistryStore(), new RecordingShortcutWriter());

                var dryRun = service.InstallControllerDrivers(dryRun: true);
                Assert.Equal(2, dryRun.Outcomes.Count);
                Assert.All(dryRun.Outcomes, o => Assert.Equal(ToolActionStatus.Planned, o.Status));
                Assert.Empty(runner.Requests);

                var summary = service.InstallControllerDrivers();
                Assert.Equal(2, summary.Outcomes.Count);
                Assert.EndsWith("ViGEmBus_1.21.442_x64_x86_arm64.exe", runner.Requests[0].FileName);
                Assert.EndsWith("HidHide_1.2.128_x64.exe", runner.Requests[1].FileName);

                Assert.Equal(ToolActionStatus.Done, service.InstallPpJoy().Status);
                Assert.Equal(service.PpJoyInstaller, runner.Requests[2].FileName);
            }
        }
    }

    public sealed class PinballToolsTests
    {
        private sealed class RecordingProcessRunner : IProcessRunner
        {
            public List<ProcessRequest> Requests { get; } = new List<ProcessRequest>();
            public ProcessResult Result { get; set; } = new ProcessResult { Started = true, ExitCode = 0 };
            public Action<ProcessRequest> OnRun { get; set; }

            public ProcessResult Run(ProcessRequest request)
            {
                Requests.Add(request);
                OnRun?.Invoke(request);
                return Result;
            }
        }

        private sealed class FakeComRegistry : IVPinMameComRegistry
        {
            private readonly Dictionary<string, string> _paths =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            public void Set(string progId, bool is32Bit, string path)
            {
                _paths[Key(progId, is32Bit)] = path;
            }

            public string GetInprocServerPath(string progId, bool is32Bit)
            {
                return _paths.TryGetValue(Key(progId, is32Bit), out var path) ? path : string.Empty;
            }

            private static string Key(string progId, bool is32Bit)
                => (progId ?? string.Empty) + (is32Bit ? "|x86" : "|x64");
        }

        private static void WriteText(string path, string content = "x")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, content, new UTF8Encoding(false));
        }

        private static string Dll64(TempLaunchBox box)
            => Path.Combine(box.Paths.EmulatorsDir, "Pinball", "VPinMAME", "VPinMAME64.dll");

        private static string Dll32(TempLaunchBox box)
            => Path.Combine(box.Paths.EmulatorsDir, "Pinball", "VPinMAME", "VPinMAME.dll");

        private static string Bass64(TempLaunchBox box)
            => Path.Combine(box.Paths.EmulatorsDir, "Pinball", "VPinMAME", "Bass64.dll");

        private static string Bass32(TempLaunchBox box)
            => Path.Combine(box.Paths.EmulatorsDir, "Pinball", "VPinMAME", "Bass.dll");

        private static string ExpectedRegisterArguments(string vpinMameDir, string dllPath, bool is32Bit)
        {
            var root = Environment.GetEnvironmentVariable("SystemRoot");
            if (string.IsNullOrWhiteSpace(root))
            {
                root = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            }

            var regsvr32 = Path.Combine(root, is32Bit ? "SysWOW64" : "System32", "regsvr32.exe");
            return "/d /s /c \"cd /d \"" + vpinMameDir + "\" && \"" + regsvr32 + "\" /s \"" + dllPath + "\"\"";
        }

        private static string AppDataIni(TempLaunchBox box)
            => Path.Combine(box.AppData, "VPinballX", "VPinballX.ini");

        [Fact]
        public void Pinball_status_reports_dlls_com_ini_and_plugins_folder()
        {
            using (var box = new TempLaunchBox())
            {
                WriteText(Dll64(box));
                WriteText(Dll32(box));
                WriteText(Bass64(box));
                WriteText(Bass32(box));
                var ini = AppDataIni(box);
                WriteText(ini,
                    "[Player]\r\n" +
                    "PlayfieldWidth = 1280\r\n" +
                    "[Plugin.PinMAME]\r\n" +
                    "PinMAMEPath = C:\\Pinball\\VPinMAME\r\n");
                var com = new FakeComRegistry();
                com.Set(PinballToolsService.ControllerProgId, false, Dll64(box));
                com.Set(PinballToolsService.ControllerProgId, true, @"D:\Old\VPinMAME.dll");
                var service = new PinballToolsService(box.Paths, new RecordingProcessRunner(), com);

                var status = service.GetStatus();

                Assert.Equal(Dll64(box), status.VPinMame64Dll);
                Assert.True(status.VPinMame64Present);
                Assert.Equal(Dll32(box), status.VPinMame32Dll);
                Assert.True(status.VPinMame32Present);
                Assert.Equal(Bass64(box), status.Bass64Dll);
                Assert.True(status.Bass64Present);
                Assert.Equal(Bass32(box), status.Bass32Dll);
                Assert.True(status.Bass32Present);
                Assert.Equal(PinballRegistrationState.Registered, status.Com64);
                Assert.Equal(Dll64(box), status.Com64Path);
                Assert.Equal(PinballRegistrationState.Stale, status.Com32);
                Assert.Equal(@"D:\Old\VPinMAME.dll", status.Com32Path);
                Assert.False(status.PluginsFolderPresent);
                Assert.Equal(ini, status.IniPath);
                Assert.Equal(@"C:\Pinball\VPinMAME", status.PinMamePathIni);
                Assert.True(status.PinMamePathConfigured);

                WriteText(Path.Combine(service.PluginsDir, "PinMAME", "VPinMAME.vbs"));
                var portable = Path.Combine(service.VisualPinballDir, "VPinballX.ini");
                WriteText(portable, "[Plugin.PinMAME]\r\nPinMAMEPath =\r\n");
                com.Set(PinballToolsService.ControllerProgId, false, string.Empty);
                com.Set(PinballToolsService.ControllerProgId, true, string.Empty);

                var second = service.GetStatus();

                Assert.True(second.PluginsFolderPresent);
                Assert.Equal(portable, second.IniPath);
                Assert.False(second.PinMamePathConfigured);
                Assert.Equal(PinballRegistrationState.Missing, second.Com64);
                Assert.Equal(PinballRegistrationState.Missing, second.Com32);
            }
        }

        [Fact]
        public void Pinball_register_com_runs_elevated_regsvr32_for_64_and_32_bit_dlls()
        {
            using (var box = new TempLaunchBox())
            {
                WriteText(Dll64(box));
                WriteText(Dll32(box));
                WriteText(Bass64(box));
                WriteText(Bass32(box));
                var com = new FakeComRegistry();
                var runner = new RecordingProcessRunner
                {
                    OnRun = request =>
                    {
                        com.Set(PinballToolsService.ControllerProgId, false, Dll64(box));
                        com.Set(PinballToolsService.ControllerProgId, true, Dll32(box));
                    }
                };
                var service = new PinballToolsService(box.Paths, runner, com);

                var summary = service.RegisterCom();

                Assert.False(summary.HasProblems);
                Assert.Equal(2, summary.Outcomes.Count);
                Assert.All(summary.Outcomes, o => Assert.Equal(ToolActionStatus.Done, o.Status));
                Assert.All(summary.Outcomes, o => Assert.Equal("tools.message.comRegistered", o.Message));
                Assert.Equal(2, runner.Requests.Count);

                Assert.EndsWith(
                    Path.Combine("System32", "cmd.exe"),
                    runner.Requests[0].FileName,
                    StringComparison.OrdinalIgnoreCase);
                Assert.Equal(
                    ExpectedRegisterArguments(service.VPinMameDir, Dll64(box), is32Bit: false),
                    runner.Requests[0].Arguments);
                Assert.Contains("cd /d \"" + service.VPinMameDir + "\"", runner.Requests[0].Arguments);
                Assert.Contains("\\System32\\regsvr32.exe\" /s \"" + Dll64(box) + "\"", runner.Requests[0].Arguments);
                Assert.Equal(service.VPinMameDir, runner.Requests[0].WorkingDirectory);
                Assert.Equal("runas", runner.Requests[0].Verb);
                Assert.True(runner.Requests[0].UseShellExecute);
                Assert.True(runner.Requests[0].WaitForExit);

                Assert.EndsWith(
                    Path.Combine("System32", "cmd.exe"),
                    runner.Requests[1].FileName,
                    StringComparison.OrdinalIgnoreCase);
                Assert.Equal(
                    ExpectedRegisterArguments(service.VPinMameDir, Dll32(box), is32Bit: true),
                    runner.Requests[1].Arguments);
                Assert.Contains("\\SysWOW64\\regsvr32.exe\" /s \"" + Dll32(box) + "\"", runner.Requests[1].Arguments);
                Assert.Equal("runas", runner.Requests[1].Verb);
            }
        }

        [Fact]
        public void Pinball_register_com_fails_when_registry_still_points_to_old_path()
        {
            using (var box = new TempLaunchBox())
            {
                WriteText(Dll64(box));
                WriteText(Dll32(box));
                WriteText(Bass64(box));
                WriteText(Bass32(box));
                var com = new FakeComRegistry();
                com.Set(PinballToolsService.ControllerProgId, false, @"D:\Old\VPinMAME64.dll");
                com.Set(PinballToolsService.ControllerProgId, true, @"D:\Old\VPinMAME.dll");
                var runner = new RecordingProcessRunner();
                var service = new PinballToolsService(box.Paths, runner, com);

                var summary = service.RegisterCom();

                Assert.True(summary.HasProblems);
                Assert.Equal(2, summary.Outcomes.Count);
                Assert.All(summary.Outcomes, o => Assert.Equal(ToolActionStatus.Failed, o.Status));
                Assert.All(
                    summary.Outcomes,
                    o => Assert.Equal("tools.message.comRegisterNotApplied", o.Message));
                Assert.Equal(2, runner.Requests.Count);
            }
        }

        [Fact]
        public void Pinball_register_com_dry_run_missing_and_already_registered_never_run_processes()
        {
            using (var box = new TempLaunchBox())
            {
                var runner = new RecordingProcessRunner();
                var com = new FakeComRegistry();
                var service = new PinballToolsService(box.Paths, runner, com);

                var missing = service.RegisterCom();
                Assert.Equal(2, missing.Outcomes.Count);
                Assert.All(missing.Outcomes, o => Assert.Equal(ToolActionStatus.Missing, o.Status));
                Assert.All(missing.Outcomes, o => Assert.Equal("tools.message.vpinmameDllMissing", o.Message));
                Assert.True(missing.HasProblems);
                Assert.Empty(runner.Requests);

                WriteText(Dll64(box));
                WriteText(Dll32(box));
                var missingBass = service.RegisterCom();
                Assert.Equal(2, missingBass.Outcomes.Count);
                Assert.All(missingBass.Outcomes, o => Assert.Equal(ToolActionStatus.Missing, o.Status));
                Assert.All(
                    missingBass.Outcomes,
                    o => Assert.Equal("tools.message.vpinmameDependencyMissing", o.Message));
                Assert.Empty(runner.Requests);

                WriteText(Bass64(box));
                WriteText(Bass32(box));
                var dryRun = service.RegisterCom(dryRun: true);
                Assert.Equal(2, dryRun.Outcomes.Count);
                Assert.All(dryRun.Outcomes, o => Assert.Equal(ToolActionStatus.Planned, o.Status));
                Assert.All(dryRun.Outcomes, o => Assert.Equal("tools.message.wouldRegisterCom", o.Message));
                Assert.Empty(runner.Requests);

                com.Set(PinballToolsService.ControllerProgId, false, Dll64(box));
                com.Set(PinballToolsService.ControllerProgId, true, Dll32(box));
                var registered = service.RegisterCom();
                Assert.Equal(2, registered.Outcomes.Count);
                Assert.All(registered.Outcomes, o => Assert.Equal(ToolActionStatus.Unchanged, o.Status));
                Assert.All(registered.Outcomes, o => Assert.Equal("tools.message.comAlreadyRegistered", o.Message));
                Assert.Empty(runner.Requests);
            }
        }

        [Fact]
        public void Pinball_register_com_propagates_process_failure()
        {
            using (var box = new TempLaunchBox())
            {
                WriteText(Dll64(box));
                WriteText(Dll32(box));
                WriteText(Bass64(box));
                WriteText(Bass32(box));
                var runner = new RecordingProcessRunner
                {
                    Result = new ProcessResult { Started = false, ErrorMessage = "UAC denied" }
                };
                var service = new PinballToolsService(box.Paths, runner, new FakeComRegistry());

                var summary = service.RegisterCom();

                Assert.True(summary.HasProblems);
                Assert.Equal(2, summary.Outcomes.Count);
                Assert.All(summary.Outcomes, o => Assert.Equal(ToolActionStatus.Failed, o.Status));
                Assert.All(summary.Outcomes, o => Assert.Equal("UAC denied", o.Message));
                Assert.Equal(2, runner.Requests.Count);
            }
        }
    }
}
