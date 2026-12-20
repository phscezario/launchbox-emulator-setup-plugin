using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Logging;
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
                    if (!File.Exists(iconPath))
                    {
                        return null;
                    }

                    // Return an independent bitmap per call: LaunchBox may
                    // dispose the image it receives, and each menu item must
                    // own its copy. Copy pixels out of the stream-backed image
                    // so the returned bitmap does not depend on the stream.
                    using (var stream = new FileStream(iconPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var decoded = Image.FromStream(stream))
                    {
                        return new Bitmap(decoded);
                    }
                }
                catch
                {
                    return null;
                }
            }
        }

        protected static void ReportError(string caption, Exception exception)
        {
            try
            {
                var paths = LaunchBoxPaths.DiscoverFromBaseDirectory();
                if (paths != null)
                {
                    new SetupLog(paths.LogsDir).Error("Menu action failed (" + caption + ")", exception);
                }
            }
            catch
            {
            }

            MessageBox.Show(
                LocaleManager.Get("message.error", exception == null ? string.Empty : exception.Message),
                caption,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }

        public abstract void OnSelected();
    }
}
