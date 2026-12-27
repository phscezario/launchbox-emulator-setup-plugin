using System;
using System.IO;
using System.Linq;
using EmulatorSetup.Core.Configurators;
using EmulatorSetup.Core.Engine;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Patching;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Registry;
using EmulatorSetup.Core.Rendering;
using Xunit;

namespace EmulatorSetup.Tests
{
    public sealed class PathValueResolverTests
    {
        private const string Install = @"C:\LaunchBoxRoot";
        private const string Rom = @"D:\Roms\romm\roms";

        private static SetupContext Context()
        {
            return new SetupContext
            {
                Paths = new LaunchBoxPaths(Install),
                RomRoot = Rom
            };
        }

        [Fact]
        public void Template_without_root_token_is_enforced_as_rendered_scalar()
        {
            var context = Context();
            Assert.Equal("1920", PathValueResolver.Resolve("800", "1920", "literal value", context));
            Assert.Equal("0", PathValueResolver.Resolve("1", "0", "", context));
        }

        [Fact]
        public void Empty_existing_value_takes_rendered_value()
        {
            var context = Context();
            Assert.Equal(@"D:\Roms\romm\roms\NES", PathValueResolver.Resolve("", @"D:\Roms\romm\roms\NES", @"{{RomRoot}}\NES", context));
        }

        [Fact]
        public void Legacy_path_with_old_drive_is_rewritten_to_rendered_value()
        {
            var context = Context();
            Assert.Equal(Rom + @"\WiiU", PathValueResolver.Resolve(@"S:\Jogos\ROMS\WiiU", Rom + @"\WiiU", @"{{RomRoot}}\WiiU", context));
        }

        [Fact]
        public void Legacy_path_with_other_root_letter_is_rewritten()
        {
            var context = Context();
            Assert.Equal(@"C:\LaunchBoxRoot\Emuladores\Xbox\eeprom.bin",
                PathValueResolver.Resolve(@"D:\Jogos\Emuladores\Xbox\eeprom.bin", @"C:\LaunchBoxRoot\Emuladores\Xbox\eeprom.bin", @"{{InstallRoot}}\Emuladores\Xbox\eeprom.bin", context));
        }

        [Fact]
        public void Slash_style_is_preserved_when_rebasing_on_current_root()
        {
            var context = Context();
            var rendered = @"C:/LaunchBoxRoot/Emuladores/Xbox360/content";
            var existing = "E:/OtherFolder/Emuladores/Xbox360/content";
            var resolved = PathValueResolver.Resolve(existing, rendered, @"{{InstallRootSlash}}/Emuladores/Xbox360/content", context);
            Assert.Equal(@"C:/LaunchBoxRoot/Emuladores/Xbox360/content", resolved);
        }

        [Fact]
        public void Escaped_style_is_preserved_when_rebasing_on_current_root()
        {
            var context = Context();
            var rendered = @"D:\\Roms\\romm\\roms\\3DS\\game.3ds";
            var existing = @"E:\\Other\\romm\\roms\\3DS\\game.3ds";
            var resolved = PathValueResolver.Resolve(existing, rendered, @"{{RomRootEscaped}}\\3DS\\game.3ds", context);
            Assert.Equal(@"D:\\Roms\\romm\\roms\\3DS\\game.3ds", resolved);
        }

        [Fact]
        public void Unc_path_with_matching_tail_is_rebased_to_current_install_root()
        {
            var context = Context();
            var rendered = @"C:\LaunchBoxRoot\Emuladores\Pinball\VPinMAME\inp";
            var existing = @"\\Server-ByakkoKa\Compartilhados\Jogos\_GAMEBOX\Emuladores\Pinball\VPinMAME\inp";
            Assert.Equal(
                rendered,
                PathValueResolver.Resolve(
                    existing,
                    rendered,
                    @"{{InstallRoot}}\Emuladores\Pinball\VPinMAME\inp",
                    context));
        }

        [Fact]
        public void Embedded_token_value_with_matching_skeleton_uses_rendered_value()
        {
            var context = Context();
            var raw = @"roms;{{RomRoot}}\Naomi;{{RomRoot}}\Arcade";
            var rendered = @"roms;D:\Roms\romm\roms\Naomi;D:\Roms\romm\roms\Arcade";
            var existing = @"roms;S:\Jogos\ROMS\Naomi;S:\Jogos\ROMS\Arcade";
            Assert.Equal(rendered, PathValueResolver.Resolve(existing, rendered, raw, context));
        }

        [Fact]
        public void Embedded_token_value_with_unrelated_structure_only_gets_legacy_repair()
        {
            var context = Context();
            var raw = @"roms;{{RomRoot}}\Naomi";
            var rendered = @"roms;D:\Roms\romm\roms\Naomi";
            var existing = @"custom;S:\Jogos\ROMS\Naomi";
            Assert.Equal(@"custom;D:\Roms\romm\roms\Naomi", PathValueResolver.Resolve(existing, rendered, raw, context));
        }

        [Fact]
        public void Already_current_value_is_unchanged()
        {
            var context = Context();
            var value = Rom + @"\PS3\";
            Assert.Equal(value, PathValueResolver.Resolve(value, value, @"{{RomRoot}}\PS3\", context));
        }

        [Fact]
        public void Unrelated_existing_path_without_legacy_prefix_is_preserved()
        {
            var context = Context();
            var rendered = @"C:\LaunchBoxRoot\Emulators\switch";
            var existing = @"X:\Custom\switch";
            Assert.Equal(existing, PathValueResolver.Resolve(existing, rendered, @"{{InstallRoot}}\Emulators\switch", context));
        }

        [Fact]
        public void PathRewriter_rewrites_legacy_prefixes_and_preserves_separator_style()
        {
            var ctx = Context();
            Assert.Equal(@"C:\LaunchBoxRoot\Emuladores\WiiU", PathRewriter.RewriteLegacyPaths(@"D:\Jogos\Emuladores\WiiU", ctx));
            Assert.Equal(@"C:/LaunchBoxRoot/Emuladores/WiiU", PathRewriter.RewriteLegacyPaths(@"D:/Jogos/Emuladores/WiiU", ctx));
            Assert.Equal(@"D:\Roms\romm\roms\Switch", PathRewriter.RewriteLegacyPaths(@"S:\Jogos\ROMS\Switch", ctx));
            Assert.Equal(@"D:/Roms/romm/roms", PathRewriter.RewriteLegacyPaths(@"S:/Jogos/_GAMEBOX/Roms/romm/roms", ctx));
            Assert.Equal(@"C:\LaunchBoxRoot\Roms\NES", PathRewriter.RewriteLegacyPaths(@"D:\Jogos\_GAMEBOX\Roms\NES", ctx));
            Assert.Equal(@"Z:\Unrelated\ROMS", PathRewriter.RewriteLegacyPaths(@"Z:\Unrelated\ROMS", ctx));
        }
    }

    public sealed class RegistryTests
    {
        private static SetupContext ContextWithBox(TempLaunchBox box, int width = 1920, int height = 1080)
        {
            return new SetupContext
            {
                Paths = box.Paths,
                RomRoot = @"D:\Roms\romm\roms",
                Templates = new TemplateStore(box.Paths),
                PinballWidth = width,
                PinballHeight = height
            };
        }

        private static RegistryPlan VisualPinballPlan(SetupContext context)
        {
            var raw = context.Templates.ReadText("visualpinball/vp-config.reg");
            var rendered = context.Render(raw);
            return RegFileParser.BuildPlan(
                rendered,
                raw,
                @"SOFTWARE\Visual Pinball\DX9\Player",
                "visualpinball",
                "visualpinball/vp-config.reg");
        }

        private static TargetPlan VisualPinballRegistryTarget(SetupContext context)
        {
            return EmulatorCatalog.Find("visualpinball").BuildPlans(context)
                .Single(p => p.PlanId == "visualpinball.registry");
        }

        private static RegistryPlan VPinMamePlan(SetupContext context)
        {
            var raw = context.Templates.ReadText("visualpinball/vpinmame.reg");
            var rendered = context.Render(raw);
            return RegFileParser.BuildPlan(
                rendered,
                raw,
                @"Software\Freeware\Visual PinMame\globals",
                "vpinmame",
                "visualpinball/vpinmame.reg");
        }

        [Fact]
        public void RegFileParser_parses_reg_sections_strings_dwords_and_hex()
        {
            var sections = RegFileParser.Parse(
                "Windows Registry Editor Version 5.00\r\n\r\n" +
                "[HKEY_CURRENT_USER\\Software\\Test]\r\n" +
                "\"Name\"=\"Value with \\\"quote\\\" and \\\\ slash\"\r\n" +
                "\"Count\"=dword:00000780\r\n" +
                "\"Blob\"=hex:01,0a,ff\r\n" +
                "\r\n[HKEY_LOCAL_MACHINE\\Software\\Ignored]\r\n\"X\"=\"1\"\r\n");

            var section = Assert.Single(sections);
            Assert.Equal(@"Software\Test", section.SubKey);
            Assert.Equal(3, section.Values.Count);
            var name = section.Values.Single(v => v.Name == "Name");
            Assert.Equal(RegValueKind.String, name.Kind);
            Assert.Equal("Value with \"quote\" and \\ slash", name.StringData);
            var count = section.Values.Single(v => v.Name == "Count");
            Assert.Equal(RegValueKind.Dword, count.Kind);
            Assert.Equal(0x780, count.DwordData);
            var blob = section.Values.Single(v => v.Name == "Blob");
            Assert.Equal(RegValueKind.Binary, blob.Kind);
            Assert.Equal(new byte[] { 0x01, 0x0a, 0xff }, blob.BinaryData);
        }

        [Fact]
        public void RegFileParser_marks_only_token_bearing_values_managed()
        {
            using (var box = new TempLaunchBox())
            {
                var context = ContextWithBox(box, 1280, 720);
                var plan = VisualPinballPlan(context);

                var all = plan.Sections.SelectMany(s => s.Values).ToList();
                var managed = all.Where(v => v.Managed).Select(v => v.Name).OrderBy(n => n).ToArray();
                Assert.Equal(new[] { "Height", "Width" }, managed);

                var width = all.Single(v => v.Name == "Width");
                Assert.Equal(RegValueKind.Dword, width.Kind);
                Assert.Equal(1280, width.DwordData);
                Assert.Equal("dword:{{PinballWidthHex}}", width.RawValueTemplate);

                var epsxeRaw = context.Templates.ReadText("epsxe/epsxe.reg");
                var epsxeRendered = context.Render(epsxeRaw);
                var epsxePlan = RegFileParser.BuildPlan(epsxeRendered, epsxeRaw, @"Software\epsxe", "epsxe", "epsxe/epsxe.reg");
                var epsxeManaged = epsxePlan.Sections.SelectMany(s => s.Values).Where(v => v.Managed).ToList();
                Assert.Equal(2, epsxeManaged.Count);
                Assert.All(epsxeManaged, v => Assert.Equal("D:\\Roms\\romm\\roms\\PS1\\", v.StringData));
                Assert.All(epsxeManaged, v => Assert.Equal(@"{{RomRoot}}\PS1\", v.RawValueTemplate));
            }
        }

        [Fact]
        public void Visual_pinball_registry_seeds_everything_when_root_key_is_missing()
        {
            using (var box = new TempLaunchBox())
            {
                var context = ContextWithBox(box, 1280, 720);
                var plan = VisualPinballPlan(context);
                var store = new FakeRegistryStore();
                var target = VisualPinballRegistryTarget(context);
                var result = new TargetResult();

                RegistryApplier.Apply(target, context, dryRun: false, restoreTemplate: false, box.Paths.BackupsDir, store, "visualpinball", result);

                Assert.Equal(TargetAction.Create, result.Action);
                Assert.Equal("detail.registrySeeded", result.Detail);
                Assert.Equal(@"HKCU\SOFTWARE\Visual Pinball\DX9\Player", result.TargetPath);
                Assert.NotNull(plan);
                var expectedCount = plan.Sections.Sum(s => s.Values.Count);
                Assert.Equal(expectedCount, store.Writes.Count);
                Assert.Empty(store.Backups);
                var width = store.Peek(@"SOFTWARE\Visual Pinball\DX9\Player", "Width");
                Assert.Equal(1280, width.DwordValue);
                var height = store.Peek(@"SOFTWARE\Visual Pinball\DX9\Player", "Height");
                Assert.Equal(720, height.DwordValue);
            }
        }

        [Fact]
        public void Visual_pinball_registry_updates_only_managed_dwords_and_backs_up_existing_key()
        {
            using (var box = new TempLaunchBox())
            {
                var context = ContextWithBox(box, 1280, 720);
                var another = VisualPinballPlan(ContextWithBox(box, 1920, 1080));
                var store = new FakeRegistryStore();
                foreach (var section in another.Sections)
                {
                    store.EnsureKey(section.SubKey);
                    foreach (var value in section.Values)
                    {
                        if (value.Kind == RegValueKind.Dword)
                        {
                            store.SeedDword(section.SubKey, value.Name, value.DwordData);
                        }
                        else if (value.Kind == RegValueKind.String)
                        {
                            store.SeedValue(section.SubKey, value.Name, value.StringData);
                        }
                    }
                }

                var target = VisualPinballRegistryTarget(context);
                var result = new TargetResult();
                RegistryApplier.Apply(target, context, false, false, box.Paths.BackupsDir, store, "visualpinball", result);

                Assert.Equal(TargetAction.Update, result.Action);
                Assert.Equal("detail.registryUpdated", result.Detail);
                Assert.Equal(2, store.Writes.Count);
                Assert.All(store.Writes, w => Assert.Contains(w.Name, new[] { "Width", "Height" }));
                Assert.Equal(2, result.Changes.Count);
                Assert.Equal(1280, store.Peek(@"SOFTWARE\Visual Pinball\DX9\Player", "Width").DwordValue);
                Assert.Equal(720, store.Peek(@"SOFTWARE\Visual Pinball\DX9\Player", "Height").DwordValue);
                Assert.Single(store.Backups);
                Assert.EndsWith(Path.Combine("visualpinball", "visualpinball.reg"), store.Backups[0], StringComparison.OrdinalIgnoreCase);
                Assert.Equal(store.Backups[0], result.BackupPath);
                Assert.Equal(@"SOFTWARE\Visual Pinball\DX9\Player", store.BackedSubKeys[0]);
            }
        }

        [Fact]
        public void Visual_pinball_registry_is_unchanged_when_managed_dwords_already_match()
        {
            using (var box = new TempLaunchBox())
            {
                var context = ContextWithBox(box, 1280, 720);
                var existing = VisualPinballPlan(context);
                var store = new FakeRegistryStore();
                foreach (var section in existing.Sections)
                {
                    foreach (var value in section.Values)
                    {
                        if (value.Kind == RegValueKind.Dword && value.Managed)
                        {
                            store.SeedDword(section.SubKey, value.Name, value.DwordData);
                        }
                    }
                }

                var target = VisualPinballRegistryTarget(context);
                var result = new TargetResult();
                RegistryApplier.Apply(target, context, false, false, box.Paths.BackupsDir, store, "visualpinball", result);

                Assert.Equal(TargetAction.Unchanged, result.Action);
                Assert.Equal("detail.unchanged", result.Detail);
                Assert.Empty(store.Writes);
                Assert.Empty(store.Backups);
            }
        }

        [Fact]
        public void Vpinmame_registry_template_marks_only_path_values_managed()
        {
            using (var box = new TempLaunchBox())
            {
                var context = ContextWithBox(box);
                var plan = VPinMamePlan(context);
                var all = plan.Sections.SelectMany(s => s.Values).ToList();

                Assert.Equal(22, all.Count);
                var managed = all.Where(v => v.Managed).Select(v => v.Name).OrderBy(n => n).ToArray();
                Assert.Equal(new[]
                {
                    "artwork_directory", "cfg_directory", "cheat_file", "diff_directory",
                    "hiscore_directory", "history_file", "input_directory", "mameinfo_file",
                    "memcard_directory", "nvram_directory", "rompath", "samplepath",
                    "snapshot_directory", "state_directory", "wave_directory"
                }, managed);

                var rompath = all.Single(v => v.Name == "rompath");
                Assert.Equal(box.Root + @"\Emuladores\Pinball\VPinMAME\roms", rompath.StringData);
                Assert.Equal(@"{{InstallRoot}}\Emuladores\Pinball\VPinMAME\roms", rompath.RawValueTemplate);
                Assert.False(all.Single(v => v.Name == "window").Managed);
                Assert.False(all.Single(v => v.Name == "low_latency_throttle").Managed);
            }
        }

        [Fact]
        public void Vpinmame_registry_seeds_all_values_when_globals_key_is_missing()
        {
            using (var box = new TempLaunchBox())
            {
                var context = ContextWithBox(box);
                var store = new FakeRegistryStore();
                var target = EmulatorCatalog.Find("visualpinball").BuildPlans(context)
                    .Single(p => p.PlanId == "visualpinball.vpinmame");
                var result = new TargetResult();

                RegistryApplier.Apply(target, context, false, false, box.Paths.BackupsDir, store, "visualpinball", result);

                Assert.Equal(TargetAction.Create, result.Action);
                Assert.Equal("detail.registrySeeded", result.Detail);
                Assert.Equal(@"HKCU\Software\Freeware\Visual PinMame\globals", result.TargetPath);
                Assert.Equal(22, store.Writes.Count);
                Assert.Empty(store.Backups);
                Assert.Equal(
                    box.Root + @"\Emuladores\Pinball\VPinMAME\roms",
                    store.Peek(@"Software\Freeware\Visual PinMame\globals", "rompath").StringValue);
                Assert.Equal(0, store.Peek(@"Software\Freeware\Visual PinMame\globals", "window").DwordValue);
            }
        }

        [Fact]
        public void Vpinmame_registry_rebases_stale_and_unc_paths_and_preserves_other_values()
        {
            using (var box = new TempLaunchBox())
            {
                var context = ContextWithBox(box);
                const string subKey = @"Software\Freeware\Visual PinMame\globals";
                const string gameKey = @"Software\Freeware\Visual PinMame\simpsons";
                var basePath = box.Root + @"\Emuladores\Pinball\VPinMAME";
                var staleBase = @"D:\Jogos\Emuladores\Pinball\VPinMAME";
                var uncBase = @"\\Server-ByakkoKa\Compartilhados\Jogos\_GAMEBOX\Emuladores\Pinball\VPinMAME";
                var store = new FakeRegistryStore();

                store.SeedValue(subKey, "rompath", staleBase + @"\roms");
                store.SeedValue(subKey, "samplepath", staleBase + @"\samples");
                store.SeedValue(subKey, "cfg_directory", basePath + @"\cfg");
                store.SeedValue(subKey, "nvram_directory", staleBase + @"\nvram");
                store.SeedValue(subKey, "memcard_directory", staleBase + @"\memcard");
                store.SeedValue(subKey, "input_directory", uncBase + @"\inp");
                store.SeedValue(subKey, "hiscore_directory", uncBase + @"\hi");
                store.SeedValue(subKey, "state_directory", staleBase + @"\sta");
                store.SeedValue(subKey, "artwork_directory", staleBase + @"\artwork");
                store.SeedValue(subKey, "snapshot_directory", @"X:\Custom\snap");
                store.SeedValue(subKey, "diff_directory", uncBase + @"\diff");
                store.SeedValue(subKey, "wave_directory", staleBase + @"\wave");
                store.SeedValue(subKey, "cheat_file", uncBase + @"\cheat.dat");
                store.SeedValue(subKey, "history_file", staleBase + @"\history.dat");
                store.SeedValue(subKey, "mameinfo_file", staleBase + @"\mameinfo.dat");
                store.SeedDword(subKey, "window", 1);
                store.SeedValue(subKey, "screen", "custom-screen");
                store.SeedDword(subKey, "mouse", 1);
                store.SeedDword(subKey, "joystick", 1);
                store.SeedDword(subKey, "steadykey", 1);
                store.SeedDword(subKey, "cpu_affinity_mask", 3);
                store.SeedDword(subKey, "low_latency_throttle", 0);
                store.SeedValue(subKey, "unrelated", "keep-me");
                store.SeedValue(gameKey, "rompath", @"Z:\PerGame\roms");

                var target = EmulatorCatalog.Find("visualpinball").BuildPlans(context)
                    .Single(p => p.PlanId == "visualpinball.vpinmame");

                var dryRun = new TargetResult();
                RegistryApplier.Apply(target, context, true, false, box.Paths.BackupsDir, store, "visualpinball", dryRun);
                Assert.Equal(TargetAction.Update, dryRun.Action);
                Assert.Equal(13, dryRun.Changes.Count);
                Assert.Empty(store.Writes);
                Assert.Empty(store.Backups);

                var result = new TargetResult();
                RegistryApplier.Apply(target, context, false, false, box.Paths.BackupsDir, store, "visualpinball", result);

                Assert.Equal(TargetAction.Update, result.Action);
                Assert.Equal("detail.registryUpdated", result.Detail);
                Assert.Equal(13, store.Writes.Count);
                Assert.Equal(13, result.Changes.Count);
                Assert.Single(store.Backups);
                Assert.EndsWith(Path.Combine("visualpinball", "vpinmame.reg"), store.Backups[0], StringComparison.OrdinalIgnoreCase);
                Assert.Equal(subKey, store.BackedSubKeys.Single());

                Assert.Equal(basePath + @"\roms", store.Peek(subKey, "rompath").StringValue);
                Assert.Equal(basePath + @"\inp", store.Peek(subKey, "input_directory").StringValue);
                Assert.Equal(basePath + @"\hi", store.Peek(subKey, "hiscore_directory").StringValue);
                Assert.Equal(basePath + @"\diff", store.Peek(subKey, "diff_directory").StringValue);
                Assert.Equal(basePath + @"\cheat.dat", store.Peek(subKey, "cheat_file").StringValue);
                Assert.Equal(basePath + @"\mameinfo.dat", store.Peek(subKey, "mameinfo_file").StringValue);
                Assert.Equal(basePath + @"\cfg", store.Peek(subKey, "cfg_directory").StringValue);
                Assert.Equal(@"X:\Custom\snap", store.Peek(subKey, "snapshot_directory").StringValue);

                Assert.Equal(1, store.Peek(subKey, "window").DwordValue);
                Assert.Equal("custom-screen", store.Peek(subKey, "screen").StringValue);
                Assert.Equal(1, store.Peek(subKey, "mouse").DwordValue);
                Assert.Equal(1, store.Peek(subKey, "joystick").DwordValue);
                Assert.Equal(1, store.Peek(subKey, "steadykey").DwordValue);
                Assert.Equal(3, store.Peek(subKey, "cpu_affinity_mask").DwordValue);
                Assert.Equal(0, store.Peek(subKey, "low_latency_throttle").DwordValue);
                Assert.Equal("keep-me", store.Peek(subKey, "unrelated").StringValue);
                Assert.Equal(@"Z:\PerGame\roms", store.Peek(gameKey, "rompath").StringValue);

                var writesAfterUpdate = store.Writes.Count;
                var backupsAfterUpdate = store.Backups.Count;
                var again = new TargetResult();
                RegistryApplier.Apply(target, context, false, false, box.Paths.BackupsDir, store, "visualpinball", again);
                Assert.Equal(TargetAction.Unchanged, again.Action);
                Assert.Equal(writesAfterUpdate, store.Writes.Count);
                Assert.Equal(backupsAfterUpdate, store.Backups.Count);
            }
        }

        [Fact]
        public void Epsxe_existing_key_patches_only_managed_paths_preserving_unrelated_values()
        {
            using (var box = new TempLaunchBox())
            {
                var context = ContextWithBox(box);
                var store = new FakeRegistryStore();
                store.SeedValue(@"Software\epsxe\config", "Version", "999999");
                store.SeedValue(@"Software\epsxe\config", "IsoDirectory", @"S:\Jogos\ROMS\PS1\");
                store.SeedValue(@"Software\epsxe\config", "GameListFolder1", @"Z:\Stale\PS1\");
                store.SeedValue(@"Software\epsxe\config", "GameListFolder2", @"Keep\Me");
                store.SeedDword(@"Software\epsxe\config\ogl2", "ResX", 999);

                var target = EmulatorCatalog.Find("epsxe").BuildPlans(context).Single();
                var result = new TargetResult();
                RegistryApplier.Apply(target, context, false, false, box.Paths.BackupsDir, store, "epsxe", result);

                Assert.Equal(TargetAction.Update, result.Action);
                Assert.Equal(2, store.Writes.Count);
                Assert.All(store.Writes, w => Assert.Equal(@"Software\epsxe\config", w.SubKey));
                Assert.Equal(@"D:\Roms\romm\roms\PS1\", store.Peek(@"Software\epsxe\config", "IsoDirectory").StringValue);
                Assert.Equal(@"D:\Roms\romm\roms\PS1\", store.Peek(@"Software\epsxe\config", "GameListFolder1").StringValue);
                Assert.Equal("999999", store.Peek(@"Software\epsxe\config", "Version").StringValue);
                Assert.Equal(@"Keep\Me", store.Peek(@"Software\epsxe\config", "GameListFolder2").StringValue);
                Assert.Equal(999, store.Peek(@"Software\epsxe\config\ogl2", "ResX").DwordValue);
                Assert.Single(store.Backups);
            }
        }

        [Fact]
        public void Registry_template_dry_run_reports_changes_without_writing_or_backing_up()
        {
            using (var box = new TempLaunchBox())
            {
                var context = ContextWithBox(box);
                var store = new FakeRegistryStore();
                store.SeedValue(@"Software\epsxe\config", "IsoDirectory", @"S:\Jogos\ROMS\PS1\");
                var target = EmulatorCatalog.Find("epsxe").BuildPlans(context).Single();
                var result = new TargetResult();

                RegistryApplier.Apply(target, context, dryRun: true, restoreTemplate: false, box.Paths.BackupsDir, store, "epsxe", result);

                Assert.Equal(TargetAction.Update, result.Action);
                Assert.NotEmpty(result.Changes);
                Assert.Empty(store.Writes);
                Assert.Empty(store.Backups);
            }
        }

        [Fact]
        public void AppCompat_flags_append_flag_without_removing_existing_flags()
        {
            using (var box = new TempLaunchBox())
            {
                var context = ContextWithBox(box);
                var store = new FakeRegistryStore();
                var exe = System.IO.Path.Combine(box.Root, @"Emuladores\SEGA\Fusion.exe");
                var key = EmulatorCatalog.AppCompatLayersKey;
                store.SeedValue(key, exe, "~ RUNASADMIN");

                var target = EmulatorCatalog.Find("fusion").BuildPlans(context).Single(p => p.IsRegistry);
                var result = new TargetResult();
                RegistryApplier.Apply(target, context, false, false, box.Paths.BackupsDir, store, "fusion", result);

                Assert.Equal(TargetAction.Update, result.Action);
                Assert.Single(store.Writes);
                Assert.Equal("~ RUNASADMIN WIN7RTM", store.Peek(key, exe).StringValue);
                Assert.Single(store.Backups);
            }
        }

        [Fact]
        public void AppCompat_flags_unchanged_when_flag_already_present_as_separate_token()
        {
            using (var box = new TempLaunchBox())
            {
                var context = ContextWithBox(box);
                var store = new FakeRegistryStore();
                var exe = System.IO.Path.Combine(box.Root, @"Emuladores\GBA\visualboyadvance-m.exe");
                var key = EmulatorCatalog.AppCompatLayersKey;
                store.SeedValue(key, exe, "~ WIN7RTM RUNASADMIN");

                var target = EmulatorCatalog.Find("visualboy").BuildPlans(context).Single(p => p.IsRegistry);
                var result = new TargetResult();
                RegistryApplier.Apply(target, context, false, false, box.Paths.BackupsDir, store, "visualboy", result);

                Assert.Equal(TargetAction.Unchanged, result.Action);
                Assert.Empty(store.Writes);
                Assert.Empty(store.Backups);
            }
        }

        [Fact]
        public void AppCompat_flags_create_value_when_missing()
        {
            using (var box = new TempLaunchBox())
            {
                var context = ContextWithBox(box);
                var store = new FakeRegistryStore();
                store.EnsureKey(EmulatorCatalog.AppCompatLayersKey);
                var exe = System.IO.Path.Combine(box.Root, @"Emuladores\SEGA\Fusion.exe");

                var target = EmulatorCatalog.Find("fusion").BuildPlans(context).Single(p => p.IsRegistry);
                var result = new TargetResult();
                RegistryApplier.Apply(target, context, false, false, box.Paths.BackupsDir, store, "fusion", result);

                Assert.Equal(TargetAction.Update, result.Action);
                Assert.Equal("WIN7RTM", store.Peek(EmulatorCatalog.AppCompatLayersKey, exe).StringValue);
                Assert.Single(store.Backups);
            }
        }

        [Fact]
        public void Contains_flag_matches_whole_tokens_only()
        {
            Assert.True(RegistryApplier.ContainsFlag("~ RUNASADMIN WIN7RTM", "WIN7RTM"));
            Assert.True(RegistryApplier.ContainsFlag("WIN7RTM", "win7rtm"));
            Assert.False(RegistryApplier.ContainsFlag("~ WIN7RTMX", "WIN7RTM"));
            Assert.False(RegistryApplier.ContainsFlag("", "WIN7RTM"));
        }
    }
}
