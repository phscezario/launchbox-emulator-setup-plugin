using System;
using System.IO;
using System.Linq;
using System.Text;
using EmulatorSetup.Core.Configurators;
using EmulatorSetup.Core.Engine;
using EmulatorSetup.Core.IO;
using EmulatorSetup.Core.Logging;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Rendering;
using EmulatorSetup.Core.Storage;
using Xunit;

namespace EmulatorSetup.Tests
{
    public sealed class SetupRunnerTests
    {
        private static SetupContext ExpectedContext(
            TempLaunchBox box,
            string romRoot,
            string inputType = EmulatorInputTypes.Gamepad,
            int width = 1600,
            int height = 900)
        {
            return new SetupContext
            {
                Paths = box.Paths,
                Templates = new TemplateStore(box.Paths),
                RomRoot = romRoot,
                InputType = inputType,
                PinballWidth = width,
                PinballHeight = height
            };
        }

        private static string CemuPath(TempLaunchBox box)
            => Path.Combine(box.Root, @"Emuladores\WiiU\settings.xml");

        private static string Rpcs3Path(TempLaunchBox box)
            => Path.Combine(box.Root, @"Emuladores\PS3\config\vfs.yml");

        private static string VitaConfigPath(TempLaunchBox box)
            => Path.Combine(box.Root, @"Emuladores\PSVita\portable\config.yml");

        private static string VitaWrapperPath(TempLaunchBox box)
            => Path.Combine(box.Root, @"Apps\EmulatorExtensions\psvita\wrapper.json");

        private static void InstallActiveCoreSet(TempLaunchBox box)
        {
            box.Exe(@"Emuladores\WiiU\Cemu.exe");
            box.Exe(@"Emuladores\PS3\rpcs3.exe");
            box.Exe(@"Emuladores\PSVita\Vita3K.exe");
            box.Exe(@"Emuladores\RetroArch\retroarch.exe");
            box.Register(
                ("Cemu", @"Emuladores\WiiU\Cemu.exe"),
                ("RPCS3", @"Emuladores\PS3\rpcs3.exe"),
                ("Vita3K", @"Emuladores\PSVita\Vita3K.exe"),
                ("RetroArch", @"Emuladores\RetroArch\retroarch.exe"));
        }

        [Fact]
        public void Dry_run_reports_planned_actions_without_creating_files_logs_or_registry_values()
        {
            using (var box = new TempLaunchBox())
            {
                box.Exe(@"Emuladores\WiiU\Cemu.exe");
                box.Exe(@"Emuladores\PS3\rpcs3.exe");
                box.Exe(@"Emuladores\PSVita\Vita3K.exe");
                box.Exe(@"Emuladores\RetroArch\retroarch.exe");
                box.Exe(@"Emuladores\Switch\yuzu.exe");
                box.Exe(@"Emuladores\Pinball\VPinballX64.exe");
                box.Register(
                    ("Cemu", @"Emuladores\WiiU\Cemu.exe"),
                    ("RPCS3", @"Emuladores\PS3\rpcs3.exe"),
                    ("Vita3K", @"Emuladores\PSVita\Vita3K.exe"),
                    ("RetroArch", @"Emuladores\RetroArch\retroarch.exe"),
                    ("Visual Pinball", @"Emuladores\Pinball\VPinballX64.exe"),
                    ("Dolphin", @"Emuladores\GameCube&Wii\Dolphin.exe"));
                box.WriteRommSettings(@"D:\Roms");

                var settings = new PluginSettings { PinballWidth = 1280, PinballHeight = 720 };
                settings.Normalize();
                var store = new FakeRegistryStore();

                var result = new SetupRunner(box.Paths).Run(settings, new RunOptions
                {
                    DryRun = true,
                    RegistryStore = store,
                    ScreenWidth = 1600,
                    ScreenHeight = 900
                });

                Assert.Equal(string.Empty, result.Error);
                Assert.Equal(0, result.ErrorCount);
                Assert.True(result.DryRun);
                Assert.True(result.RommSettingsFound);
                Assert.Equal(@"D:\Roms", result.RommRomsPath);
                Assert.Equal(EmulatorCatalog.All.Count, result.Emulators.Count);
                Assert.Equal(5, result.CreatedCount);
                Assert.Equal(0, result.UpdatedCount);
                Assert.Equal(0, result.UnchangedCount);

                var cemu = result.Emulators.Single(e => e.Key == "cemu");
                Assert.True(cemu.Processed);
                Assert.Equal(EmulatorStatus.Active, cemu.Status);
                Assert.Equal(@"D:\Roms\romm\roms\WiiU", cemu.RomRoot);
                Assert.Equal("source.romm", cemu.RomRootSourceKey);
                Assert.Equal("gamepad", cemu.InputType);
                Assert.Equal(1280, cemu.PinballWidth);
                Assert.Equal(720, cemu.PinballHeight);
                var cemuTarget = Assert.Single(cemu.Targets);
                Assert.Equal(TargetAction.Create, cemuTarget.Action);
                Assert.Equal("detail.seeded", cemuTarget.Detail);
                Assert.Equal(CemuPath(box), cemuTarget.TargetPath);

                var rpcs3 = result.Emulators.Single(e => e.Key == "rpcs3");
                Assert.Equal("detail.seeded", Assert.Single(rpcs3.Targets).Detail);

                var vita = result.Emulators.Single(e => e.Key == "psvita");
                Assert.Equal(2, vita.Targets.Count);
                Assert.Contains(vita.Targets, t => t.TargetPath == VitaConfigPath(box) && t.Action == TargetAction.Create);
                Assert.Contains(vita.Targets, t => t.TargetPath == VitaWrapperPath(box) && t.Action == TargetAction.Create);

                var pinball = Assert.Single(result.Emulators.Single(e => e.Key == "visualpinball").Targets);
                Assert.True(pinball.IsRegistry);
                Assert.Equal(TargetAction.Create, pinball.Action);
                Assert.Equal("detail.registrySeeded", pinball.Detail);
                Assert.Equal(@"HKCU\SOFTWARE\Visual Pinball\DX9\Player", pinball.TargetPath);

                var retroarch = result.Emulators.Single(e => e.Key == "retroarch");
                Assert.False(retroarch.Processed);
                Assert.Equal("skip.noManagedConfig", retroarch.SkipReasonKey);

                var yuzu = result.Emulators.Single(e => e.Key == "yuzu");
                Assert.False(yuzu.Processed);
                Assert.Equal(EmulatorStatus.PresentNotRegistered, yuzu.Status);
                Assert.Equal("skip.notRegistered", yuzu.SkipReasonKey);

                var dolphin = result.Emulators.Single(e => e.Key == "dolphin");
                Assert.False(dolphin.Processed);
                Assert.Equal(EmulatorStatus.NotInstalled, dolphin.Status);
                Assert.Equal("skip.notInstalled", dolphin.SkipReasonKey);

                Assert.False(File.Exists(CemuPath(box)));
                Assert.False(File.Exists(Rpcs3Path(box)));
                Assert.False(File.Exists(VitaConfigPath(box)));
                Assert.False(File.Exists(VitaWrapperPath(box)));
                Assert.False(Directory.Exists(box.Paths.LogsDir));
                Assert.False(Directory.Exists(box.Paths.PluginDir));
                Assert.False(File.Exists(box.Paths.SettingsFile));
                Assert.Empty(store.Writes);
                Assert.Empty(store.Backups);
                Assert.Empty(store.BackedSubKeys);
            }
        }

        [Fact]
        public void Runner_seeds_missing_files_then_is_idempotent_and_never_touches_existing_seed_only_files()
        {
            using (var box = new TempLaunchBox())
            {
                InstallActiveCoreSet(box);
                box.WriteRommSettings(@"D:\Roms");
                var store = new FakeRegistryStore();
                var options = new RunOptions { RegistryStore = store, ScreenWidth = 1600, ScreenHeight = 900 };
                var settings = new PluginSettings();
                var runner = new SetupRunner(box.Paths);

                var first = runner.Run(settings, options);

                Assert.Equal(string.Empty, first.Error);
                Assert.Equal(0, first.ErrorCount);
                Assert.Equal(4, first.CreatedCount);
                Assert.Equal(0, first.UpdatedCount);
                Assert.Equal(0, first.UnchangedCount);

                var context = ExpectedContext(box, @"D:\Roms\romm\roms");
                var expectedCemu = context.Render(context.Templates.ReadText("cemu/settings.xml"));
                var expectedRpcs3 = context.Render(context.Templates.ReadText("rpcs3/vfs.yml"));
                var expectedVitaConfig = context.Render(context.Templates.ReadText("psvita/config.yml"));

                Assert.Equal(expectedCemu, File.ReadAllText(CemuPath(box), Encoding.UTF8));
                Assert.Equal(expectedRpcs3, File.ReadAllText(Rpcs3Path(box), Encoding.UTF8));
                Assert.Equal(expectedVitaConfig, File.ReadAllText(VitaConfigPath(box), Encoding.UTF8));
                Assert.Equal("{\r\n  \"ScePfsSource\": \"\"\r\n}\r\n", File.ReadAllText(VitaWrapperPath(box), Encoding.UTF8));

                var log = new SetupLog(box.Paths.LogsDir).ReadRecent();
                Assert.Contains("cemu Create", log);
                Assert.Contains("rpcs3 Create", log);
                Assert.Contains("Run finished", log);
                Assert.Empty(Directory.GetFiles(box.Root, "*.bak", SearchOption.AllDirectories));
                Assert.False(File.Exists(box.Paths.SettingsFile));

                // Second run: nothing to create or update.
                var second = runner.Run(new PluginSettings(), options);

                Assert.Equal(0, second.CreatedCount);
                Assert.Equal(0, second.UpdatedCount);
                Assert.Equal(0, second.ErrorCount);
                var cemuTarget = Assert.Single(second.Emulators.Single(e => e.Key == "cemu").Targets);
                Assert.Equal(TargetAction.Unchanged, cemuTarget.Action);
                Assert.Equal("detail.unchanged", cemuTarget.Detail);

                var rpcs3Target = Assert.Single(second.Emulators.Single(e => e.Key == "rpcs3").Targets);
                Assert.Equal(TargetAction.Unchanged, rpcs3Target.Action);
                Assert.Equal("detail.unchanged", rpcs3Target.Detail);

                var vitaTargets = second.Emulators.Single(e => e.Key == "psvita").Targets;
                Assert.Equal(
                    "detail.unchanged",
                    vitaTargets.Single(t => t.TargetPath == VitaConfigPath(box)).Detail);
                var wrapperTarget = vitaTargets.Single(t => t.TargetPath == VitaWrapperPath(box));
                Assert.Equal(TargetAction.Unchanged, wrapperTarget.Action);
                Assert.Equal("detail.seedOnlyExisting", wrapperTarget.Detail);
                Assert.Empty(Directory.GetFiles(box.Root, "*.bak", SearchOption.AllDirectories));

                // A seed-only file that already exists with custom content is left exactly as-is.
                const string custom = "{ \"ScePfsSource\": \"custom-value\" }";
                File.WriteAllText(VitaWrapperPath(box), custom, new UTF8Encoding(false));

                var third = runner.Run(new PluginSettings(), options);

                Assert.Equal(0, third.CreatedCount);
                Assert.Equal(0, third.UpdatedCount);
                var thirdWrapper = third.Emulators.Single(e => e.Key == "psvita").Targets
                    .Single(t => t.TargetPath == VitaWrapperPath(box));
                Assert.Equal(TargetAction.Unchanged, thirdWrapper.Action);
                Assert.Equal("detail.seedOnlyExisting", thirdWrapper.Detail);
                Assert.Equal(custom, File.ReadAllText(VitaWrapperPath(box), Encoding.UTF8));
                Assert.Empty(Directory.GetFiles(box.Root, "*.bak", SearchOption.AllDirectories));
            }
        }

        [Fact]
        public void OnlyEmulators_processes_present_unregistered_ones_and_reports_missing_and_unknown_keys()
        {
            using (var box = new TempLaunchBox())
            {
                box.Exe(@"Emuladores\WiiU\Cemu.exe");
                box.Exe(@"Emuladores\3DS\citra-qt.exe");
                box.Register(
                    ("Cemu", @"Emuladores\WiiU\Cemu.exe"),
                    ("Dolphin", @"Emuladores\GameCube&Wii\Dolphin.exe"));
                box.WriteRommSettings(@"D:\Roms");
                var store = new FakeRegistryStore();

                var result = new SetupRunner(box.Paths).Run(new PluginSettings(), new RunOptions
                {
                    RegistryStore = store,
                    OnlyEmulators = new[] { "CITRA", "dolphin", "not-a-real-emulator" }
                });

                Assert.Equal(3, result.Emulators.Count);
                Assert.DoesNotContain(result.Emulators, e => e.Key == "cemu");

                var citra = result.Emulators.Single(e => e.Key == "citra");
                Assert.True(citra.Processed);
                Assert.Equal(EmulatorStatus.PresentNotRegistered, citra.Status);
                Assert.Equal(@"D:\Roms\romm\roms\3DS", citra.RomRoot);
                var target = Assert.Single(citra.Targets);
                Assert.Equal(TargetAction.Create, target.Action);
                Assert.Equal("detail.seeded", target.Detail);
                Assert.True(File.Exists(Path.Combine(box.AppData, @"Citra\config\qt-config.ini")));

                var dolphin = result.Emulators.Single(e => e.Key == "dolphin");
                Assert.False(dolphin.Processed);
                Assert.Equal("skip.notInstalled", dolphin.SkipReasonKey);

                var unknown = result.Emulators.Single(e => e.Key == "not-a-real-emulator");
                Assert.False(unknown.Processed);
                Assert.Equal(EmulatorStatus.NotInstalled, unknown.Status);
                Assert.Equal("skip.unknown", unknown.SkipReasonKey);
                Assert.Equal(1, result.CreatedCount);
                Assert.Equal(0, result.ErrorCount);
                Assert.False(File.Exists(CemuPath(box)));
                Assert.Empty(store.Writes);
            }
        }

        [Fact]
        public void Mame_template_searches_the_actual_arcade_folders_from_the_RomM_layout()
        {
            using (var box = new TempLaunchBox())
            {
                var context = ExpectedContext(box, @"D:\Roms\romm\roms");
                var rendered = context.Render(context.Templates.ReadText("mame/mame.ini"));

                foreach (var folder in new[]
                {
                    "ArcadeClassics", "ArcadeHacks", "ArcadeMisc", "Cave", "CPS",
                    "NeoGeo", "Naomi", "Atomiswave", "Model2", "STV", "System22"
                })
                {
                    Assert.Contains(@"D:\Roms\romm\roms\" + folder, rendered);
                }

                Assert.DoesNotContain(@"\NeoGeo64", rendered);
                Assert.DoesNotContain(@"\Arcade;", rendered);
            }
        }

        [Fact]
        public void Runner_patches_existing_files_keeps_user_values_and_never_overwrites_the_first_backup()
        {
            using (var box = new TempLaunchBox())
            {
                box.Exe(@"Emuladores\WiiU\Cemu.exe");
                box.Register(("Cemu", @"Emuladores\WiiU\Cemu.exe"));
                box.WriteRommSettings(@"D:\Roms");
                const string stale =
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n" +
                    "<content>\r\n" +
                    "  <language>7</language>\r\n" +
                    "  <mlc_path>D:/Jogos/_GAMEBOX/Emuladores/WiiU/mlc01</mlc_path>\r\n" +
                    "  <GamePaths>\r\n" +
                    "    <Entry>S:\\Jogos\\ROMS\\WiiU</Entry>\r\n" +
                    "  </GamePaths>\r\n" +
                    "</content>\r\n";
                File.WriteAllText(CemuPath(box), stale, new UTF8Encoding(false));
                var originalBytes = File.ReadAllBytes(CemuPath(box));
                var options = new RunOptions { RegistryStore = new FakeRegistryStore() };
                var runner = new SetupRunner(box.Paths);

                var first = runner.Run(new PluginSettings(), options);

                Assert.Equal(0, first.CreatedCount);
                Assert.Equal(1, first.UpdatedCount);
                Assert.Equal(0, first.ErrorCount);
                var firstTarget = Assert.Single(first.Emulators.Single(e => e.Key == "cemu").Targets);
                Assert.Equal(TargetAction.Update, firstTarget.Action);
                Assert.Equal("detail.updatedFields", firstTarget.Detail);
                Assert.Equal(2, firstTarget.Changes.Count);
                Assert.Equal(CemuPath(box) + ".bak", firstTarget.BackupPath);

                var patched = File.ReadAllText(CemuPath(box), Encoding.UTF8);
                Assert.Contains("<language>7</language>", patched);
                Assert.Contains(
                    "<mlc_path>" + box.Root.Replace('\\', '/') + "/Emuladores/WiiU/mlc01</mlc_path>",
                    patched);
                Assert.Contains("<Entry>D:\\Roms\\romm\\roms\\WiiU</Entry>", patched);
                Assert.DoesNotContain("S:\\Jogos", patched);
                Assert.Equal(originalBytes, File.ReadAllBytes(CemuPath(box) + ".bak"));

                // Changing the per-emulator ROM root triggers another update, but the
                // .bak still holds the very first original bytes.
                var settings = new PluginSettings();
                settings.SetOverride("cemu", new EmulatorOverride { RomsPath = @"E:\OtherRoms" });
                var second = runner.Run(settings, options);

                Assert.Equal(1, second.UpdatedCount);
                var secondEmulator = second.Emulators.Single(e => e.Key == "cemu");
                Assert.Equal(@"E:\OtherRoms\WiiU", secondEmulator.RomRoot);
                var secondTarget = Assert.Single(secondEmulator.Targets);
                Assert.Equal(TargetAction.Update, secondTarget.Action);
                Assert.Single(secondTarget.Changes);
                patched = File.ReadAllText(CemuPath(box), Encoding.UTF8);
                Assert.Contains("<Entry>E:\\OtherRoms\\WiiU</Entry>", patched);
                Assert.Contains("<language>7</language>", patched);
                Assert.Equal(originalBytes, File.ReadAllBytes(CemuPath(box) + ".bak"));

                var third = runner.Run(settings, options);

                Assert.Equal(0, third.UpdatedCount);
                var thirdTarget = Assert.Single(third.Emulators.Single(e => e.Key == "cemu").Targets);
                Assert.Equal(TargetAction.Unchanged, thirdTarget.Action);
                Assert.Equal("detail.unchanged", thirdTarget.Detail);
                Assert.Equal(originalBytes, File.ReadAllBytes(CemuPath(box) + ".bak"));
            }
        }

        [Fact]
        public void Runner_preserves_existing_encoding_and_bom_when_patching()
        {
            using (var box = new TempLaunchBox())
            {
                box.Exe(@"Emuladores\WiiU\Cemu.exe");
                box.Exe(@"Emuladores\PS3\rpcs3.exe");
                box.Register(
                    ("Cemu", @"Emuladores\WiiU\Cemu.exe"),
                    ("RPCS3", @"Emuladores\PS3\rpcs3.exe"));
                box.WriteRommSettings(@"D:\Roms");

                var context = ExpectedContext(box, @"D:\Roms\romm\roms");
                var renderedRpcs3 = context.Render(context.Templates.ReadText("rpcs3/vfs.yml"));
                var staleRpcs3 = renderedRpcs3.Replace("D:/Roms/romm/roms/PS3/", "S:/Jogos/ROMS/PS3/");
                Assert.NotEqual(renderedRpcs3, staleRpcs3);
                Directory.CreateDirectory(Path.GetDirectoryName(Rpcs3Path(box)));
                File.WriteAllText(Rpcs3Path(box), staleRpcs3, new UTF8Encoding(true));
                var originalRpcs3Bytes = File.ReadAllBytes(Rpcs3Path(box));

                const string staleCemu =
                    "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                    "<content>\r\n" +
                    "  <language>7</language>\r\n" +
                    "  <mlc_path>D:/Jogos/_GAMEBOX/Emuladores/WiiU/mlc01</mlc_path>\r\n" +
                    "  <GamePaths>\r\n" +
                    "    <Entry>S:\\Jogos\\ROMS\\WiiU</Entry>\r\n" +
                    "  </GamePaths>\r\n" +
                    "</content>\r\n";
                Directory.CreateDirectory(Path.GetDirectoryName(CemuPath(box)));
                File.WriteAllText(CemuPath(box), staleCemu, Encoding.Unicode);
                var originalCemuBytes = File.ReadAllBytes(CemuPath(box));
                Assert.Equal(0xFF, originalCemuBytes[0]);
                Assert.Equal(0xFE, originalCemuBytes[1]);

                var result = new SetupRunner(box.Paths).Run(new PluginSettings(), new RunOptions
                {
                    RegistryStore = new FakeRegistryStore()
                });

                Assert.Equal(2, result.UpdatedCount);
                Assert.Equal(0, result.ErrorCount);

                var rpcs3Bytes = File.ReadAllBytes(Rpcs3Path(box));
                Assert.Equal(0xEF, rpcs3Bytes[0]);
                Assert.Equal(0xBB, rpcs3Bytes[1]);
                Assert.Equal(0xBF, rpcs3Bytes[2]);
                var rpcs3Snapshot = EncodedText.Read(Rpcs3Path(box));
                Assert.True(rpcs3Snapshot.HasBom);
                Assert.Equal(renderedRpcs3, rpcs3Snapshot.Text);
                Assert.Equal(originalRpcs3Bytes, File.ReadAllBytes(Rpcs3Path(box) + ".bak"));

                var cemuBytes = File.ReadAllBytes(CemuPath(box));
                Assert.Equal(0xFF, cemuBytes[0]);
                Assert.Equal(0xFE, cemuBytes[1]);
                var cemuSnapshot = EncodedText.Read(CemuPath(box));
                Assert.True(cemuSnapshot.HasBom);
                Assert.Contains("<language>7</language>", cemuSnapshot.Text);
                Assert.Contains(
                    "<mlc_path>" + box.Root.Replace('\\', '/') + "/Emuladores/WiiU/mlc01</mlc_path>",
                    cemuSnapshot.Text);
                Assert.Contains("<Entry>D:\\Roms\\romm\\roms\\WiiU</Entry>", cemuSnapshot.Text);
                Assert.Equal(originalCemuBytes, File.ReadAllBytes(CemuPath(box) + ".bak"));
            }
        }

        [Fact]
        public void RestoreTemplate_overwrites_only_on_apply_and_keeps_the_first_backup()
        {
            using (var box = new TempLaunchBox())
            {
                box.Exe(@"Emuladores\WiiU\Cemu.exe");
                box.Register(("Cemu", @"Emuladores\WiiU\Cemu.exe"));
                const string custom = "<content><language>7</language></content>\r\n";
                Directory.CreateDirectory(Path.GetDirectoryName(CemuPath(box)));
                File.WriteAllText(CemuPath(box), custom, new UTF8Encoding(false));
                var originalBytes = File.ReadAllBytes(CemuPath(box));

                var context = ExpectedContext(box, Path.Combine(box.Root, "Roms", "romm", "roms"));
                var expected = context.Render(context.Templates.ReadText("cemu/settings.xml"));
                var runner = new SetupRunner(box.Paths);
                var baseOptions = new RunOptions
                {
                    RegistryStore = new FakeRegistryStore(),
                    RestoreTemplate = true,
                    ScreenWidth = 1600,
                    ScreenHeight = 900
                };

                var dryRun = runner.Run(new PluginSettings(), new RunOptions
                {
                    DryRun = true,
                    RegistryStore = baseOptions.RegistryStore,
                    RestoreTemplate = true,
                    ScreenWidth = 1600,
                    ScreenHeight = 900
                });

                Assert.Equal(1, dryRun.UpdatedCount);
                var dryTarget = Assert.Single(dryRun.Emulators.Single(e => e.Key == "cemu").Targets);
                Assert.Equal(TargetAction.Update, dryTarget.Action);
                Assert.Equal("detail.restored", dryTarget.Detail);
                Assert.Equal(CemuPath(box) + ".bak", dryTarget.BackupPath);
                Assert.Equal(custom, File.ReadAllText(CemuPath(box), Encoding.UTF8));
                Assert.False(File.Exists(CemuPath(box) + ".bak"));
                Assert.False(Directory.Exists(box.Paths.LogsDir));

                var restored = runner.Run(new PluginSettings(), baseOptions);

                Assert.Equal(1, restored.UpdatedCount);
                var restoredTarget = Assert.Single(restored.Emulators.Single(e => e.Key == "cemu").Targets);
                Assert.Equal(TargetAction.Update, restoredTarget.Action);
                Assert.Equal("detail.restored", restoredTarget.Detail);
                Assert.Equal(CemuPath(box) + ".bak", restoredTarget.BackupPath);
                Assert.Equal(expected, File.ReadAllText(CemuPath(box), Encoding.UTF8));
                Assert.Equal(originalBytes, File.ReadAllBytes(CemuPath(box) + ".bak"));

                // A second restore sees the exact rendered template and does not touch
                // the original backup.
                var second = runner.Run(new PluginSettings(), baseOptions);

                Assert.Equal(0, second.UpdatedCount);
                var secondTarget = Assert.Single(second.Emulators.Single(e => e.Key == "cemu").Targets);
                Assert.Equal(TargetAction.Unchanged, secondTarget.Action);
                Assert.Equal("detail.unchanged", secondTarget.Detail);
                Assert.Equal(originalBytes, File.ReadAllBytes(CemuPath(box) + ".bak"));
            }
        }

        [Fact]
        public void Visual_pinball_uses_configured_size_then_screen_fallback_and_honors_dry_run()
        {
            using (var box = new TempLaunchBox())
            {
                box.Exe(@"Emuladores\Pinball\VPinballX64.exe");
                box.Register(("Visual Pinball", @"Emuladores\Pinball\VPinballX64.exe"));
                var store = new FakeRegistryStore();
                var runner = new SetupRunner(box.Paths);
                var key = @"SOFTWARE\Visual Pinball\DX9\Player";

                var settings = new PluginSettings { PinballWidth = 1280, PinballHeight = 720 };
                settings.Normalize();
                var first = runner.Run(settings, new RunOptions { RegistryStore = store });

                Assert.Equal(1, first.CreatedCount);
                var firstTarget = Assert.Single(first.Emulators.Single(e => e.Key == "visualpinball").Targets);
                Assert.Equal(TargetAction.Create, firstTarget.Action);
                Assert.Equal("detail.registrySeeded", firstTarget.Detail);
                Assert.Equal(1280, store.Peek(key, "Width").DwordValue);
                Assert.Equal(720, store.Peek(key, "Height").DwordValue);
                Assert.Empty(store.Backups);

                var cleared = new PluginSettings { PinballWidth = 0, PinballHeight = 0 };
                cleared.Normalize();
                var fallback = runner.Run(cleared, new RunOptions
                {
                    RegistryStore = store,
                    ScreenWidth = 1600,
                    ScreenHeight = 900
                });

                Assert.Equal(1, fallback.UpdatedCount);
                var fallbackTarget = Assert.Single(fallback.Emulators.Single(e => e.Key == "visualpinball").Targets);
                Assert.Equal(TargetAction.Update, fallbackTarget.Action);
                Assert.Equal("detail.registryUpdated", fallbackTarget.Detail);
                Assert.Equal(2, fallbackTarget.Changes.Count);
                Assert.Equal(1600, store.Peek(key, "Width").DwordValue);
                Assert.Equal(900, store.Peek(key, "Height").DwordValue);
                Assert.Single(store.Backups);

                var writesAfterFallback = store.Writes.Count;
                var backupsAfterFallback = store.Backups.Count;
                var again = runner.Run(cleared, new RunOptions
                {
                    RegistryStore = store,
                    ScreenWidth = 1600,
                    ScreenHeight = 900
                });

                Assert.Equal(0, again.UpdatedCount);
                Assert.Equal(TargetAction.Unchanged, again.Emulators.Single(e => e.Key == "visualpinball").Targets.Single().Action);
                Assert.Equal(writesAfterFallback, store.Writes.Count);
                Assert.Equal(backupsAfterFallback, store.Backups.Count);

                var previewSettings = new PluginSettings { PinballWidth = 1366, PinballHeight = 768 };
                previewSettings.Normalize();
                var preview = runner.Run(previewSettings, new RunOptions
                {
                    DryRun = true,
                    RegistryStore = store
                });

                Assert.Equal(1, preview.UpdatedCount);
                var previewTarget = Assert.Single(preview.Emulators.Single(e => e.Key == "visualpinball").Targets);
                Assert.Equal(TargetAction.Update, previewTarget.Action);
                Assert.Equal(2, previewTarget.Changes.Count);
                Assert.Equal(writesAfterFallback, store.Writes.Count);
                Assert.Equal(backupsAfterFallback, store.Backups.Count);
                Assert.Equal(1600, store.Peek(key, "Width").DwordValue);
                Assert.Equal(900, store.Peek(key, "Height").DwordValue);
            }
        }

        [Fact]
        public void Runner_accepts_a_per_emulator_override_that_already_includes_the_system_folder()
        {
            using (var box = new TempLaunchBox())
            {
                box.Exe(@"Emuladores\WiiU\Cemu.exe");
                box.Register(("Cemu", @"Emuladores\WiiU\Cemu.exe"));
                box.WriteRommSettings(@"D:\Roms");

                var settings = new PluginSettings();
                settings.SetOverride("cemu", new EmulatorOverride { RomsPath = @"E:\OtherRoms\WiiU" });

                var result = new SetupRunner(box.Paths).Run(settings, new RunOptions
                {
                    RegistryStore = new FakeRegistryStore()
                });

                Assert.Equal(0, result.ErrorCount);
                var cemu = result.Emulators.Single(e => e.Key == "cemu");
                Assert.Equal(@"E:\OtherRoms\WiiU", cemu.RomRoot);
                Assert.Equal("source.override", cemu.RomRootSourceKey);
                var patched = File.ReadAllText(CemuPath(box), Encoding.UTF8);
                Assert.Contains("<Entry>E:\\OtherRoms\\WiiU</Entry>", patched);
                Assert.DoesNotContain("WiiU\\WiiU", patched);
            }
        }

        [Fact]
        public void Runner_uses_the_Games_xml_hint_when_RomM_settings_are_absent()
        {
            using (var box = new TempLaunchBox())
            {
                box.Exe(@"Emuladores\WiiU\Cemu.exe");
                box.Register(("Cemu", @"Emuladores\WiiU\Cemu.exe"));
                box.WriteLaunchBoxGames(@"X:\Games\Roms\romm\roms\WiiU\game.wud");

                var result = new SetupRunner(box.Paths).Run(new PluginSettings(), new RunOptions
                {
                    RegistryStore = new FakeRegistryStore(),
                    ScreenWidth = 1280,
                    ScreenHeight = 720
                });

                Assert.False(result.RommSettingsFound);
                Assert.Equal(@"X:\Games\Roms\romm\roms", result.DetectedRomRootHint);
                Assert.Equal(0, result.ErrorCount);
                var cemu = result.Emulators.Single(e => e.Key == "cemu");
                Assert.Equal(@"X:\Games\Roms\romm\roms\WiiU", cemu.RomRoot);
                Assert.Equal("source.detected", cemu.RomRootSourceKey);

                var context = ExpectedContext(box, @"X:\Games\Roms\romm\roms", width: 1280, height: 720);
                var expected = context.Render(context.Templates.ReadText("cemu/settings.xml"));
                Assert.Equal(expected, File.ReadAllText(CemuPath(box), Encoding.UTF8));
                Assert.Contains("<Entry>X:\\Games\\Roms\\romm\\roms\\WiiU</Entry>", expected);
            }
        }
    }
}
