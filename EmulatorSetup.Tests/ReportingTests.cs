using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EmulatorSetup.Core.Configurators;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Reporting;
using Xunit;

namespace EmulatorSetup.Tests
{
    public sealed class ReportingTests
    {
        private static string LocaleFolder => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Locales");

        private static SetupRunResult SampleResult()
        {
            var result = new SetupRunResult
            {
                Timestamp = new DateTime(2026, 1, 2, 3, 4, 5),
                InstallRoot = @"C:\LaunchBox",
                DryRun = true,
                RommSettingsFound = true,
                RommSettingsPath = @"C:\LaunchBox\LaunchBox\Plugins\RomM LaunchBox Integration\settings.json",
                RommRomsPath = @"D:\Roms"
            };

            var cemu = new EmulatorResult
            {
                Key = "cemu",
                DisplayName = "Cemu (Wii U)",
                Processed = true,
                Status = EmulatorStatus.Active,
                InputType = "gamepad",
                RomRoot = @"D:\Roms\romm\roms",
                RomRootSourceKey = "source.romm"
            };
            cemu.Targets.Add(new TargetResult
            {
                DisplayTarget = @"Emuladores\WiiU\settings.xml",
                Action = TargetAction.Create,
                Detail = "detail.seeded"
            });
            cemu.Targets.Add(new TargetResult
            {
                DisplayTarget = @"Emuladores\WiiU\settings.xml",
                Action = TargetAction.Update,
                Detail = "detail.updatedFields",
                BackupPath = @"C:\LaunchBox\LaunchBox\Plugins\Gamebox Emulator Setup\Backups\cemu\settings.xml.bak",
                Changes = new List<FieldChange>
                {
                    new FieldChange { Location = "GamePaths/Entry", OldValue = "old", NewValue = "new" }
                }
            });
            result.Emulators.Add(cemu);

            result.Emulators.Add(new EmulatorResult
            {
                Key = "citra",
                DisplayName = "Citra (3DS)",
                Processed = false,
                Status = EmulatorStatus.NotInstalled,
                SkipReasonKey = "skip.notInstalled"
            });

            return result;
        }

        [Fact]
        public void FormatRun_localizes_header_targets_changes_backups_count_skips_and_summary()
        {
            LocaleManager.Initialize(LocaleFolder, "en");
            var result = SampleResult();

            var text = RunReportFormatter.FormatRun(result);

            Assert.Contains(
                LocaleManager.Get("report.header", "2026-01-02 03:04:05", LocaleManager.Get("report.mode.dryrun")),
                text);
            Assert.Contains(LocaleManager.Get("report.install_root", @"C:\LaunchBox"), text);
            Assert.Contains(
                LocaleManager.Get("report.romm.found", result.RommSettingsPath, @"D:\Roms"),
                text);
            Assert.Contains(LocaleManager.Get("report.hint", LocaleManager.Get("configure.hint.none")), text);
            Assert.Contains(
                LocaleManager.Get("report.emulator",
                    "Cemu (Wii U)",
                    LocaleManager.Get("input.gamepad"),
                    @"D:\Roms\romm\roms",
                    LocaleManager.Get("source.romm")),
                text);
            Assert.Contains(LocaleManager.Get("action.create"), text);
            Assert.Contains(LocaleManager.Get("detail.seeded"), text);
            Assert.Contains(LocaleManager.Get("detail.updatedFields", 1), text);
            Assert.Contains(LocaleManager.Get("report.change", "GamePaths/Entry", "old", "new"), text);
            Assert.Contains(
                LocaleManager.Get("report.backup", result.Emulators[0].Targets[1].BackupPath),
                text);
            Assert.Contains(
                LocaleManager.Get("report.emulator.skipped", "Citra (3DS)", LocaleManager.Get("skip.notInstalled")),
                text);
            Assert.Contains(LocaleManager.Get("report.summary", 1, 1, 1, 0, 0, 0), text);
            Assert.Contains(LocaleManager.Get("report.mode.dryrun"), text);

            var withoutSkipped = RunReportFormatter.FormatRun(result, includeSkipped: false);
            Assert.DoesNotContain("Citra (3DS)", withoutSkipped);
            Assert.Contains("Cemu (Wii U)", withoutSkipped);
        }

        [Fact]
        public void FormatRun_handles_missing_romm_settings_bad_hint_and_run_error()
        {
            LocaleManager.Initialize(LocaleFolder, "en");
            var result = new SetupRunResult
            {
                Timestamp = new DateTime(2026, 5, 6, 7, 8, 9),
                InstallRoot = @"C:\LaunchBox",
                RommSettingsFound = false,
                RommSettingsPath = @"C:\LaunchBox\settings.json",
                DetectedRomRootHint = @"E:\Detected\romm\roms",
                Error = "boom"
            };

            var text = RunReportFormatter.FormatRun(result);

            Assert.Contains(LocaleManager.Get("report.mode.apply"), text);
            Assert.Contains(LocaleManager.Get("report.romm.missing", result.RommSettingsPath), text);
            Assert.Contains(LocaleManager.Get("report.hint", @"E:\Detected\romm\roms"), text);
            Assert.Contains(LocaleManager.Get("report.error", "boom"), text);
            Assert.Contains(LocaleManager.Get("report.summary", 0, 0, 0, 0, 0, 1), text);
        }

        [Fact]
        public void FormatEmulator_reports_no_targets_and_errors()
        {
            LocaleManager.Initialize(LocaleFolder, "en");
            var emulator = new EmulatorResult
            {
                Key = "cemu",
                DisplayName = "Cemu (Wii U)",
                Processed = true,
                InputType = "arcade",
                RomRoot = @"D:\Roms",
                RomRootSourceKey = "source.global",
                Error = "broken target"
            };

            var text = RunReportFormatter.FormatEmulator(emulator);

            Assert.Contains(LocaleManager.Get("report.no_targets"), text);
            Assert.Contains(LocaleManager.Get("report.error", "broken target"), text);
            Assert.Contains(LocaleManager.Get("input.arcade"), text);
            Assert.Contains(LocaleManager.Get("source.global"), text);

            var skipped = RunReportFormatter.FormatEmulator(new EmulatorResult
            {
                Key = "retroarch",
                DisplayName = "RetroArch",
                Processed = false,
                SkipReasonKey = "skip.noManagedConfig"
            });
            Assert.Contains(
                LocaleManager.Get("report.emulator.skipped", "RetroArch", LocaleManager.Get("skip.noManagedConfig")),
                skipped);
        }

        [Fact]
        public void FormatTarget_truncates_long_change_lists()
        {
            LocaleManager.Initialize(LocaleFolder, "en");
            var target = new TargetResult
            {
                DisplayTarget = "file.ini",
                Action = TargetAction.Update,
                Detail = "detail.updatedFields"
            };
            for (var i = 0; i < 3; i++)
            {
                target.Changes.Add(new FieldChange { Location = "key" + i, OldValue = "a" + i, NewValue = "b" + i });
            }

            var text = RunReportFormatter.FormatTarget(target, maxChanges: 1);

            Assert.Contains("key0", text);
            Assert.DoesNotContain("key1", text);
            Assert.Contains(LocaleManager.Get("report.more_changes", 2), text);
            Assert.Contains(LocaleManager.Get("detail.updatedFields", 3), text);
        }

        [Fact]
        public void Helper_labels_follow_the_active_locale_and_count_placeholders()
        {
            LocaleManager.Initialize(LocaleFolder, "en");
            Assert.Equal(LocaleManager.Get("action.create"), RunReportFormatter.ActionLabel(TargetAction.Create));
            Assert.Equal(LocaleManager.Get("action.update"), RunReportFormatter.ActionLabel(TargetAction.Update));
            Assert.Equal(LocaleManager.Get("action.unchanged"), RunReportFormatter.ActionLabel(TargetAction.Unchanged));
            Assert.Equal(LocaleManager.Get("action.skipped"), RunReportFormatter.ActionLabel(TargetAction.Skipped));
            Assert.Equal(LocaleManager.Get("status.active"), RunReportFormatter.StatusLabel(EmulatorStatus.Active));
            Assert.Equal(LocaleManager.Get("status.presentNotRegistered"), RunReportFormatter.StatusLabel(EmulatorStatus.PresentNotRegistered));
            Assert.Equal(LocaleManager.Get("status.notInstalled"), RunReportFormatter.StatusLabel(EmulatorStatus.NotInstalled));
            Assert.Equal(LocaleManager.Get("input.gamepad"), RunReportFormatter.InputLabel("GAMEPAD"));
            Assert.Equal(LocaleManager.Get("input.arcade"), RunReportFormatter.InputLabel("arcade"));
            Assert.Equal(LocaleManager.Get("input.gamepad"), RunReportFormatter.InputLabel("bogus"));
            Assert.Equal(LocaleManager.Get("source.default"), RunReportFormatter.SourceLabel(string.Empty));
            Assert.Equal(LocaleManager.Get("source.detected"), RunReportFormatter.SourceLabel("source.detected"));
            Assert.Equal(string.Empty, RunReportFormatter.DescribeTargetDetail(null));
            Assert.Equal(
                LocaleManager.Get("detail.unchanged"),
                RunReportFormatter.DescribeTargetDetail(new TargetResult()));

            var target = new TargetResult
            {
                Detail = "detail.registryUpdated",
                Changes = new List<FieldChange> { new FieldChange(), new FieldChange(), new FieldChange() }
            };
            Assert.Equal(LocaleManager.Get("detail.registryUpdated", 3), RunReportFormatter.DescribeTargetDetail(target));
            target.Detail = "detail.patched";
            Assert.Equal(LocaleManager.Get("detail.patched"), RunReportFormatter.DescribeTargetDetail(target));
        }

        [Fact]
        public void Report_labels_are_translated_in_portuguese()
        {
            try
            {
                LocaleManager.Initialize(LocaleFolder, "pt-BR");
                Assert.Equal("Execução 2026-01-02 03:04:05 (simulação — nada foi gravado)",
                    LocaleManager.Get(
                        "report.header",
                        "2026-01-02 03:04:05",
                        LocaleManager.Get("report.mode.dryrun")));
                Assert.Equal("CRIAR", RunReportFormatter.ActionLabel(TargetAction.Create));
                Assert.Equal("Ignorado", "Ignorado");
                var text = RunReportFormatter.FormatRun(SampleResult());
                Assert.Contains("Resumo:", text);
                Assert.Contains("simulação", text);
                Assert.Contains("Cemu (Wii U) [Gamepad]", text);
            }
            finally
            {
                LocaleManager.Initialize(LocaleFolder, "en");
            }
        }
    }

    public sealed class TemplateInventoryTests
    {
        private static string TemplatesRoot => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates");

        [Fact]
        public void Templates_ship_as_editable_files_with_the_expected_inventory()
        {
            Assert.True(Directory.Exists(TemplatesRoot));
            var files = Directory.GetFiles(TemplatesRoot, "*", SearchOption.AllDirectories)
                .Select(f => f.Substring(TemplatesRoot.Length).TrimStart('\\', '/').Replace('\\', '/'))
                .ToList();

            Assert.Equal(407, files.Count);
            var topFolders = files
                .Select(f => f.Split('/')[0])
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var catalogFolders = EmulatorCatalog.All
                .Where(d => !string.IsNullOrWhiteSpace(d.TemplateFolder))
                .Select(d => d.TemplateFolder)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();
            Assert.Equal(catalogFolders, topFolders);
            Assert.Equal(23, topFolders.Count);
        }

        [Fact]
        public void Templates_exclude_caches_keys_logs_and_generated_files()
        {
            var files = Directory.GetFiles(TemplatesRoot, "*", SearchOption.AllDirectories);

            foreach (var file in files)
            {
                var relative = file.Substring(TemplatesRoot.Length).TrimStart('\\', '/').Replace('\\', '/');
                Assert.DoesNotContain("yuzu/keys/", relative, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("sce_pfs-cache", relative, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("/cache/", relative, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("/nand/", relative, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("telemetry_id", relative, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("window_state.ini", relative, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("get-config.bat", relative, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("wrapper.json", relative, StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
