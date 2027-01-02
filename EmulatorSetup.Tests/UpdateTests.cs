using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EmulatorSetup.Core.Updates;
using Newtonsoft.Json;
using Xunit;

namespace EmulatorSetup.Tests
{
    public sealed class UpdateVersionTests
    {
        [Theory]
        [InlineData("v1.2.3", 1, 2, 3)]
        [InlineData("1.2.3", 1, 2, 3)]
        [InlineData(" V0.1.1 ", 0, 1, 1)]
        [InlineData("2.0.0.0", 2, 0, 0)]
        public void Parse_accepts_tag_formats_and_normalizes_to_three_parts(string text, int major, int minor, int build)
        {
            var parsed = UpdateVersions.Parse(text);
            Assert.Equal(new Version(major, minor, build), parsed);
            Assert.Equal(3, parsed.ToString().Count(c => c == '.') + 1);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("not-a-version")]
        public void Parse_rejects_invalid_input(string text)
        {
            Assert.Null(UpdateVersions.Parse(text));
        }

        [Fact]
        public void IsNewer_normalizes_four_part_assembly_versions()
        {
            Assert.True(UpdateVersions.IsNewer(new Version(0, 1, 1), new Version(0, 1, 0, 0)));
            Assert.False(UpdateVersions.IsNewer(new Version(0, 1, 0), new Version(0, 1, 0, 0)));
            Assert.False(UpdateVersions.IsNewer(new Version(0, 1, 0), new Version(0, 1, 1, 0)));
            Assert.False(UpdateVersions.IsNewer(null, new Version(1, 0, 0)));
            Assert.False(UpdateVersions.IsNewer(new Version(1, 0, 0), null));
        }

        [Fact]
        public void ToDisplayString_formats_missing_and_present_versions()
        {
            Assert.Equal("?", UpdateVersions.ToDisplayString(null));
            Assert.Equal("0.1.1", UpdateVersions.ToDisplayString(new Version(0, 1, 1, 0)));
        }
    }

    public sealed class GitHubReleaseTests
    {
        [Fact]
        public void Deserializes_release_and_picks_plugin_zip()
        {
            var json = @"{
                ""id"": 42,
                ""tag_name"": ""v0.1.1"",
                ""name"": ""v0.1.1"",
                ""body"": ""notes"",
                ""draft"": false,
                ""prerelease"": false,
                ""assets"": [
                    { ""id"": 1, ""name"": ""launchbox-emulator-setup-plugin-v0.1.1-Setup.exe"", ""browser_download_url"": ""http://example.com/setup.exe"" },
                    { ""id"": 2, ""name"": ""launchbox-emulator-setup-plugin-v0.1.1-symbols.zip"", ""browser_download_url"": ""http://example.com/symbols.zip"" },
                    { ""id"": 3, ""name"": ""launchbox-emulator-setup-plugin-v0.1.1.zip"", ""browser_download_url"": ""http://example.com/plugin.zip"" }
                ]
            }";

            var release = JsonConvert.DeserializeObject<GitHubRelease>(json);

            Assert.Equal("v0.1.1", release.TagName);
            Assert.Equal(new Version(0, 1, 1), release.GetVersion());
            var asset = release.GetZipAsset();
            Assert.NotNull(asset);
            Assert.Equal("launchbox-emulator-setup-plugin-v0.1.1.zip", asset.Name);
            Assert.Equal("http://example.com/plugin.zip", asset.BrowserDownloadUrl);
        }

        [Fact]
        public void GetZipAsset_returns_null_when_only_non_package_assets_exist()
        {
            var release = new GitHubRelease
            {
                Assets = new List<GitHubReleaseAsset>
                {
                    new GitHubReleaseAsset { Name = "plugin-Setup.exe" },
                    new GitHubReleaseAsset { Name = "plugin-symbols.zip" },
                    new GitHubReleaseAsset { Name = "readme.txt" }
                }
            };

            Assert.Null(release.GetZipAsset());
        }
    }

    public sealed class UpdateReconcileTests
    {
        private static readonly string[] Package =
        {
            "EmulatorSetup.Plugin.dll",
            "EmulatorSetup.Core.dll",
            "Images\\ico.png",
            "Locales\\en.json",
            "Templates\\yuzu\\qt-config.ini",
            "Vendor\\README.md",
            "settings.json",
            "Modes\\Emulators.xml"
        };

        [Fact]
        public void ComputeObsoleteFiles_flags_removed_assets()
        {
            var deployed = Package.Concat(new[]
            {
                "Images\\old.png",
                "Locales\\old-lang.json",
                "Legacy\\old.dll"
            });

            var obsolete = UpdateReconcile.ComputeObsoleteFiles(deployed, Package);

            Assert.Equal(3, obsolete.Count);
            Assert.Contains("Images\\old.png", obsolete);
            Assert.Contains("Locales\\old-lang.json", obsolete);
            Assert.Contains("Legacy\\old.dll", obsolete);
        }

        [Fact]
        public void ComputeObsoleteFiles_keeps_runtime_and_user_data()
        {
            var deployed = Package.Concat(new[]
            {
                "settings.json.bak",
                "Logs\\emulator-setup-2026-12-25.log",
                "Backups\\Modes\\Emulators.xml",
                "Backups\\Update_20260101-120000\\Templates\\yuzu\\qt-config.ini",
                "Vendor\\Dependencies\\vcredist.exe",
                "Vendor\\Controllers\\X360CE\\Settings\\preset.ini",
                "Modes\\Generated\\ArcadeBoot.bat",
                "Templates\\custom\\my-template.ini",
                "TemplatePatcher.bak",
                "_backup_20261225\\EmulatorSetup.Plugin.dll",
                "old-file.bak"
            });

            var obsolete = UpdateReconcile.ComputeObsoleteFiles(deployed, Package);

            Assert.Empty(obsolete);
        }

        [Fact]
        public void ComputeObsoleteFiles_is_case_insensitive_and_separator_agnostic()
        {
            var obsolete = UpdateReconcile.ComputeObsoleteFiles(
                new[] { "images/OLD.PNG", "SETTINGS.JSON", "templates/YUZU/QT-CONFIG.INI" },
                new[] { "Images\\ico.png", "Templates\\yuzu\\qt-config.ini" });

            Assert.Single(obsolete);
            Assert.Equal("images\\OLD.PNG", obsolete[0]);
        }

        [Fact]
        public void ComputeObsoleteFiles_handles_empty_inputs()
        {
            Assert.Empty(UpdateReconcile.ComputeObsoleteFiles(null, null));
            Assert.Empty(UpdateReconcile.ComputeObsoleteFiles(Package, Package));
        }

        [Fact]
        public void DecideCopy_never_overwrites_existing_settings_but_seeds_missing()
        {
            Assert.Equal(UpdateCopyAction.Skip, UpdateReconcile.DecideCopy("settings.json", true, false));
            Assert.Equal(UpdateCopyAction.Copy, UpdateReconcile.DecideCopy("settings.json", false, false));
            Assert.Equal(UpdateCopyAction.Skip, UpdateReconcile.DecideCopy("SETTINGS.JSON", true, true));
        }

        [Fact]
        public void DecideCopy_copies_binaries_locales_images_modes_and_vendor_readme()
        {
            Assert.Equal(UpdateCopyAction.Copy, UpdateReconcile.DecideCopy("EmulatorSetup.Plugin.dll", true, false));
            Assert.Equal(UpdateCopyAction.Copy, UpdateReconcile.DecideCopy("Locales\\en.json", true, false));
            Assert.Equal(UpdateCopyAction.Copy, UpdateReconcile.DecideCopy("Images\\ico.png", true, false));
            Assert.Equal(UpdateCopyAction.Copy, UpdateReconcile.DecideCopy("Modes\\Emulators.xml", true, false));
            Assert.Equal(UpdateCopyAction.Copy, UpdateReconcile.DecideCopy("Vendor\\README.md", true, false));
        }

        [Fact]
        public void DecideCopy_never_touches_runtime_folders_or_vendor_contents()
        {
            Assert.Equal(UpdateCopyAction.Skip, UpdateReconcile.DecideCopy("Logs\\x.log", true, true));
            Assert.Equal(UpdateCopyAction.Skip, UpdateReconcile.DecideCopy("Backups\\Modes\\x.xml", false, true));
            Assert.Equal(UpdateCopyAction.Skip, UpdateReconcile.DecideCopy("Modes\\Generated\\ArcadeBoot.bat", false, true));
            Assert.Equal(UpdateCopyAction.Skip, UpdateReconcile.DecideCopy("Vendor\\Dependencies\\x.exe", false, true));
        }

        [Fact]
        public void DecideCopy_preserves_existing_templates_by_default_and_adds_new_ones()
        {
            Assert.Equal(UpdateCopyAction.Skip, UpdateReconcile.DecideCopy("Templates\\yuzu\\qt-config.ini", true, false));
            Assert.Equal(UpdateCopyAction.Copy, UpdateReconcile.DecideCopy("Templates\\yuzu\\qt-config.ini", false, false));
        }

        [Fact]
        public void DecideCopy_overwrites_existing_templates_with_backup_when_user_opts_in()
        {
            Assert.Equal(UpdateCopyAction.CopyAndBackup, UpdateReconcile.DecideCopy("Templates\\yuzu\\qt-config.ini", true, true));
            Assert.Equal(UpdateCopyAction.Copy, UpdateReconcile.DecideCopy("Templates\\yuzu\\qt-config.ini", false, true));
        }

        [Fact]
        public void BackupRelativePath_places_template_backup_under_backups()
        {
            var backup = UpdateReconcile.BackupRelativePath("20260101-120000", "Templates\\yuzu\\qt-config.ini");
            Assert.Equal("Backups\\Update_20260101-120000\\Templates\\yuzu\\qt-config.ini", backup);
        }
    }

    public sealed class PluginUpdateOrchestratorTests
    {
        private sealed class FakePrompts : IUpdatePrompts
        {
            public readonly Queue<bool> ConfirmResults = new Queue<bool>();
            public bool DefaultConfirmResult = true;
            public bool DownloadResult = true;
            public bool? ForceTemplatesChoice;
            public int ConfirmCalls;
            public int DownloadCalls;
            public int InfoCalls;
            public string LastInfo;
            public bool? LastPromptedTemplates;
            public bool LastShowTemplatesOption;

            public bool ConfirmUpdateNow(
                string message,
                string title,
                string nowText,
                string laterText,
                ref bool updateTemplates,
                bool showTemplatesOption)
            {
                ConfirmCalls++;
                LastPromptedTemplates = updateTemplates;
                LastShowTemplatesOption = showTemplatesOption;
                if (ForceTemplatesChoice.HasValue)
                {
                    updateTemplates = ForceTemplatesChoice.Value;
                }

                return ConfirmResults.Count > 0 ? ConfirmResults.Dequeue() : DefaultConfirmResult;
            }

            public void ShowInfo(string message)
            {
                InfoCalls++;
                LastInfo = message;
            }

            public Task<bool> DownloadWithProgressAsync(GitHubReleaseAsset asset, string version)
            {
                DownloadCalls++;
                return Task.FromResult(DownloadResult);
            }
        }

        private static GitHubReleaseAsset ZipAsset()
        {
            return new GitHubReleaseAsset { Name = "plugin.zip", BrowserDownloadUrl = "http://example.com/plugin.zip" };
        }

        private static UpdateCheckResult AvailableResult(bool withZip = true)
        {
            return new UpdateCheckResult
            {
                UpdateAvailable = true,
                CurrentVersion = new Version(1, 0, 0),
                LatestVersion = new Version(1, 1, 0),
                ReleaseNotes = "notes",
                ZipAsset = withZip ? ZipAsset() : null
            };
        }

        private static UpdateCheckResult NoUpdateResult()
        {
            return new UpdateCheckResult
            {
                UpdateAvailable = false,
                CurrentVersion = new Version(1, 1, 0),
                LatestVersion = new Version(1, 1, 0)
            };
        }

        public PluginUpdateOrchestratorTests()
        {
            TestLocale.EnsureInitialized();
        }

        [Fact]
        public void HandlePending_no_pending_returns_continue_without_prompt()
        {
            var prompts = new FakePrompts();
            var orchestrator = new PluginUpdateOrchestrator(prompts, hasPendingUpdate: () => false);

            Assert.Equal(StartupUpdateOutcome.Continue, orchestrator.HandlePendingOnStartup());
            Assert.Equal(0, prompts.ConfirmCalls);
        }

        [Fact]
        public void HandlePending_confirm_yes_applies_update()
        {
            var prompts = new FakePrompts();
            var applied = false;
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                hasPendingUpdate: () => true,
                getPendingVersion: () => "1.1.0",
                getCurrentVersion: () => new Version(1, 0, 0),
                applyPendingUpdate: _ => { applied = true; return true; });

            Assert.Equal(StartupUpdateOutcome.Applying, orchestrator.HandlePendingOnStartup());
            Assert.True(applied);
        }

        [Fact]
        public void HandlePending_confirm_no_skips_apply_and_continues_startup()
        {
            var prompts = new FakePrompts { DefaultConfirmResult = false };
            var applied = false;
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                hasPendingUpdate: () => true,
                getPendingVersion: () => "1.1.0",
                getCurrentVersion: () => new Version(1, 0, 0),
                applyPendingUpdate: _ => { applied = true; return true; });

            Assert.Equal(StartupUpdateOutcome.Continue, orchestrator.HandlePendingOnStartup());
            Assert.False(applied);
        }

        [Fact]
        public void HandlePending_apply_fails_shows_info_and_continues_startup()
        {
            var prompts = new FakePrompts();
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                hasPendingUpdate: () => true,
                getPendingVersion: () => "1.1.0",
                getCurrentVersion: () => new Version(1, 0, 0),
                applyPendingUpdate: _ => false);

            Assert.Equal(StartupUpdateOutcome.Continue, orchestrator.HandlePendingOnStartup());
            Assert.Equal(1, prompts.InfoCalls);
        }

        [Fact]
        public void HandlePending_stale_or_equal_version_cleans_up_without_prompt()
        {
            foreach (var pending in new[] { "2.0.0", "2.0.1" })
            {
                var prompts = new FakePrompts();
                var cleaned = false;
                var orchestrator = new PluginUpdateOrchestrator(
                    prompts,
                    hasPendingUpdate: () => true,
                    getPendingVersion: () => pending,
                    getCurrentVersion: () => new Version(2, 0, 1),
                    cleanupUpdateDir: () => { cleaned = true; });

                Assert.Equal(StartupUpdateOutcome.Continue, orchestrator.HandlePendingOnStartup());
                Assert.True(cleaned);
                Assert.Equal(0, prompts.ConfirmCalls);
                Assert.Equal(0, prompts.InfoCalls);
            }
        }

        [Fact]
        public void HandlePending_newer_pending_prompts_normally()
        {
            var prompts = new FakePrompts { DefaultConfirmResult = false };
            var cleaned = false;
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                hasPendingUpdate: () => true,
                getPendingVersion: () => "2.0.2",
                getCurrentVersion: () => new Version(2, 0, 1),
                cleanupUpdateDir: () => { cleaned = true; });

            Assert.Equal(StartupUpdateOutcome.Continue, orchestrator.HandlePendingOnStartup());
            Assert.False(cleaned);
            Assert.Equal(1, prompts.ConfirmCalls);
        }

        [Fact]
        public void HandlePending_unparseable_version_prompts_normally()
        {
            var prompts = new FakePrompts { DefaultConfirmResult = false };
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                hasPendingUpdate: () => true,
                getPendingVersion: () => "not-a-version",
                getCurrentVersion: () => new Version(2, 0, 1));

            Assert.Equal(StartupUpdateOutcome.Continue, orchestrator.HandlePendingOnStartup());
            Assert.Equal(1, prompts.ConfirmCalls);
        }

        [Fact]
        public void HandlePending_failure_marker_shows_info_and_cleans_without_prompt()
        {
            var prompts = new FakePrompts();
            var cleaned = false;
            var applied = false;
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                hasPendingUpdate: () => true,
                getPendingVersion: () => "2.0.1",
                applyPendingUpdate: _ => { applied = true; return true; },
                cleanupUpdateDir: () => { cleaned = true; },
                hasFailedMarker: () => true);

            Assert.Equal(StartupUpdateOutcome.Continue, orchestrator.HandlePendingOnStartup());
            Assert.True(cleaned);
            Assert.False(applied);
            Assert.Equal(1, prompts.InfoCalls);
            Assert.Equal(0, prompts.ConfirmCalls);
        }

        [Fact]
        public async Task Startup_no_update_available_does_not_prompt()
        {
            var prompts = new FakePrompts();
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                checkForUpdateAsync: () => Task.FromResult(NoUpdateResult()));

            var outcome = await orchestrator.CheckAndPromptOnStartupAsync();

            Assert.Equal(StartupUpdateOutcome.Continue, outcome);
            Assert.Equal(0, prompts.ConfirmCalls);
            Assert.Equal(0, prompts.DownloadCalls);
        }

        [Fact]
        public async Task Startup_check_error_stays_silent()
        {
            var prompts = new FakePrompts();
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                checkForUpdateAsync: () => Task.FromResult(new UpdateCheckResult { Error = "offline" }));

            var outcome = await orchestrator.CheckAndPromptOnStartupAsync();

            Assert.Equal(StartupUpdateOutcome.Continue, outcome);
            Assert.Equal(0, prompts.ConfirmCalls);
            Assert.Equal(0, prompts.InfoCalls);
        }

        [Fact]
        public async Task Startup_update_available_confirm_no_skips_download()
        {
            var prompts = new FakePrompts { DefaultConfirmResult = false };
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                checkForUpdateAsync: () => Task.FromResult(AvailableResult()));

            var outcome = await orchestrator.CheckAndPromptOnStartupAsync();

            Assert.Equal(StartupUpdateOutcome.Continue, outcome);
            Assert.Equal(0, prompts.DownloadCalls);
        }

        [Fact]
        public async Task Startup_download_fails_shows_info_without_apply()
        {
            var prompts = new FakePrompts { DownloadResult = false };
            var applied = false;
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                checkForUpdateAsync: () => Task.FromResult(AvailableResult()),
                applyPendingUpdate: _ => { applied = true; return true; });

            var outcome = await orchestrator.CheckAndPromptOnStartupAsync();

            Assert.Equal(StartupUpdateOutcome.Continue, outcome);
            Assert.False(applied);
            Assert.Equal(1, prompts.InfoCalls);
        }

        [Fact]
        public async Task Startup_full_yes_flow_applies_update_with_template_choice()
        {
            var prompts = new FakePrompts { ForceTemplatesChoice = true };
            var applied = false;
            var passedTemplates = false;
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                checkForUpdateAsync: () => Task.FromResult(AvailableResult()),
                applyPendingUpdate: flag => { applied = true; passedTemplates = flag; return true; },
                getDefaultUpdateTemplates: () => false);

            var outcome = await orchestrator.CheckAndPromptOnStartupAsync();

            Assert.Equal(StartupUpdateOutcome.Applying, outcome);
            Assert.True(applied);
            Assert.True(passedTemplates);
            Assert.Equal(2, prompts.ConfirmCalls);
            Assert.Equal(1, prompts.DownloadCalls);
            Assert.True(prompts.LastPromptedTemplates.HasValue);
        }

        [Fact]
        public async Task Startup_apply_fails_shows_info_and_continues()
        {
            var prompts = new FakePrompts();
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                checkForUpdateAsync: () => Task.FromResult(AvailableResult()),
                applyPendingUpdate: _ => false);

            var outcome = await orchestrator.CheckAndPromptOnStartupAsync();

            Assert.Equal(StartupUpdateOutcome.Continue, outcome);
            Assert.Equal(1, prompts.InfoCalls);
        }

        [Fact]
        public async Task Startup_declining_apply_after_download_keeps_pending()
        {
            var prompts = new FakePrompts();
            prompts.ConfirmResults.Enqueue(true);
            prompts.ConfirmResults.Enqueue(false);
            var applied = false;
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                checkForUpdateAsync: () => Task.FromResult(AvailableResult()),
                applyPendingUpdate: _ => { applied = true; return true; });

            var outcome = await orchestrator.CheckAndPromptOnStartupAsync();

            Assert.Equal(StartupUpdateOutcome.Continue, outcome);
            Assert.False(applied);
            Assert.Equal(1, prompts.DownloadCalls);
        }

        [Fact]
        public async Task Startup_no_zip_asset_stays_silent()
        {
            var prompts = new FakePrompts();
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                checkForUpdateAsync: () => Task.FromResult(AvailableResult(withZip: false)));

            var outcome = await orchestrator.CheckAndPromptOnStartupAsync();

            Assert.Equal(StartupUpdateOutcome.Continue, outcome);
            Assert.Equal(0, prompts.ConfirmCalls);
            Assert.Equal(0, prompts.InfoCalls);
            Assert.Equal(0, prompts.DownloadCalls);
        }

        [Fact]
        public async Task Manual_no_update_shows_current_version_info()
        {
            var prompts = new FakePrompts();
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                checkForUpdateAsync: () => Task.FromResult(NoUpdateResult()));

            await orchestrator.RunManualCheckAsync();

            Assert.Equal(1, prompts.InfoCalls);
            Assert.Equal(0, prompts.DownloadCalls);
        }

        [Fact]
        public async Task Manual_check_error_shows_info()
        {
            var prompts = new FakePrompts();
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                checkForUpdateAsync: () => Task.FromResult(new UpdateCheckResult { Error = "offline" }));

            await orchestrator.RunManualCheckAsync();

            Assert.Equal(1, prompts.InfoCalls);
            Assert.Equal(0, prompts.DownloadCalls);
        }

        [Fact]
        public async Task Manual_no_zip_asset_shows_no_asset_info()
        {
            var prompts = new FakePrompts();
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                checkForUpdateAsync: () => Task.FromResult(AvailableResult(withZip: false)));

            await orchestrator.RunManualCheckAsync();

            Assert.Equal(1, prompts.InfoCalls);
            Assert.Equal(0, prompts.DownloadCalls);
        }

        [Fact]
        public async Task Manual_update_available_runs_same_flow()
        {
            var prompts = new FakePrompts();
            var applied = false;
            var orchestrator = new PluginUpdateOrchestrator(
                prompts,
                checkForUpdateAsync: () => Task.FromResult(AvailableResult()),
                applyPendingUpdate: _ => { applied = true; return true; });

            await orchestrator.RunManualCheckAsync();

            Assert.True(applied);
            Assert.Equal(1, prompts.DownloadCalls);
        }
    }
}
