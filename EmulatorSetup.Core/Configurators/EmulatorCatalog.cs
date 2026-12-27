using System;
using System.Collections.Generic;
using System.IO;
using EmulatorSetup.Core.Engine;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Models;

namespace EmulatorSetup.Core.Configurators
{
    /// <summary>
    /// The registry of every emulator this plugin knows about, including the
    /// legacy emulators whose executables may appear later. Only emulators that
    /// are registered in LaunchBox AND present on disk are configured by default.
    /// </summary>
    public static class EmulatorCatalog
    {
        public const string AppCompatLayersKey = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
        public const string Win7RtmFlag = "WIN7RTM";

        // System folders below romm\roms, matching the layout of \\Server-ByakkoKa\roms
        // (mirrored locally under Roms\romm\roms). Primary folder first.
        private static readonly Dictionary<string, string[]> RommSubfoldersByKey =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                { "visualpinball", new[] { "Pinball" } },
                { "rpcs3", new[] { "PS3" } },
                { "psvita", new[] { "PSVita" } },
                { "retroarch", Array.Empty<string>() },
                { "yuzu", new[] { "Switch" } },
                { "teknoparrot", new[] { "TaitoX" } },
                { "cemu", new[] { "WiiU" } },
                { "xemu", new[] { "Xbox" } },
                { "xenia", new[] { "Xbox360" } },
                { "citra", new[] { "3DS" } },
                { "dolphin", new[] { "Gamecube", "Wii" } },
                { "epsxe", new[] { "PS1" } },
                { "flycast", new[] { "Dreamcast", "Naomi", "Atomiswave" } },
                { "fusion", new[] { "MegaDrive", "MasterSystem", "GameGear", "Sega32X" } },
                {
                    "mame", new[]
                    {
                        "ArcadeClassics", "ArcadeHacks", "ArcadeMisc", "Cave", "CPS",
                        "NeoGeo", "Naomi", "Atomiswave", "Model2", "STV", "System22"
                    }
                },
                { "melonds", new[] { "NDS" } },
                { "oswan", new[] { "WonderSwan" } },
                { "pcsx2", new[] { "PS2" } },
                { "ppsspp", new[] { "PSP" } },
                { "project64", new[] { "N64" } },
                { "ssf", new[] { "Saturn" } },
                { "virtualnes", new[] { "NES" } },
                { "visualboy", new[] { "GBA", "GB", "GBC" } },
                { "yabause", new[] { "Saturn" } }
            };

        private static readonly Lazy<List<EmulatorDefinition>> Definitions = new Lazy<List<EmulatorDefinition>>(BuildCatalog);

        public static IReadOnlyList<EmulatorDefinition> All => Definitions.Value;

        public static EmulatorDefinition Find(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return null;
            }

            foreach (var definition in All)
            {
                if (string.Equals(definition.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return definition;
                }
            }

            return null;
        }

        public static string GetDisplayName(EmulatorDefinition definition)
        {
            if (definition == null)
            {
                return string.Empty;
            }

            return LocaleManager.GetOrDefault("emulator." + definition.Key + ".name", definition.DisplayName);
        }

        private static List<EmulatorDefinition> BuildCatalog()
        {
            var list = new List<EmulatorDefinition>
            {
                Def("visualpinball", "Visual Pinball", "visualpinball", VisualPinball,
                    new[] { "Visual Pinball" },
                    new[]
                    {
                        @"Emuladores\Pinball\VPinballX64.exe",
                        @"Emuladores\Pinball\VPinballX.exe",
                        @"Emuladores\Pinball\VPinball995.exe",
                        @"Emuladores\Pinball\VPinball.exe"
                    },
                    new[] { "note.visualpinball.vpinmame", "note.visualpinball.plugins" }),

                Def("rpcs3", "RPCS3", "rpcs3", Rpcs3,
                    new[] { "RPCS3" },
                    new[] { @"Emuladores\PS3\rpcs3.exe", @"Apps\EmulatorExtensions\ps3\Ps3Wrapper.exe" }),

                Def("psvita", "Vita3K (PSVita)", "psvita", Psvita,
                    new[] { "Vita3K" },
                    new[] { @"Emuladores\PSVita\Vita3K.exe", @"Apps\EmulatorExtensions\psvita\Vita3KWrapper.exe" }),

                Def("retroarch", "RetroArch", null, null,
                    new[] { "RetroArch" },
                    new[] { @"Emuladores\RetroArch\retroarch.exe" }),

                Def("yuzu", "yuzu (Switch)", "yuzu", Yuzu,
                    new[] { "Yuzu" },
                    new[] { @"Emuladores\Switch\yuzu.exe" }),

                Def("teknoparrot", "TeknoParrot (Taito X)", "teknoparrot", TeknoParrot,
                    new[] { "TeknoParrot" },
                    new[] { @"Emuladores\TaitoX\TeknoParrotUi.exe", @"Apps\EmulatorExtensions\teknoParrot\TeknoParrotWrapper.exe" }),

                Def("cemu", "Cemu (Wii U)", "cemu", Cemu,
                    new[] { "Cemu" },
                    new[] { @"Emuladores\WiiU\Cemu.exe" }),

                Def("xemu", "xemu (Xbox)", "xemu", Xemu,
                    new[] { "Xemu" },
                    new[] { @"Emuladores\Xbox\xemu.exe" }),

                Def("xenia", "Xenia (Xbox 360)", "xenia", Xenia,
                    new[] { "Xenia" },
                    new[] { @"Emuladores\Xbox360\xenia_canary.exe", @"Emuladores\Xbox360\xenia.exe" }),

                Def("citra", "Citra (3DS)", "citra", Citra,
                    new[] { "Citra" },
                    new[] { @"Emuladores\3DS\nightly\citra-qt.exe", @"Emuladores\3DS\citra-qt.exe" }),

                Def("dolphin", "Dolphin (GameCube/Wii)", "dolphin", Dolphin,
                    new[] { "Dolphin" },
                    new[] { @"Emuladores\GameCube&Wii\Dolphin.exe" }),

                Def("epsxe", "ePSXe (PS1)", "epsxe", Epsxe,
                    new[] { "ePSXe" },
                    new[] { @"Emuladores\PS1\ePSXe.exe" }),

                Def("flycast", "Flycast (Dreamcast)", "flycast", Flycast,
                    new[] { "Flycast" },
                    new[] { @"Emuladores\Dreamcast\flycast.exe" }),

                Def("fusion", "Kega Fusion (SEGA)", "fusion", Fusion,
                    new[] { "Kega Fusion" },
                    new[] { @"Emuladores\SEGA\Fusion.exe" }),

                Def("mame", "MAME (Arcade)", "mame", Mame,
                    new[] { "MAME" },
                    new[] { @"Emuladores\Arcade\mame.exe" }),

                Def("melonds", "melonDS (NDS)", "melonds", MelonDs,
                    new[] { "melonDS" },
                    new[] { @"Emuladores\NDS\melonDS.exe" }),

                Def("oswan", "Oswan (WonderSwan)", "oswan", Oswan,
                    new[] { "Oswan" },
                    new[] { @"Emuladores\WonderSwan\Oswan.exe" }),

                Def("pcsx2", "PCSX2 (PS2)", "pcsx2", Pcsx2,
                    new[] { "PCSX2" },
                    new[] { @"Emuladores\PS2\pcsx2.exe", @"Emuladores\PS2\pcsx2-qtx64.exe" }),

                Def("ppsspp", "PPSSPP (PSP)", "ppsspp", Ppsspp,
                    new[] { "PPSSPP" },
                    new[] { @"Emuladores\PSP\PPSSPPWindows64.exe", @"Emuladores\PSP\PPSSPPWindows.exe" }),

                Def("project64", "Project64 (N64)", "project64", Project64,
                    new[] { "Project64" },
                    new[] { @"Emuladores\N64\Project64.exe" }),

                Def("ssf", "SSF (Sega Saturn)", "ssf", Ssf,
                    new[] { "SSF" },
                    new[] { @"Emuladores\SegaSaturn\SSF.exe" }),

                Def("virtualnes", "VirtuaNES (NES)", "virtualnes", VirtualNes,
                    new[] { "VirtuaNES", "VirtualNES" },
                    new[] { @"Emuladores\NES\VirtuaNES.exe" }),

                Def("visualboy", "VisualBoyAdvance-M (GBA)", "visualboy", VisualBoy,
                    new[] { "VisualBoyAdvance" },
                    new[] { @"Emuladores\GBA\visualboyadvance-m.exe", @"Emuladores\GBA\VisualBoyAdvance.exe" }),

                Def("yabause", "Yabause (Sega Saturn)", "yabause", Yabause,
                    new[] { "Yabause" },
                    new[] { @"Emuladores\SegaSaturn\_Yabause\yabause.exe" })
            };

            return list;
        }

        private static EmulatorDefinition Def(
            string key,
            string displayName,
            string templateFolder,
            Func<SetupContext, IEnumerable<TargetPlan>> buildPlans,
            string[] registrationTitles,
            string[] executableCandidates,
            string[] noteKeys = null)
        {
            var subfolders = RommSubfoldersByKey.TryGetValue(key, out var mapped) && mapped != null
                ? mapped
                : Array.Empty<string>();

            return new EmulatorDefinition
            {
                Key = key,
                DisplayName = displayName,
                TemplateFolder = templateFolder,
                BuildPlans = buildPlans,
                RegistrationTitles = new List<string>(registrationTitles ?? Array.Empty<string>()),
                ExecutableCandidates = new List<string>(executableCandidates ?? Array.Empty<string>()),
                NoteKeys = new List<string>(noteKeys ?? Array.Empty<string>()),
                RommSubfolder = subfolders.Length > 0 ? subfolders[0] : string.Empty,
                RommSubfolders = new List<string>(subfolders)
            };
        }

        // ---------------------------------------------------------------- targets

        private static TargetPlan FileTarget(
            SetupContext context,
            string planId,
            string displayTarget,
            string targetPath,
            string templatePath,
            bool partialTemplate = false)
        {
            return new TargetPlan
            {
                PlanId = planId,
                DisplayTarget = displayTarget,
                TargetPath = targetPath,
                TemplatePath = templatePath,
                PartialTemplate = partialTemplate
            };
        }

        private static TargetPlan InlineTarget(SetupContext context, string planId, string displayTarget, string targetPath, string inlineSeed, bool seedOnly)
        {
            return new TargetPlan
            {
                PlanId = planId,
                DisplayTarget = displayTarget,
                TargetPath = targetPath,
                InlineSeed = inlineSeed,
                SeedOnly = seedOnly
            };
        }

        private static TargetPlan RegistryTemplateTarget(string planId, string displayTarget, string rootSubKey, string backupName, string templatePath)
        {
            return new TargetPlan
            {
                PlanId = planId,
                DisplayTarget = displayTarget,
                TargetPath = rootSubKey,
                Registry = new RegistryPlan
                {
                    RootSubKey = rootSubKey,
                    BackupName = backupName,
                    TemplatePath = templatePath,
                    SeedAllWhenRootMissing = true
                }
            };
        }

        private static TargetPlan AppCompatTarget(SetupContext context, string planId, string executableRelativePath, string flag)
        {
            var exePath = context.ResolveTarget(executableRelativePath);
            var plan = new RegistryPlan
            {
                RootSubKey = AppCompatLayersKey,
                BackupName = "AppCompatLayers",
                SeedAllWhenRootMissing = false,
                MergeFlags = true,
                TemplatePath = string.Empty,
                Sections = new List<RegSectionPlan>
                {
                    new RegSectionPlan
                    {
                        SubKey = AppCompatLayersKey,
                        Values = new List<RegistryValuePlan>
                        {
                            new RegistryValuePlan
                            {
                                SubKey = AppCompatLayersKey,
                                Name = exePath,
                                Kind = RegValueKind.String,
                                StringData = flag,
                                Managed = true
                            }
                        }
                    }
                }
            };

            return new TargetPlan
            {
                PlanId = planId,
                DisplayTarget = @"HKCU\" + AppCompatLayersKey,
                TargetPath = exePath,
                Registry = plan
            };
        }

        private static IEnumerable<TargetPlan> ForEachTemplateFile(
            SetupContext context,
            string templateFolder,
            string targetRootRelative,
            Func<string, string> displayForSubPath,
            Func<string, string> planIdForSubPath)
        {
            var prefix = templateFolder.TrimEnd('/') + "/";
            foreach (var rel in context.Templates.ListFiles(templateFolder))
            {
                if (!rel.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var sub = rel.Substring(prefix.Length);
                var targetRelative = targetRootRelative.TrimEnd('\\') + "\\" + sub.Replace('/', '\\');
                yield return FileTarget(
                    context,
                    planIdForSubPath(sub),
                    displayForSubPath(sub),
                    context.ResolveTarget(targetRelative),
                    rel);
            }
        }

        // ----------------------------------------------------------- configurators

        private static IEnumerable<TargetPlan> Cemu(SetupContext c)
        {
            yield return FileTarget(c, "cemu.settings", @"Emuladores\WiiU\settings.xml",
                c.ResolveTarget(@"Emuladores\WiiU\settings.xml"), "cemu/settings.xml");
        }

        private static IEnumerable<TargetPlan> Citra(SetupContext c)
        {
            yield return FileTarget(c, "citra.qt-config", @"%APPDATA%\Citra\config\qt-config.ini",
                c.AppData("Citra", "config", "qt-config.ini"), "citra/qt-config.ini");
        }

        private static IEnumerable<TargetPlan> Dolphin(SetupContext c)
        {
            // Dolphin keeps its configuration in Documents\Dolphin Emulator.
            // The whole Config tree from Templates\dolphin\Config is seeded.
            const string prefix = "dolphin/";
            foreach (var rel in c.Templates.ListFiles("dolphin"))
            {
                if (!rel.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var sub = rel.Substring(prefix.Length);
                var subWindows = sub.Replace('/', '\\');
                yield return FileTarget(
                    c,
                    "dolphin." + sub,
                    @"%USERPROFILE%\Documents\Dolphin Emulator\" + subWindows,
                    c.Documents("Dolphin Emulator", subWindows),
                    rel);
            }
        }

        private static IEnumerable<TargetPlan> Epsxe(SetupContext c)
        {
            yield return RegistryTemplateTarget("epsxe.registry", @"HKCU\Software\epsxe",
                @"Software\epsxe", "epsxe", "epsxe/epsxe.reg");
        }

        private static IEnumerable<TargetPlan> Flycast(SetupContext c)
        {
            yield return FileTarget(c, "flycast.emucfg", @"Emuladores\Dreamcast\emu.cfg",
                c.ResolveTarget(@"Emuladores\Dreamcast\emu.cfg"), "flycast/emu.cfg");

            var folder = "flycast/" + c.InputSuffix;
            var prefix = folder + "/";
            foreach (var rel in c.Templates.ListFiles(folder))
            {
                if (!rel.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var sub = rel.Substring(prefix.Length);
                var subWindows = sub.Replace('/', '\\');
                yield return FileTarget(c, "flycast.mapping." + sub,
                    @"Emuladores\Dreamcast\mappings\" + subWindows,
                    c.ResolveTarget(@"Emuladores\Dreamcast\mappings\" + subWindows),
                    rel);
            }
        }

        private static IEnumerable<TargetPlan> Fusion(SetupContext c)
        {
            yield return FileTarget(c, "fusion.ini", @"Emuladores\SEGA\Fusion.ini",
                c.ResolveTarget(@"Emuladores\SEGA\Fusion.ini"), "fusion/Fusion.ini." + c.InputSuffix);
            yield return AppCompatTarget(c, "fusion.appcompat", @"Emuladores\SEGA\Fusion.exe", Win7RtmFlag);
        }

        private static IEnumerable<TargetPlan> Mame(SetupContext c)
        {
            yield return FileTarget(c, "mame.ini", @"Emuladores\Arcade\mame.ini",
                c.ResolveTarget(@"Emuladores\Arcade\mame.ini"), "mame/mame.ini");

            var folder = "mame/" + c.InputSuffix;
            var prefix = folder + "/";
            foreach (var rel in c.Templates.ListFiles(folder))
            {
                if (!rel.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var sub = rel.Substring(prefix.Length);
                var subWindows = sub.Replace('/', '\\');
                yield return FileTarget(c, "mame.cfg." + sub,
                    @"Emuladores\Arcade\cfg\" + subWindows,
                    c.ResolveTarget(@"Emuladores\Arcade\cfg\" + subWindows),
                    rel);
            }
        }

        private static IEnumerable<TargetPlan> MelonDs(SetupContext c)
        {
            yield return FileTarget(c, "melonds.player1", @"Emuladores\NDS\melonDS.ini",
                c.ResolveTarget(@"Emuladores\NDS\melonDS.ini"), "melonds/melonDS.1.ini");
            yield return FileTarget(c, "melonds.player2", @"Emuladores\NDS\_Player2\melonDS.ini",
                c.ResolveTarget(@"Emuladores\NDS\_Player2\melonDS.ini"), "melonds/melonDS.2.ini");
        }

        private static IEnumerable<TargetPlan> Oswan(SetupContext c)
        {
            yield return FileTarget(c, "oswan.ini", @"Emuladores\WonderSwan\Oswan.ini",
                c.ResolveTarget(@"Emuladores\WonderSwan\Oswan.ini"), "oswan/Oswan.ini." + c.InputSuffix);
        }

        private static IEnumerable<TargetPlan> Pcsx2(SetupContext c)
        {
            yield return FileTarget(c, "pcsx2.ini", @"Emuladores\PS2\inis\PCSX2.ini",
                c.ResolveTarget(@"Emuladores\PS2\inis\PCSX2.ini"), "pcsx2/PCSX2.ini");
        }

        private static IEnumerable<TargetPlan> Ppsspp(SetupContext c)
        {
            yield return FileTarget(c, "ppsspp.ini", @"Emuladores\PSP\memstick\PSP\SYSTEM\ppsspp.ini",
                c.ResolveTarget(@"Emuladores\PSP\memstick\PSP\SYSTEM\ppsspp.ini"), "ppsspp/ppsspp.ini");
            yield return FileTarget(c, "ppsspp.controls", @"Emuladores\PSP\memstick\PSP\SYSTEM\controls.ini",
                c.ResolveTarget(@"Emuladores\PSP\memstick\PSP\SYSTEM\controls.ini"), "ppsspp/controls.ini");
        }

        private static IEnumerable<TargetPlan> Project64(SetupContext c)
        {
            yield return FileTarget(c, "project64.gliden64",
                @"Emuladores\N64\Plugin\GFX\GLideN64\GLideN64.ini",
                c.ResolveTarget(@"Emuladores\N64\Plugin\GFX\GLideN64\GLideN64.ini"),
                "project64/GLideN64.ini");
            yield return FileTarget(c, "project64.nrage", @"Emuladores\N64\Config\NRage.ini",
                c.ResolveTarget(@"Emuladores\N64\Config\NRage.ini"), "project64/NRage.ini");
            yield return FileTarget(c, "project64.cfg", @"Emuladores\N64\Config\Project64.cfg",
                c.ResolveTarget(@"Emuladores\N64\Config\Project64.cfg"), "project64/Project64.cfg");
        }

        private static IEnumerable<TargetPlan> Psvita(SetupContext c)
        {
            yield return FileTarget(c, "psvita.config", @"Emuladores\PSVita\portable\config.yml",
                c.ResolveTarget(@"Emuladores\PSVita\portable\config.yml"), "psvita/config.yml");
            const string wrapperSeed = "{\r\n  \"ScePfsSource\": \"\"\r\n}\r\n";
            yield return InlineTarget(c, "psvita.wrapper", @"Apps\EmulatorExtensions\psvita\wrapper.json",
                c.ResolveTarget(@"Apps\EmulatorExtensions\psvita\wrapper.json"), wrapperSeed, seedOnly: true);
        }

        private static IEnumerable<TargetPlan> Rpcs3(SetupContext c)
        {
            yield return FileTarget(c, "rpcs3.vfs", @"Emuladores\PS3\config\vfs.yml",
                c.ResolveTarget(@"Emuladores\PS3\config\vfs.yml"), "rpcs3/vfs.yml");
        }

        private static IEnumerable<TargetPlan> Ssf(SetupContext c)
        {
            yield return FileTarget(c, "ssf.ini", @"Emuladores\SegaSaturn\SSF.ini",
                c.ResolveTarget(@"Emuladores\SegaSaturn\SSF.ini"), "ssf/SSF.ini." + c.InputSuffix);
        }

        private static IEnumerable<TargetPlan> TeknoParrot(SetupContext c)
        {
            var folder = "teknoparrot/" + c.InputSuffix;
            var prefix = folder + "/";
            foreach (var rel in c.Templates.ListFiles(folder))
            {
                if (!rel.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var sub = rel.Substring(prefix.Length);
                var subWindows = sub.Replace('/', '\\');
                yield return FileTarget(c, "teknoparrot.profile." + sub,
                    @"Emuladores\TaitoX\UserProfiles\" + subWindows,
                    c.ResolveTarget(@"Emuladores\TaitoX\UserProfiles\" + subWindows),
                    rel);
            }
        }

        private static IEnumerable<TargetPlan> VirtualNes(SetupContext c)
        {
            yield return FileTarget(c, "virtualnes.ini", @"Emuladores\NES\VirtuaNES.ini",
                c.ResolveTarget(@"Emuladores\NES\VirtuaNES.ini"), "virtualnes/VirtuaNES.ini");
        }

        private static IEnumerable<TargetPlan> VisualBoy(SetupContext c)
        {
            yield return FileTarget(c, "visualboy.vbam", @"%LOCALAPPDATA%\visualboyadvance-m\vbam.ini",
                c.LocalAppData("visualboyadvance-m", "vbam.ini"), "visualboy/vbam.ini");
            yield return FileTarget(c, "visualboy.vba1", @"Emuladores\GBA\vba1.ini",
                c.ResolveTarget(@"Emuladores\GBA\vba1.ini"), "visualboy/vba1.ini");
            yield return FileTarget(c, "visualboy.vba2", @"Emuladores\GBA\vba2.ini",
                c.ResolveTarget(@"Emuladores\GBA\vba2.ini"), "visualboy/vba2.ini");
            yield return AppCompatTarget(c, "visualboy.appcompat", @"Emuladores\GBA\visualboyadvance-m.exe", Win7RtmFlag);
        }

        private static IEnumerable<TargetPlan> VisualPinball(SetupContext c)
        {
            // VPX 10.8 reads VPinballX.ini from the install folder when a portable
            // ini exists, otherwise from %APPDATA%\VPinballX (mirrors xemu).
            var portableIni = c.ResolveTarget(@"Emuladores\Pinball\VPinballX.ini");
            var isPortable = File.Exists(portableIni);
            yield return FileTarget(c, "visualpinball.ini",
                isPortable ? @"Emuladores\Pinball\VPinballX.ini" : @"%APPDATA%\VPinballX\VPinballX.ini",
                isPortable ? portableIni : c.AppData("VPinballX", "VPinballX.ini"),
                "visualpinball/VPinballX.ini",
                partialTemplate: true);

            // VPinMAME globals: only the path values with tokens are managed;
            // non-path globals and per-game keys are never touched.
            yield return RegistryTemplateTarget("visualpinball.vpinmame",
                @"HKCU\Software\Freeware\Visual PinMame\globals",
                @"Software\Freeware\Visual PinMame\globals", "vpinmame", "visualpinball/vpinmame.reg");

            // Legacy DX9 registry target kept for older VPX versions.
            yield return RegistryTemplateTarget("visualpinball.registry",
                @"HKCU\SOFTWARE\Visual Pinball\DX9\Player",
                @"SOFTWARE\Visual Pinball\DX9\Player", "visualpinball", "visualpinball/vp-config.reg");
        }

        private static IEnumerable<TargetPlan> Xemu(SetupContext c)
        {
            var portable = c.ResolveTarget(@"Emuladores\Xbox\xemu.toml");
            var isPortable = File.Exists(portable);
            yield return FileTarget(c, "xemu.toml",
                isPortable ? @"Emuladores\Xbox\xemu.toml" : @"%APPDATA%\xemu\xemu\xemu.toml",
                isPortable ? portable : c.AppData("xemu", "xemu", "xemu.toml"),
                "xemu/xemu.toml");
        }

        private static IEnumerable<TargetPlan> Xenia(SetupContext c)
        {
            var portableConfig = c.ResolveTarget(@"Emuladores\Xbox360\xenia-canary.config.toml");
            var portableMarker = c.ResolveTarget(@"Emuladores\Xbox360\portable.txt");
            var isPortable = File.Exists(portableConfig) || File.Exists(portableMarker);
            yield return FileTarget(c, "xenia.config",
                isPortable ? @"Emuladores\Xbox360\xenia-canary.config.toml" : @"%USERPROFILE%\Documents\Xenia\xenia.config.toml",
                isPortable ? portableConfig : c.Documents("Xenia", "xenia.config.toml"),
                "xenia/xenia.config.toml");
        }

        private static IEnumerable<TargetPlan> Yabause(SetupContext c)
        {
            yield return FileTarget(c, "yabause.ini", @"%LOCALAPPDATA%\yabause\yabause.ini",
                c.LocalAppData("yabause", "yabause.ini"), "yabause/yabause.ini." + c.InputSuffix);
        }

        private static IEnumerable<TargetPlan> Yuzu(SetupContext c)
        {
            yield return FileTarget(c, "yuzu.qt-config", @"%APPDATA%\yuzu\config\qt-config.ini",
                c.AppData("yuzu", "config", "qt-config.ini"), "yuzu/qt-config.ini");

            foreach (var folder in new[] { "custom", "input" })
            {
                var templateFolder = "yuzu/" + folder;
                var prefix = templateFolder + "/";
                foreach (var rel in c.Templates.ListFiles(templateFolder))
                {
                    if (!rel.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var sub = rel.Substring(prefix.Length);
                    var subWindows = sub.Replace('/', '\\');
                    yield return FileTarget(c, "yuzu." + folder + "." + sub,
                        @"%APPDATA%\yuzu\config\" + folder + "\\" + subWindows,
                        c.AppData("yuzu", "config", folder, sub.Replace('/', '\\')),
                        rel);
                }
            }
        }
    }
}
