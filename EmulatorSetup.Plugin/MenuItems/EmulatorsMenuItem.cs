using System;
using System.Windows.Forms;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.UI;
using Unbroken.LaunchBox.Plugins;

namespace EmulatorSetup.Plugin.MenuItems
{
    /// <summary>
    /// Tools menu entry "Gamebox: Emulators": lists every known emulator and
    /// opens the per-emulator detail window.
    /// </summary>
    public sealed class EmulatorsMenuItem : MenuItemBase, ISystemMenuItemPlugin
    {
        private static readonly object Gate = new object();
        private static bool _isOpen;

        public override string Caption => LocaleManager.Get("menu.emulators");

        public override void OnSelected()
        {
            lock (Gate)
            {
                if (_isOpen)
                {
                    return;
                }

                _isOpen = true;
            }

            try
            {
                var paths = LaunchBoxPaths.DiscoverFromBaseDirectory();
                if (paths == null)
                {
                    MessageBox.Show(LocaleManager.Get("cli.root_not_found"), Caption, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                using (var form = new EmulatorsListForm(paths))
                {
                    form.ShowDialog();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(LocaleManager.Get("message.error", ex.Message), Caption, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                lock (Gate)
                {
                    _isOpen = false;
                }
            }
        }
    }
}
