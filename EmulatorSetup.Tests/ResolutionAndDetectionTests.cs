using System;
using System.IO;
using System.Linq;
using System.Text;
using EmulatorSetup.Core.Configurators;
using EmulatorSetup.Core.Detection;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Rendering;
using EmulatorSetup.Core.Resolution;
using EmulatorSetup.Core.Engine;
using Xunit;

namespace EmulatorSetup.Tests
{
    public sealed class ResolutionTests
    {
        private static PluginSettings Settings()
        {
            var settings = new PluginSettings();
            settings.Normalize();
            return settings;
        }

        [Fact]
        public void Romm_settings_reader_reads_RomsPath_and_never_modifies_the_file()
        {
            using (var box = new TempLaunchBox())
            {
                box.WriteRommSettings(@"D:\Roms");
                var file = box.Paths.RommSettingsFile;
                var before = File.ReadAllBytes(file);
                var stamp = File.GetLastWriteTimeUtc(file);

                var info = RommSettingsReader.Read(box.Paths);

                Assert.True(info.Found);
                Assert.Equal(file, info.FilePath);
                Assert.Equal(@"D:\Roms", info.RomsPath);
                Assert.Equal(string.Empty, info.Error);
                Assert.Equal(before, File.ReadAllBytes(file));
                Assert.Equal(stamp, File.GetLastWriteTimeUtc(file));
            }
        }

        [Fact]
        public void Romm_settings_reader_reports_missing_and_malformed_files_without_throwing()
        {
            using (var box = new TempLaunchBox())
            {
                var missing = RommSettingsReader.Read(box.Paths);
                Assert.False(missing.Found);
                Assert.Equal(string.Empty, missing.RomsPath);
                Assert.Equal(box.Paths.RommSettingsFile, missing.FilePath);

                Directory.CreateDirectory(Path.GetDirectoryName(box.Paths.RommSettingsFile));
                File.WriteAllText(box.Paths.RommSettingsFile, "{ broken json", Encoding.UTF8);

                var malformed = RommSettingsReader.Read(box.Paths);
                Assert.True(malformed.Found);
                Assert.Equal(string.Empty, malformed.RomsPath);
                Assert.False(string.IsNullOrWhiteSpace(malformed.Error));
            }
        }

        [Fact]
        public void RomRootResolver_prefers_override_then_global_then_romm_then_detected_then_default()
        {
            using (var box = new TempLaunchBox())
            {
                var paths = box.Paths;
                var settings = Settings();
                settings.SetOverride("yuzu", new EmulatorOverride { RomsPath = @"E:\Yuzu" });
                settings.RomsPath = @"F:\Global";
                var romm = new RommSettingsInfo { Found = true, RomsPath = @"G:\Romm" };
                const string detected = @"H:\Detected\romm\roms";

                var resolution = RomRootResolver.Resolve(settings, "yuzu", romm, paths, detected);
                Assert.Equal(@"E:\Yuzu", resolution.Path);
                Assert.Equal(RomRootSource.Override, resolution.Source);
                Assert.Equal("source.override", resolution.SourceKey);

                // Another emulator inherits the global setting.
                resolution = RomRootResolver.Resolve(settings, "cemu", romm, paths, detected);
                Assert.Equal(@"F:\Global", resolution.Path);
                Assert.Equal(RomRootSource.Global, resolution.Source);
                Assert.Equal("source.global", resolution.SourceKey);

                settings.RomsPath = string.Empty;
                resolution = RomRootResolver.Resolve(settings, "cemu", romm, paths, detected);
                Assert.Equal(@"G:\Romm\romm\roms", resolution.Path);
                Assert.Equal(RomRootSource.Romm, resolution.Source);
                Assert.Equal("source.romm", resolution.SourceKey);

                settings.AdoptRommRomsPath = false;
                resolution = RomRootResolver.Resolve(settings, "cemu", romm, paths, detected);
                Assert.Equal(detected, resolution.Path);
                Assert.Equal(RomRootSource.Detected, resolution.Source);
                Assert.Equal("source.detected", resolution.SourceKey);

                resolution = RomRootResolver.Resolve(settings, "cemu", romm, paths, null);
                Assert.Equal(Path.Combine(box.Root, "Roms", "romm", "roms"), resolution.Path);
                Assert.Equal(RomRootSource.Default, resolution.Source);
                Assert.Equal("source.default", resolution.SourceKey);
            }
        }

        [Fact]
        public void AdoptRommRomsPath_false_ignores_the_RomM_setting_but_still_honors_an_override()
        {
            using (var box = new TempLaunchBox())
            {
                var settings = Settings();
                settings.AdoptRommRomsPath = false;
                settings.SetOverride("cemu", new EmulatorOverride { RomsPath = @"E:\Cemu" });
                var romm = new RommSettingsInfo { Found = true, RomsPath = @"G:\Romm" };

                Assert.Equal(@"E:\Cemu", RomRootResolver.Resolve(settings, "cemu", romm, box.Paths).Path);
                Assert.Equal(
                    Path.Combine(box.Root, "Roms", "romm", "roms"),
                    RomRootResolver.Resolve(settings, "rpcs3", romm, box.Paths).Path);
            }
        }

        [Fact]
        public void AppendRommRoms_does_not_duplicate_the_suffix()
        {
            Assert.Equal(@"D:\Roms\romm\roms", RomRootResolver.AppendRommRoms(@"D:\Roms"));
            Assert.Equal(@"D:\Roms\romm\roms", RomRootResolver.AppendRommRoms(@"D:\Roms\"));
            Assert.Equal(@"D:\Roms\romm\roms", RomRootResolver.AppendRommRoms(@"D:\Roms\romm\roms"));
            Assert.Equal(@"D:\Roms\romm\roms", RomRootResolver.AppendRommRoms(@"D:/Roms/romm/roms/"));
        }

        [Fact]
        public void LaunchBox_hint_extracts_the_romm_roms_root_from_game_paths()
        {
            Assert.Null(LaunchBoxRommHint.FindInPath(@"S:\Jogos\ROMS\3DS\Game.3ds"));
            Assert.Null(LaunchBoxRommHint.FindInPath(string.Empty));
            Assert.Equal(
                @"F:\Games\Roms\romm\roms",
                LaunchBoxRommHint.FindInPath(@"F:\Games\Roms\romm\roms\Switch\game.nsp"));
            Assert.Equal(
                @"E:\Games\Roms\romm\roms",
                LaunchBoxRommHint.FindInPath(@"E:/Games/Roms/romm/roms/NES/game.nes"));
            Assert.Equal(
                @"C:\Roms\romm\roms",
                LaunchBoxRommHint.FindInPath(@"C:\Roms\romm\roms\WiiU\disc.wud"));
            Assert.Equal(
                @"D:\Box\Roms\romm\roms",
                LaunchBoxRommHint.Find(new[]
                {
                    @"Z:\NoMatch\Game.bin",
                    @"D:\Box\romm\roms\3DS\Game.3ds",
                    @"D:\Box\Roms\romm\roms\3DS\Game.3ds",
                    @"E:\Other\romm\roms\NES\Other.nes"
                }));
        }

        [Fact]
        public void GamesXml_hint_is_read_from_LaunchBox_Data_Games_xml()
        {
            using (var box = new TempLaunchBox())
            {
                Assert.Null(GamesXmlReader.FindRomRootHint(box.Paths));

                box.WriteLaunchBoxGames(
                    @"S:\Old\romm\roms\NES\old.nes",
                    @"F:\Games\Roms\romm\roms\Switch\game.nsp");
                Assert.Equal(@"F:\Games\Roms\romm\roms", GamesXmlReader.FindRomRootHint(box.Paths));
            }
        }

        [Fact]
        public void Input_type_uses_a_valid_per_emulator_override_and_falls_back_globally()
        {
            var settings = Settings();
            settings.InputType = "arcade";
            settings.SetOverride("teknoparrot", new EmulatorOverride { InputType = "gamepad" });
            settings.SetOverride("rpcs3", new EmulatorOverride { InputType = "bogus" });

            Assert.Equal("gamepad", EmulatorSettingsResolver.ResolveInputType(settings, "teknoparrot"));
            Assert.Equal("arcade", EmulatorSettingsResolver.ResolveInputType(settings, "rpcs3"));
            Assert.Equal("arcade", EmulatorSettingsResolver.ResolveInputType(settings, "cemu"));

            settings.InputType = "invalid";
            Assert.Equal("gamepad", EmulatorSettingsResolver.ResolveInputType(settings, "cemu"));
            Assert.Equal("gamepad", EmulatorSettingsResolver.ResolveInputType(null, "cemu"));
        }
    }

    public sealed class DetectionTests
    {
        [Fact]
        public void Detector_combines_registration_and_executable_presence()
        {
            using (var box = new TempLaunchBox())
            {
                box.Exe(@"Emuladores\WiiU\Cemu.exe");
                box.Exe(@"Emuladores\Switch\yuzu.exe");
                box.Register(
                    ("Cemu", @"Emuladores\WiiU\Cemu.exe"),
                    ("Dolphin", @"Emuladores\GameCube&Wii\Dolphin.exe"),
                    ("RetroArch", @"Emuladores\RetroArch\retroarch.exe"));

                var detections = EmulatorDetector.DetectAll(box.Paths, EmulatorCatalog.All);
                var cemu = detections.Single(d => d.Definition.Key == "cemu");
                var yuzu = detections.Single(d => d.Definition.Key == "yuzu");
                var dolphin = detections.Single(d => d.Definition.Key == "dolphin");
                var citra = detections.Single(d => d.Definition.Key == "citra");

                Assert.Equal(EmulatorStatus.Active, cemu.Status);
                Assert.True(cemu.Registered);
                Assert.True(cemu.ExecutablePresent);
                Assert.Contains("Cemu", cemu.RegisteredTitles);
                Assert.EndsWith(@"Emuladores\WiiU\Cemu.exe", cemu.MatchedExecutablePath, StringComparison.OrdinalIgnoreCase);

                Assert.Equal(EmulatorStatus.PresentNotRegistered, yuzu.Status);
                Assert.False(yuzu.Registered);
                Assert.True(yuzu.ExecutablePresent);

                Assert.Equal(EmulatorStatus.NotInstalled, dolphin.Status);
                Assert.True(dolphin.Registered);
                Assert.False(dolphin.ExecutablePresent);

                Assert.Equal(EmulatorStatus.NotInstalled, citra.Status);
                Assert.False(citra.Registered);
            }
        }

        [Fact]
        public void Detector_matches_registration_by_title_fragment_or_application_path()
        {
            using (var box = new TempLaunchBox())
            {
                box.Exe(@"Apps\EmulatorExtensions\ps3\Ps3Wrapper.exe");
                box.Exe(@"Emuladores\TaitoX\TeknoParrotUi.exe");
                box.Register(
                    ("My RPCS3 installation", @"D:\Somewhere\Other.exe"),
                    ("Launcher", @"Apps\EmulatorExtensions\ps3\Ps3Wrapper.exe"),
                    ("TeknoParrot", @"C:\Elsewhere\anything.exe"));

                var registered = EmulatorsXmlReader.Read(box.Paths);
                Assert.Equal(3, registered.Count);

                var detections = EmulatorDetector.DetectAll(box.Paths, EmulatorCatalog.All);
                Assert.Equal(EmulatorStatus.Active, detections.Single(d => d.Definition.Key == "rpcs3").Status);
                Assert.Equal(EmulatorStatus.Active, detections.Single(d => d.Definition.Key == "teknoparrot").Status);
            }
        }

        [Fact]
        public void Catalog_covers_phase_one_emulators_and_retroarch_has_no_managed_configuration()
        {
            Assert.Equal(24, EmulatorCatalog.All.Count);
            Assert.Equal(24, EmulatorCatalog.All.Select(d => d.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());

            foreach (var key in new[] { "visualpinball", "rpcs3", "psvita", "retroarch", "yuzu", "teknoparrot", "cemu", "xemu", "xenia" })
            {
                Assert.NotNull(EmulatorCatalog.Find(key));
            }

            var retroarch = EmulatorCatalog.Find("retroarch");
            Assert.Null(retroarch.BuildPlans);
            Assert.Null(retroarch.TemplateFolder);

            foreach (var definition in EmulatorCatalog.All)
            {
                Assert.False(string.IsNullOrWhiteSpace(definition.DisplayName));
                Assert.NotEmpty(definition.ExecutableCandidates);
                Assert.NotEmpty(definition.RegistrationTitles);
            }
        }

        [Fact]
        public void Every_managed_emulator_has_templates_and_builds_non_empty_plans()
        {
            using (var box = new TempLaunchBox())
            {
                var templates = new TemplateStore(box.Paths);
                var context = new SetupContext
                {
                    Paths = box.Paths,
                    Templates = templates,
                    RomRoot = @"D:\Roms\romm\roms",
                    InputType = EmulatorInputTypes.Gamepad,
                    PinballWidth = 1920,
                    PinballHeight = 1080
                };

                foreach (var definition in EmulatorCatalog.All)
                {
                    if (definition.BuildPlans == null)
                    {
                        continue;
                    }

                    Assert.False(string.IsNullOrWhiteSpace(definition.TemplateFolder));
                    Assert.NotEmpty(templates.ListFiles(definition.TemplateFolder));
                    var plans = definition.BuildPlans(context).ToList();
                    Assert.NotEmpty(plans);
                    Assert.All(plans, p => Assert.False(string.IsNullOrWhiteSpace(p.PlanId)));
                }
            }
        }
    }
}
