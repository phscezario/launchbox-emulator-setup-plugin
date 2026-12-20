using System;
using System.Drawing;
using System.Windows.Forms;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Logging;
using EmulatorSetup.Core.Paths;

namespace EmulatorSetup.UI
{
    /// <summary>Shows the tail of the plugin's daily setup log.</summary>
    public sealed class LogViewerForm : Form
    {
        private readonly SetupLog _log;
        private TextBox _textBox;

        public LogViewerForm(LaunchBoxPaths paths)
        {
            var actualPaths = paths ?? throw new ArgumentNullException(nameof(paths));
            _log = new SetupLog(actualPaths.LogsDir);

            Text = LocaleManager.Get("form.log.title");
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(980, 620);
            MinimumSize = new Size(720, 420);
            ShowInTaskbar = false;
            MinimizeBox = false;
            Font = SystemFonts.MessageBoxFont ?? Control.DefaultFont;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(10)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0, 0, 0, 8)
            };
            buttons.Controls.Add(UiKit.Button(LocaleManager.Get("log.refresh"), (s, e) => LoadLog()));
            buttons.Controls.Add(UiKit.Button(LocaleManager.Get("log.close"), (s, e) => Close()));
            root.Controls.Add(buttons, 0, 0);

            _textBox = UiKit.MultiLineReadOnly();
            _textBox.Font = new Font("Consolas", 9f);
            root.Controls.Add(_textBox, 0, 1);

            Controls.Add(root);
            Load += (s, e) => LoadLog();
            UiKit.ConfigureForm(this);
        }

        private void LoadLog()
        {
            var text = _log.ReadRecent();
            _textBox.Text = string.IsNullOrWhiteSpace(text) ? LocaleManager.Get("log.empty") : text;
            _textBox.SelectionStart = _textBox.TextLength;
            _textBox.ScrollToCaret();
        }
    }
}
