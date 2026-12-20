using System;
using System.Collections.Generic;
using System.IO;

namespace EmulatorSetup.Core.Tools
{
    public enum VendorInstallerKind
    {
        Exe,
        Msi
    }

    public sealed class VendorItem
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public VendorInstallerKind Kind { get; set; } = VendorInstallerKind.Exe;
    }

    public sealed class VendorItemStatus
    {
        public VendorItem Item { get; set; }
        public string FilePath { get; set; } = string.Empty;
        public bool Exists { get; set; }
    }

    /// <summary>
    /// Fixed catalogs mirroring the old _dependencias.bat, _portais.bat and
    /// _joystick.bat scripts. Files are never downloaded or shipped by the
    /// plugin: the user drops them into PluginFolder\Vendor.
    /// </summary>
    public static class VendorCatalog
    {
        public static readonly IReadOnlyList<VendorItem> Dependencies = new List<VendorItem>
        {
            Exe("vcredist2005_x86", "Visual C++ 2005 Redistributable (x86)", "vcredist2005_x86.exe"),
            Exe("vcredist2005_x64", "Visual C++ 2005 Redistributable (x64)", "vcredist2005_x64.exe"),
            Exe("vcredist2008_x86", "Visual C++ 2008 Redistributable (x86)", "vcredist2008_x86.exe"),
            Exe("vcredist2008_x64", "Visual C++ 2008 Redistributable (x64)", "vcredist2008_x64.exe"),
            Exe("vcredist2010_x86", "Visual C++ 2010 Redistributable (x86)", "vcredist2010_x86.exe"),
            Exe("vcredist2010_x64", "Visual C++ 2010 Redistributable (x64)", "vcredist2010_x64.exe"),
            Exe("vcredist2012_x86", "Visual C++ 2012 Redistributable (x86)", "vcredist2012_x86.exe"),
            Exe("vcredist2012_x64", "Visual C++ 2012 Redistributable (x64)", "vcredist2012_x64.exe"),
            Exe("vcredist2013_x86", "Visual C++ 2013 Redistributable (x86)", "vcredist2013_x86.exe"),
            Exe("vcredist2013_x64", "Visual C++ 2013 Redistributable (x64)", "vcredist2013_x64.exe"),
            Exe("vcredist2015_2022_x86", "Visual C++ 2015-2022 Redistributable (x86)", "vcredist2015_2017_2019_2022_x86.exe"),
            Exe("vcredist2015_2022_x64", "Visual C++ 2015-2022 Redistributable (x64)", "vcredist2015_2017_2019_2022_x64.exe"),
            Exe("directx_jun2010", "DirectX End-User Runtime (June 2010)", "directx_Jun2010_redist.exe"),
            Exe("dotnet_sdk_3_1", ".NET SDK 3.1.426 (x64)", "dotnet-sdk-3.1.426-win-x64.exe"),
            Exe("dotnet_sdk_6_0", ".NET SDK 6.0.413 (x64)", "dotnet-sdk-6.0.413-win-x64.exe")
        };

        public static readonly IReadOnlyList<VendorItem> Portals = new List<VendorItem>
        {
            Exe("steam", "Steam", "SteamSetup.exe"),
            Msi("epic", "Epic Games Store", "EpicInstaller.msi"),
            Exe("battlenet", "Battle.net", "Battle.net-Setup.exe"),
            Exe("amazon", "Amazon Games", "AmazonGamesSetup.exe"),
            Exe("ubisoft", "Ubisoft Connect", "UbisoftConnectInstaller.exe"),
            Exe("gog", "GOG Galaxy", "GOG_Galaxy_2.0.exe"),
            Exe("ea", "EA app", "EAappInstaller.exe"),
            Exe("legacy", "Legacy Games", "legacy-games-launcher.exe"),
            Exe("rockstar", "Rockstar Games Launcher", "Rockstar-Games-Launcher.exe")
        };

        public static readonly IReadOnlyList<VendorItem> ControllerDrivers = new List<VendorItem>
        {
            Exe("vigembus", "ViGEmBus driver", "ViGEmBus_1.21.442_x64_x86_arm64.exe"),
            Exe("hidhide", "HidHide", "HidHide_1.2.128_x64.exe")
        };

        public static VendorItem FindDependency(string id)
        {
            foreach (var item in Dependencies)
            {
                if (string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return item;
                }
            }

            return null;
        }

        public static VendorItem FindPortal(string id)
        {
            foreach (var item in Portals)
            {
                if (string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return item;
                }
            }

            return null;
        }

        private static VendorItem Exe(string id, string name, string fileName)
        {
            return new VendorItem
            {
                Id = id,
                Name = name,
                FileName = fileName,
                Kind = VendorInstallerKind.Exe
            };
        }

        private static VendorItem Msi(string id, string name, string fileName)
        {
            return new VendorItem
            {
                Id = id,
                Name = name,
                FileName = fileName,
                Kind = VendorInstallerKind.Msi
            };
        }
    }
}
