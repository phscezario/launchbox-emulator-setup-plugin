using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Updates;

namespace EmulatorSetup.UI.Updates
{
    /// <summary>
    /// WinForms implementation of <see cref="IUpdatePrompts"/>. Thin adapter:
    /// all flow decisions live in <see cref="PluginUpdateOrchestrator"/>.
    /// </summary>
    public sealed class WinFormsUpdatePrompts : IUpdatePrompts
    {
        public bool ConfirmUpdateNow(
            string message,
            string title,
            string nowText,
            string laterText,
            ref bool updateTemplates,
            bool showTemplatesOption)
        {
            using (var form = new UpdateConfirmForm(message, title, nowText, laterText, showTemplatesOption, updateTemplates))
            {
                if (form.ShowDialog() == DialogResult.Yes)
                {
                    updateTemplates = form.UpdateTemplates;
                    return true;
                }

                return false;
            }
        }

        public void ShowInfo(string message)
        {
            MessageBox.Show(
                message ?? string.Empty,
                LocaleManager.Get("update.title"),
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        public async Task<bool> DownloadWithProgressAsync(GitHubReleaseAsset asset, string version)
        {
            using (var form = new UpdateProgressForm())
            {
                form.SetTitle(LocaleManager.Get("update.downloading_title"));
                form.SetStatus(LocaleManager.Get("update.downloading_status", version));
                form.SetProgress(0);
                form.Show();

                try
                {
                    return await GitHubUpdateService.DownloadUpdateAsync(
                        asset,
                        version,
                        progress => form.SetProgress(progress)).ConfigureAwait(true);
                }
                finally
                {
                    try
                    {
                        form.Close();
                    }
                    catch
                    {
                    }
                }
            }
        }
    }
}
