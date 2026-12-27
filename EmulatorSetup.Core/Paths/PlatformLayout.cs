using System;
using System.Collections.Generic;

namespace EmulatorSetup.Core.Paths
{
    /// <summary>
    /// Maps LaunchBox platform names to the folder names used below the ROM root.
    /// Only used by the {{Platform:Name}} template token; templates normally use
    /// explicit folder names.
    /// </summary>
    public static class PlatformLayout
    {
        private static readonly Dictionary<string, string> Folders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "3DS", "3DS" }, { "Nintendo 3DS", "3DS" }, { "Citra", "3DS" },
            { "DS", "NDS" }, { "NDS", "NDS" }, { "Nintendo DS", "NDS" }, { "Nintendo DSi", "NDS" },
            { "N64", "N64" }, { "Nintendo 64", "N64" },
            { "NES", "NES" }, { "Nintendo Entertainment System", "NES" }, { "Famicom", "NES" },
            { "SNES", "SNES" }, { "Super Nintendo", "SNES" }, { "Super Nintendo Entertainment System", "SNES" }, { "Super Famicom", "SNES" },
            { "GB", "GB" }, { "Game Boy", "GB" },
            { "GBC", "GBC" }, { "Game Boy Color", "GBC" },
            { "GBA", "GBA" }, { "Game Boy Advance", "GBA" },
            { "GameCube", "Gamecube" }, { "Nintendo GameCube", "Gamecube" }, { "GC", "Gamecube" },
            { "Wii", "Wii" }, { "Nintendo Wii", "Wii" },
            { "Wii U", "WiiU" }, { "WiiU", "WiiU" }, { "Nintendo Wii U", "WiiU" },
            { "Switch", "Switch" }, { "Nintendo Switch", "Switch" }, { "Yuzu", "Switch" },
            { "PS1", "PS1" }, { "PlayStation", "PS1" }, { "Sony Playstation", "PS1" }, { "ePSXe", "PS1" },
            { "PS2", "PS2" }, { "PlayStation 2", "PS2" }, { "Sony Playstation 2", "PS2" },
            { "PS3", "PS3" }, { "PlayStation 3", "PS3" }, { "Sony Playstation 3", "PS3" }, { "RPCS3", "PS3" },
            { "PSP", "PSP" }, { "PlayStation Portable", "PSP" }, { "Sony PSP", "PSP" }, { "PPSSPP", "PSP" },
            { "PSVita", "PSVita" }, { "PS Vita", "PSVita" }, { "PlayStation Vita", "PSVita" }, { "Vita3K", "PSVita" },
            { "Saturn", "Saturn" }, { "Sega Saturn", "Saturn" }, { "SSF", "Saturn" }, { "Yabause", "Saturn" },
            { "Dreamcast", "Dreamcast" }, { "Sega Dreamcast", "Dreamcast" }, { "Flycast", "Dreamcast" },
            { "SEGA", "MegaDrive" }, { "Mega Drive", "MegaDrive" }, { "Genesis", "MegaDrive" }, { "Sega Genesis", "MegaDrive" }, { "Fusion", "MegaDrive" },
            { "Master System", "MasterSystem" }, { "Sega Master System", "MasterSystem" },
            { "Game Gear", "GameGear" }, { "Sega Game Gear", "GameGear" },
            { "32X", "Sega32X" }, { "Sega 32X", "Sega32X" },
            { "Arcade", "ArcadeClassics" }, { "MAME", "ArcadeClassics" }, { "FinalBurn Neo", "ArcadeClassics" },
            { "Arcade Classics", "ArcadeClassics" }, { "Arcade Hacks", "ArcadeHacks" },
            { "Arcade Misc", "ArcadeMisc" }, { "Miscellaneous", "ArcadeMisc" },
            { "Capcom Play System", "CPS" }, { "CPS", "CPS" }, { "Cave Arcade", "Cave" }, { "Cave", "Cave" },
            { "Sega Model 2", "Model2" }, { "Model 2", "Model2" }, { "Model2", "Model2" },
            { "ST-V", "STV" }, { "STV", "STV" }, { "Namco System 22", "System22" }, { "System 22", "System22" }, { "System22", "System22" },
            { "TaitoX", "TaitoX" }, { "Taito Type X", "TaitoX" }, { "TeknoParrot", "TaitoX" },
            { "Xbox", "Xbox" }, { "Microsoft Xbox", "Xbox" }, { "Xemu", "Xbox" },
            { "Xbox360", "Xbox360" }, { "Xbox 360", "Xbox360" }, { "Microsoft Xbox 360", "Xbox360" }, { "Xenia", "Xbox360" },
            { "WonderSwan", "WonderSwan" }, { "WonderSwan Color", "WonderSwan" }, { "Oswan", "WonderSwan" },
            { "Pinball", "Pinball" }, { "Visual Pinball", "Pinball" },
            { "NeoGeo", "NeoGeo" }, { "Neo Geo", "NeoGeo" },
            { "NeoGeoPocket", "NeoGeoPocket" }, { "Neo Geo Pocket", "NeoGeoPocket" }, { "Neo Geo Pocket Color", "NeoGeoPocket" },
            { "Atomiswave", "Atomiswave" }, { "Sammy Atomiswave", "Atomiswave" }, { "Naomi", "Naomi" }, { "Sega Naomi", "Naomi" },
            { "Windows Game Engine", "WindowsGameEngine" }, { "Windows Games", "WindowsGames" }, { "Windows Mugen", "WindowsMugen" },
        };

        public static string GetFolderName(string platform)
        {
            if (string.IsNullOrWhiteSpace(platform))
            {
                return string.Empty;
            }

            var key = platform.Trim();
            return Folders.TryGetValue(key, out var folder) ? folder : key;
        }
    }
}
