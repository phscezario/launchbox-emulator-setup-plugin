using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using EmulatorSetup.Core.Paths;
using Unbroken.LaunchBox.Plugins;

namespace EmulatorSetup.Plugin.MenuItems
{
    /// <summary>
    /// Base class for the plugin's LaunchBox / Big Box Tools menu entries.
    /// Captions are resolved through LocaleManager at the moment LaunchBox
    /// asks for them so a language change applies on the next start.
    /// </summary>
    public abstract class MenuItemBase : ISystemMenuItemPlugin
    {
        private static readonly ConcurrentDictionary<string, Image> IconCache = new ConcurrentDictionary<string, Image>(StringComparer.OrdinalIgnoreCase);

        public abstract string Caption { get; }

        public virtual bool ShowInLaunchBox => true;

        public virtual bool ShowInBigBox => true;

        public virtual bool AllowInBigBoxWhenLocked => false;

        public Image IconImage
        {
            get
            {
                try
                {
                    var paths = LaunchBoxPaths.DiscoverFromBaseDirectory();
                    if (paths == null)
                    {
                        return null;
                    }

                    var iconPath = Path.Combine(paths.ImagesDir, "ico.png");
                    if (IconCache.TryGetValue(iconPath, out var cached))
                    {
                        return cached;
                    }

                    if (!File.Exists(iconPath))
                    {
                        return null;
                    }

                    using (var stream = new FileStream(iconPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var copy = new MemoryStream())
                    {
                        stream.CopyTo(copy);
                        copy.Position = 0;
                        var image = Image.FromStream(copy);
                        IconCache[iconPath] = image;
                        return image;
                    }
                }
                catch
                {
                    return null;
                }
            }
        }

        public abstract void OnSelected();
    }
}
