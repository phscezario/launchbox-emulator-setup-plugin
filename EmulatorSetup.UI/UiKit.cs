using System;
using System.Drawing;
using System.Windows.Forms;

namespace EmulatorSetup.UI
{
    /// <summary>Small helpers shared by the code-built WinForms dialogs.</summary>
    internal static class UiKit
    {
        public static readonly Font MonoFont = new Font("Consolas", 9f);

        public static Label Label(string text, bool bold = false)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Top,
                Font = bold ? new Font(SystemFonts.MessageBoxFont ?? Control.DefaultFont, FontStyle.Bold) : null
            };
        }

        public static Button Button(string text, EventHandler onClick)
        {
            var button = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(96, 28),
                Padding = new Padding(6, 2, 6, 2),
                UseVisualStyleBackColor = true
            };
            if (onClick != null)
            {
                button.Click += onClick;
            }

            return button;
        }

        public static TextBox MultiLineReadOnly()
        {
            return new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Dock = DockStyle.Fill,
                Font = MonoFont,
                BackColor = SystemColors.Window,
                MaxLength = 0
            };
        }

        public static Size PrimaryScreenSize()
        {
            try
            {
                var bounds = Screen.PrimaryScreen?.Bounds ?? Rectangle.Empty;
                if (bounds.Width > 0 && bounds.Height > 0)
                {
                    return new Size(bounds.Width, bounds.Height);
                }
            }
            catch
            {
            }

            return new Size(1920, 1080);
        }

        public static string BrowseFolder(IWin32Window owner, string title, string initialPath)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = title;
                dialog.ShowNewFolderButton = false;
                if (!string.IsNullOrWhiteSpace(initialPath))
                {
                    dialog.SelectedPath = initialPath;
                }

                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.SelectedPath : null;
            }
        }

        public static bool Confirm(IWin32Window owner, string text, string title)
        {
            return MessageBox.Show(owner, text, title, MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
                == DialogResult.OK;
        }

        public static void ShowError(IWin32Window owner, Exception exception, string title)
        {
            MessageBox.Show(owner, exception == null ? string.Empty : exception.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
