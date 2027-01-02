using System.Drawing;
using System.Windows.Forms;
using EmulatorSetup.Core.Locale;

namespace EmulatorSetup.UI.Updates
{
    /// <summary>
    /// Update confirmation dialog. Optionally shows the "also update templates"
    /// checkbox so the choice applies only to the current update (the Settings
    /// checkbox is the default).
    /// </summary>
    internal sealed class UpdateConfirmForm : Form
    {
        private readonly CheckBox _templatesCheck;

        public bool UpdateTemplates => _templatesCheck != null && _templatesCheck.Checked;

        public UpdateConfirmForm(
            string message,
            string title,
            string nowText,
            string laterText,
            bool showTemplatesOption,
            bool updateTemplates)
        {
            Text = title;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(12);
            Font = SystemFonts.MessageBoxFont ?? Control.DefaultFont;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = showTemplatesOption ? 3 : 2
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var text = new Label
            {
                Text = message ?? string.Empty,
                AutoSize = true,
                MaximumSize = new Size(520, 0),
                Margin = new Padding(6, 6, 6, 10)
            };
            root.Controls.Add(text, 0, 0);

            var row = 1;
            if (showTemplatesOption)
            {
                _templatesCheck = new CheckBox
                {
                    Text = LocaleManager.Get("update.templates_option"),
                    Checked = updateTemplates,
                    AutoSize = true,
                    MaximumSize = new Size(520, 0),
                    Margin = new Padding(6, 0, 6, 12)
                };
                root.Controls.Add(_templatesCheck, 0, row++);
            }

            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Margin = new Padding(0, 6, 0, 0)
            };

            var nowButton = UiKit.Button(nowText, null);
            nowButton.DialogResult = DialogResult.Yes;
            var laterButton = UiKit.Button(laterText, null);
            laterButton.DialogResult = DialogResult.No;
            AcceptButton = nowButton;
            CancelButton = laterButton;

            // RightToLeft flow puts the first control on the right.
            buttons.Controls.Add(nowButton);
            buttons.Controls.Add(laterButton);
            root.Controls.Add(buttons, 0, row);

            Controls.Add(root);
            UiKit.ConfigureForm(this);
        }
    }
}
