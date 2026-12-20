using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EmulatorSetup.UI
{
    /// <summary>Small helpers shared by the code-built WinForms dialogs.</summary>
    internal static class UiKit
    {
        public static readonly Font MonoFont = new Font("Consolas", 9f);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowScrollBar(IntPtr hWnd, int wBar, [MarshalAs(UnmanagedType.Bool)] bool bShow);

        /// <summary>
        /// Enables per-DPI scaling for code-built forms. Sizes use 96 DPI
        /// logical pixels and are scaled once by WinForms on load.
        /// </summary>
        public static void ConfigureForm(Form form)
        {
            form.AutoScaleDimensions = new SizeF(96F, 96F);
            form.AutoScaleMode = AutoScaleMode.Dpi;
            TrackAutoSizedGroups(form);
        }

        /// <summary>
        /// Measures headers and cell contents and fits the columns to the
        /// ListView width. ListView column widths are not DPI-scaled by
        /// WinForms, so fixed widths truncate text at higher scale factors.
        /// </summary>
        public static void FitListColumns(ListView list, int stretchColumn)
        {
            if (list == null || list.Columns.Count == 0)
            {
                return;
            }

            var clientWidth = list.ClientSize.Width;
            if (clientWidth <= 10)
            {
                return;
            }

            var count = list.Columns.Count;
            var font = list.Font;
            var padding = Math.Max(16, font.Height);
            var minimum = new int[count];
            var required = new int[count];
            var totalMinimum = 0;
            var totalRequired = 0;
            for (var i = 0; i < count; i++)
            {
                var header = list.Columns[i].Text ?? string.Empty;
                minimum[i] = TextRenderer.MeasureText(header, font).Width + padding;
                required[i] = minimum[i];
                foreach (ListViewItem item in list.Items)
                {
                    var text = i < item.SubItems.Count ? item.SubItems[i].Text : string.Empty;
                    required[i] = Math.Max(required[i], TextRenderer.MeasureText(text ?? string.Empty, font).Width + padding);
                }

                totalMinimum += minimum[i];
                totalRequired += required[i];
            }

            var available = clientWidth - 4;
            if (available <= 0)
            {
                return;
            }

            var widths = new int[count];
            if (totalRequired <= available)
            {
                Array.Copy(required, widths, count);
                widths[Math.Min(Math.Max(stretchColumn, 0), count - 1)] += available - totalRequired;
            }
            else if (totalMinimum >= available)
            {
                for (var i = 0; i < count; i++)
                {
                    widths[i] = Math.Max(1, (int)Math.Floor((double)available * minimum[i] / totalMinimum));
                }
            }
            else
            {
                var extra = available - totalMinimum;
                var flexible = totalRequired - totalMinimum;
                for (var i = 0; i < count; i++)
                {
                    var want = required[i] - minimum[i];
                    widths[i] = minimum[i] + (int)Math.Floor((double)extra * want / flexible);
                }
            }

            var sum = 0;
            for (var i = 0; i < count; i++)
            {
                sum += widths[i];
            }

            widths[Math.Min(Math.Max(stretchColumn, 0), count - 1)] += available - sum;

            UiKit.ApplyColumnWidths(list, widths);
        }

        /// <summary>
        /// Applies column widths shrinking first: ListView adds a horizontal
        /// scrollbar as soon as widths transiently exceed the client width,
        /// and the scrollbar can later stick around even after the widths fit.
        /// </summary>
        public static void ApplyColumnWidths(ListView list, int[] widths)
        {
            for (var i = 0; i < widths.Length; i++)
            {
                if (list.Columns[i].Width > widths[i])
                {
                    list.Columns[i].Width = widths[i];
                }
            }

            for (var i = 0; i < widths.Length; i++)
            {
                if (list.Columns[i].Width < widths[i])
                {
                    list.Columns[i].Width = widths[i];
                }
            }

            // Widths are fitted to the client area, so any horizontal
            // scrollbar is stale (ListView keeps it after transient
            // overflows). Hide it explicitly.
            if (list.IsHandleCreated)
            {
                ShowScrollBar(list.Handle, 0, false);
            }
        }

        /// <summary>
        /// AutoSize GroupBoxes measure their children before the per-DPI scale
        /// has been applied and can end up a row too short. Clamp each AutoSize
        /// group's MinimumSize to the actual bottom of its content so nothing is
        /// clipped after scaling or when a wrapped label grows.
        /// </summary>
        private static void TrackAutoSizedGroups(Control root)
        {
            foreach (Control child in root.Controls)
            {
                if (child is GroupBox group && group.AutoSize)
                {
                    EventHandler update = (s, e) => FitAutoSizedGroup(group);
                    group.Layout += (s, e) => FitAutoSizedGroup(group);
                    foreach (Control content in group.Controls)
                    {
                        content.SizeChanged += update;
                        content.Layout += (s, e) => FitAutoSizedGroup(group);
                    }

                    FitAutoSizedGroup(group);
                }

                TrackAutoSizedGroups(child);
            }
        }

        private static void FitAutoSizedGroup(GroupBox group)
        {
            var bottom = 0;
            foreach (Control child in group.Controls)
            {
                if (child.Visible)
                {
                    bottom = Math.Max(bottom, child.Bottom);
                }
            }

            if (bottom <= 0)
            {
                return;
            }

            var desiredHeight = bottom + group.Padding.Bottom;
            if (group.MinimumSize.Height != desiredHeight)
            {
                group.MinimumSize = new Size(group.MinimumSize.Width, desiredHeight);
            }
        }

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
