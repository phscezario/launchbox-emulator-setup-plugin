using System;
using System.Drawing;
using System.Windows.Forms;

namespace EmulatorSetup.UI.Updates
{
    /// <summary>
    /// Small progress window shown while the update archive is downloaded.
    /// Progress callbacks arrive from a background thread, so updates are
    /// marshalled to the UI thread.
    /// </summary>
    internal sealed class UpdateProgressForm : Form
    {
        private readonly Label _status;
        private readonly ProgressBar _bar;

        public UpdateProgressForm()
        {
            Text = string.Empty;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ControlBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(440, 110);
            Font = SystemFonts.MessageBoxFont ?? Control.DefaultFont;

            _status = new Label
            {
                AutoSize = false,
                Location = new Point(16, 16),
                Size = new Size(408, 40),
                Text = string.Empty
            };

            _bar = new ProgressBar
            {
                Location = new Point(16, 64),
                Size = new Size(408, 18),
                Minimum = 0,
                Maximum = 100,
                Style = ProgressBarStyle.Continuous
            };

            Controls.Add(_status);
            Controls.Add(_bar);
            UiKit.ConfigureForm(this);
        }

        public void SetTitle(string title)
        {
            RunOnUi(() => Text = title ?? string.Empty);
        }

        public void SetStatus(string text)
        {
            RunOnUi(() => _status.Text = text ?? string.Empty);
        }

        public void SetProgress(int value)
        {
            RunOnUi(() =>
            {
                _bar.Style = ProgressBarStyle.Continuous;
                _bar.Value = Math.Max(_bar.Minimum, Math.Min(_bar.Maximum, value));
            });
        }

        private void RunOnUi(Action action)
        {
            try
            {
                if (IsDisposed)
                {
                    return;
                }

                if (InvokeRequired)
                {
                    if (IsHandleCreated)
                    {
                        BeginInvoke(action);
                    }
                }
                else
                {
                    action();
                }
            }
            catch
            {
            }
        }
    }
}
