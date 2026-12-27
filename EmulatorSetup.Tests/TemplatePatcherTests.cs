using System;
using System.IO;
using System.Linq;
using EmulatorSetup.Core.Engine;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Patching;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Rendering;
using Xunit;

namespace EmulatorSetup.Tests
{
    public sealed class TemplatePatcherTests
    {
        private const string InstallRoot = @"C:\LaunchBoxRoot";
        private const string RomRoot = @"D:\RomRoot";

        private static SetupContext Context(string inputType = EmulatorInputTypes.Gamepad)
        {
            return new SetupContext
            {
                Paths = new LaunchBoxPaths(InstallRoot),
                Templates = new TemplateStore(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates")),
                RomRoot = RomRoot,
                InputType = inputType,
                PinballWidth = 1280,
                PinballHeight = 720
            };
        }

        [Fact]
        public void Ini_patch_updates_only_the_managed_key_and_preserves_comments_and_lf()
        {
            var context = Context();
            const string raw = "; template comment\n[General]\nrompath={{RomRoot}}\\ROMs\nKeep=template\n[Other]\nKey=1\n";
            const string existing = "; user comment\n[General]\nrompath=S:\\Jogos\\ROMS\\ROMs\nKeep=user\n[Other]\nKey=2\n";
            var rendered = context.Render(raw);

            var outcome = TemplatePatcher.Patch(existing, raw, rendered, context);

            Assert.Equal(
                "; user comment\n[General]\nrompath=D:\\RomRoot\\ROMs\nKeep=user\n[Other]\nKey=2\n",
                outcome.Text);
            Assert.Equal(1, outcome.ManagedFieldCount);
            var change = Assert.Single(outcome.Changes);
            Assert.Equal("[General] rompath", change.Location);
            Assert.Equal(@"S:\Jogos\ROMS\ROMs", change.OldValue);
            Assert.Equal(@"D:\RomRoot\ROMs", change.NewValue);
            Assert.Equal(0, outcome.InsertedFieldCount);
        }

        [Fact]
        public void Ini_keys_are_qualified_by_section_when_the_same_key_appears_twice()
        {
            var context = Context();
            const string raw = "[Alpha]\nx={{RomRoot}}\\A\n[Beta]\nx={{RomRoot}}\\B\n";
            const string existing = "[Alpha]\nx=S:\\Jogos\\ROMS\\A\n[Beta]\nx=S:\\Jogos\\ROMS\\B\n";
            var rendered = context.Render(raw);

            var outcome = TemplatePatcher.Patch(existing, raw, rendered, context);

            Assert.Equal("[Alpha]\nx=D:\\RomRoot\\A\n[Beta]\nx=D:\\RomRoot\\B\n", outcome.Text);
            Assert.Equal(2, outcome.Changes.Count);
            Assert.Equal(new[] { "[Alpha] x", "[Beta] x" }, outcome.Changes.Select(c => c.Location).ToArray());
        }

        [Fact]
        public void Missing_managed_ini_key_is_inserted_inside_its_existing_section()
        {
            var context = Context();
            const string raw = "[General]\nFirst=1\nrompath={{RomRoot}}\\ROMs\n\n[Other]\nSecond=2\n";
            const string existing = "[General]\nFirst=1\n\n[Other]\nSecond=2\n";
            var rendered = context.Render(raw);

            var outcome = TemplatePatcher.Patch(existing, raw, rendered, context);

            Assert.Equal("[General]\nFirst=1\nrompath=D:\\RomRoot\\ROMs\n\n[Other]\nSecond=2\n", outcome.Text);
            Assert.Equal(1, outcome.InsertedFieldCount);
            var change = Assert.Single(outcome.Changes);
            Assert.Equal("[General] rompath", change.Location);
            Assert.Equal(string.Empty, change.OldValue);
            Assert.Equal(@"D:\RomRoot\ROMs", change.NewValue);
        }

        [Fact]
        public void Missing_managed_ini_key_is_not_inserted_when_the_section_does_not_exist()
        {
            var context = Context();
            const string raw = "[General]\nrompath={{RomRoot}}\\ROMs\n";
            const string existing = "[Other]\nKeep=1\n";
            var rendered = context.Render(raw);

            var outcome = TemplatePatcher.Patch(existing, raw, rendered, context);

            Assert.Equal(existing, outcome.Text);
            Assert.Empty(outcome.Changes);
            Assert.Equal(0, outcome.InsertedFieldCount);
        }

        [Fact]
        public void Cemu_xml_patches_nested_entries_and_leaves_user_values_alone()
        {
            var context = Context();
            var raw = context.Templates.ReadText("cemu/settings.xml");
            var rendered = context.Render(raw);
            var existing =
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n" +
                "<content>\r\n" +
                "  <language>7</language>\r\n" +
                "  <mlc_path>D:/Jogos/_GAMEBOX/Emuladores/WiiU/mlc01</mlc_path>\r\n" +
                "  <GamePaths>\r\n" +
                "    <Entry>S:\\Jogos\\ROMS\\WiiU</Entry>\r\n" +
                "  </GamePaths>\r\n" +
                "</content>\r\n";

            var outcome = TemplatePatcher.Patch(existing, raw, rendered, context);

            Assert.Contains("<language>7</language>", outcome.Text);
            Assert.Contains("<mlc_path>C:/LaunchBoxRoot/Emuladores/WiiU/mlc01</mlc_path>", outcome.Text);
            Assert.Contains("<Entry>D:\\RomRoot\\WiiU</Entry>", outcome.Text);
            Assert.Equal(2, outcome.Changes.Count);
            Assert.Contains(outcome.Changes, c => c.Location == "content/mlc_path");
            Assert.Contains(outcome.Changes, c => c.Location == "content/GamePaths/Entry");
            Assert.DoesNotContain("\n", outcome.Text.Replace("\r\n", string.Empty));
        }

        [Fact]
        public void Missing_managed_xml_entry_is_not_inserted()
        {
            var context = Context();
            const string raw = "<content>\n  <mlc_path>{{InstallRoot}}/mlc</mlc_path>\n</content>\n";
            const string existing = "<content>\n  <language>7</language>\n</content>\n";
            var rendered = context.Render(raw);

            var outcome = TemplatePatcher.Patch(existing, raw, rendered, context);

            Assert.Equal(existing, outcome.Text);
            Assert.Empty(outcome.Changes);
        }

        [Fact]
        public void Rpcs3_yaml_repairs_the_games_mount_and_keeps_every_other_line()
        {
            var context = Context();
            var raw = context.Templates.ReadText("rpcs3/vfs.yml");
            var rendered = context.Render(raw);
            Assert.Contains("/games/: D:/RomRoot/PS3/", rendered);
            var existing = rendered.Replace("/games/: D:/RomRoot/PS3/", "/games/: S:/Jogos/ROMS/PS3/");

            var outcome = TemplatePatcher.Patch(existing, raw, rendered, context);

            Assert.Equal(rendered, outcome.Text);
            var change = Assert.Single(outcome.Changes);
            Assert.Equal("/games/:", change.Location);
            Assert.Equal("S:/Jogos/ROMS/PS3/", change.OldValue);
            Assert.Equal("D:/RomRoot/PS3/", change.NewValue);
        }

        [Fact]
        public void Xenia_toml_rebases_quoted_values_and_preserves_trailing_comments()
        {
            var context = Context();
            var raw = context.Templates.ReadText("xenia/xenia.config.toml");
            var rendered = context.Render(raw);
            var existing = rendered
                .Replace(
                    "content_root = \"C:/LaunchBoxRoot/Emuladores/Xbox360/content\"",
                    "content_root = \"D:/Jogos/_GAMEBOX/Emuladores/Xbox360/content\"")
                .Replace(
                    "storage_root = \"C:/LaunchBoxRoot/Emuladores/Xbox360/storage\"",
                    "storage_root = \"\"");
            Assert.NotEqual(rendered, existing);

            var outcome = TemplatePatcher.Patch(existing, raw, rendered, context);

            Assert.Equal(rendered, outcome.Text);
            Assert.Equal(2, outcome.Changes.Count);
            Assert.Equal(new[] { "[Storage] content_root", "[Storage] storage_root" }, outcome.Changes.Select(c => c.Location).ToArray());
            Assert.Contains("# Root path for guest content storage", outcome.Text);
            Assert.Contains("# Root path for persistent internal data storage", outcome.Text);
        }

        [Fact]
        public void Project64_gamepad_replaces_arcade_controller_lines_and_inserts_the_missing_key()
        {
            var context = Context(EmulatorInputTypes.Gamepad);
            var raw = context.Templates.ReadText("project64/Project64.cfg");
            var rendered = context.Render(raw);
            Assert.Contains("Controller Dll=Input\\PJ64_NRage.dll", rendered);
            Assert.Contains("Controller Dll Ver=N-Rage For Project64: 3.0.1.5664-2df3434", rendered);

            var existing = rendered
                .Replace("Controller Dll=Input\\PJ64_NRage.dll\r\n", string.Empty)
                .Replace("Controller Dll=Input\\PJ64_NRage.dll\n", string.Empty)
                .Replace(
                    "Controller Dll Ver=N-Rage For Project64: 3.0.1.5664-2df3434",
                    "Controller Dll Ver=Project64 input plugin: 3.0.1.5664-2df3434");
            Assert.DoesNotContain("Controller Dll=Input", existing);
            Assert.Contains("Controller Dll Ver=Project64 input plugin", existing);

            var outcome = TemplatePatcher.Patch(existing, raw, rendered, context);

            Assert.Contains("Controller Dll=Input\\PJ64_NRage.dll", outcome.Text);
            Assert.Contains("Controller Dll Ver=N-Rage For Project64: 3.0.1.5664-2df3434", outcome.Text);
            Assert.DoesNotContain("Project64 input plugin", outcome.Text);
            Assert.Contains("[Settings]", outcome.Text);
            Assert.Equal(2, outcome.Changes.Count);
        }

        [Fact]
        public void Project64_arcade_removes_stale_gamepad_controller_dll_line()
        {
            var context = Context(EmulatorInputTypes.Arcade);
            var raw = context.Templates.ReadText("project64/Project64.cfg");
            var rendered = context.Render(raw);
            Assert.Contains("Controller Dll Ver=Project64 input plugin: 3.0.1.5664-2df3434", rendered);
            Assert.DoesNotContain("Controller Dll=", rendered);

            var gamepadContext = Context(EmulatorInputTypes.Gamepad);
            var existing = gamepadContext.Render(raw);
            Assert.Contains("Controller Dll=Input\\PJ64_NRage.dll", existing);

            var outcome = TemplatePatcher.Patch(existing, raw, rendered, context);

            Assert.DoesNotContain("Controller Dll=", outcome.Text);
            Assert.Contains("Controller Dll Ver=Project64 input plugin: 3.0.1.5664-2df3434", outcome.Text);
            Assert.DoesNotContain("N-Rage", outcome.Text);
            Assert.Contains("Audio Dll Ver=Project64 audio plugin: 3.0.1.5664-2df3434", outcome.Text);
            Assert.Contains("Graphics Dll Ver=GLideN64 rev.c36ffa9", outcome.Text);
            Assert.Contains(
                outcome.Changes,
                c => c.Location == "[Plugin] Controller Dll" && c.NewValue.Length == 0);
        }

        [Fact]
        public void Visual_pinball_ini_patches_size_and_pinmame_path_and_keeps_user_settings()
        {
            var context = Context();
            var raw = context.Templates.ReadText("visualpinball/VPinballX.ini");
            var rendered = context.Render(raw);
            const string existing =
                "; user comment\r\n" +
                "[Player]\r\n" +
                "PlayfieldWidth = \r\n" +
                "PlayfieldHeight = \r\n" +
                "PlayfieldFullScreen = 1\r\n" +
                "\r\n" +
                "[Plugin.PinMAME]\r\n" +
                "Enable = \r\n" +
                "PinMAMEPath = \r\n" +
                "Cheat = \r\n" +
                "Sound = \r\n";

            var outcome = TemplatePatcher.Patch(existing, raw, rendered, context);

            Assert.Contains("; user comment\r\n", outcome.Text);
            Assert.Contains("PlayfieldWidth = 1280\r\n", outcome.Text);
            Assert.Contains("PlayfieldHeight = 720\r\n", outcome.Text);
            Assert.Contains("PlayfieldFullScreen = 1\r\n", outcome.Text);
            Assert.Contains(
                "PinMAMEPath = C:\\LaunchBoxRoot\\Emuladores\\Pinball\\VPinMAME\r\n",
                outcome.Text);
            Assert.Contains("Enable = \r\n", outcome.Text);
            Assert.Contains("Cheat = \r\n", outcome.Text);
            Assert.Contains("Sound = \r\n", outcome.Text);
            Assert.Equal(3, outcome.Changes.Count);
            Assert.Equal(
                new[] { "[Player] PlayfieldWidth", "[Player] PlayfieldHeight", "[Plugin.PinMAME] PinMAMEPath" },
                outcome.Changes.Select(c => c.Location).ToArray());
        }

        [Fact]
        public void Visual_pinball_ini_inserts_missing_managed_keys_in_existing_sections()
        {
            var context = Context();
            var raw = context.Templates.ReadText("visualpinball/VPinballX.ini");
            var rendered = context.Render(raw);
            const string existing =
                "[Player]\n" +
                "PlayfieldFullScreen = 1\n" +
                "[Plugin.PinMAME]\n" +
                "Enable = \n";

            var outcome = TemplatePatcher.Patch(existing, raw, rendered, context);

            Assert.Contains("PlayfieldWidth = 1280", outcome.Text);
            Assert.Contains("PlayfieldHeight = 720", outcome.Text);
            Assert.Contains(@"PinMAMEPath = C:\LaunchBoxRoot\Emuladores\Pinball\VPinMAME", outcome.Text);
            Assert.Contains("PlayfieldFullScreen = 1", outcome.Text);
            Assert.Contains("Enable = ", outcome.Text);
            Assert.Equal(3, outcome.InsertedFieldCount);
        }

        [Fact]
        public void Existing_file_matching_the_rendered_template_is_unchanged()
        {
            var context = Context();
            var raw = context.Templates.ReadText("cemu/settings.xml");
            var rendered = context.Render(raw);

            var outcome = TemplatePatcher.Patch(rendered, raw, rendered, context);

            Assert.Equal(rendered, outcome.Text);
            Assert.Empty(outcome.Changes);
            Assert.Equal(0, outcome.InsertedFieldCount);
        }
    }
}
