using System.Threading.Tasks;

namespace EmulatorSetup.Core.Updates
{
    /// <summary>
    /// UI contract for the plugin self-update flow. Core owns all decisions and
    /// texts; implementations only render widgets and report back.
    /// Convention: returning <c>true</c> means "update now", <c>false</c> means
    /// "remind on next launch".
    /// </summary>
    public interface IUpdatePrompts
    {
        /// <summary>
        /// Asks whether to download/apply now or be reminded later. When
        /// <paramref name="showTemplatesOption"/> is true the dialog shows the
        /// "also update templates" checkbox initialized from
        /// <paramref name="updateTemplates"/> and reflects the user's choice
        /// back through the same parameter.
        /// </summary>
        bool ConfirmUpdateNow(
            string message,
            string title,
            string nowText,
            string laterText,
            ref bool updateTemplates,
            bool showTemplatesOption);

        /// <summary>Shows an informational message.</summary>
        void ShowInfo(string message);

        /// <summary>Downloads the release asset while displaying progress.</summary>
        Task<bool> DownloadWithProgressAsync(GitHubReleaseAsset asset, string version);
    }
}
