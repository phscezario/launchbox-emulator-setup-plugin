using System;
using System.Threading.Tasks;
using EmulatorSetup.Core.Locale;

namespace EmulatorSetup.Core.Updates
{
    /// <summary>Outcome of a startup update flow.</summary>
    public enum StartupUpdateOutcome
    {
        /// <summary>No update is being applied; normal startup work should continue.</summary>
        Continue,

        /// <summary>The updater was launched and the current process is exiting.</summary>
        Applying
    }

    /// <summary>
    /// Owns the plugin self-update flow (check, prompt, download, apply or
    /// defer). Pure Core logic: all user interaction goes through
    /// <see cref="IUpdatePrompts"/> and the services are injectable so the
    /// flow is unit-testable without network or UI. Used by both the automatic
    /// startup check and the manual check in Settings.
    /// </summary>
    public class PluginUpdateOrchestrator
    {
        private readonly IUpdatePrompts _prompts;
        private readonly Func<Task<UpdateCheckResult>> _checkForUpdateAsync;
        private readonly Func<bool> _hasPendingUpdate;
        private readonly Func<string> _getPendingVersion;
        private readonly Func<bool, bool> _applyPendingUpdate;
        private readonly Func<Version> _getCurrentVersion;
        private readonly Action _cleanupUpdateDir;
        private readonly Func<bool> _hasFailedMarker;
        private readonly Func<bool> _getDefaultUpdateTemplates;
        private readonly Action<string> _log;

        public PluginUpdateOrchestrator(
            IUpdatePrompts prompts,
            Func<Task<UpdateCheckResult>> checkForUpdateAsync = null,
            Func<bool> hasPendingUpdate = null,
            Func<string> getPendingVersion = null,
            Func<bool, bool> applyPendingUpdate = null,
            Func<Version> getCurrentVersion = null,
            Action cleanupUpdateDir = null,
            Func<bool> hasFailedMarker = null,
            Func<bool> getDefaultUpdateTemplates = null,
            Action<string> log = null)
        {
            _prompts = prompts ?? throw new ArgumentNullException(nameof(prompts));
            _checkForUpdateAsync = checkForUpdateAsync ?? GitHubUpdateService.CheckForUpdateAsync;
            _hasPendingUpdate = hasPendingUpdate ?? GitHubUpdateService.HasPendingUpdate;
            _getPendingVersion = getPendingVersion ?? GitHubUpdateService.GetPendingVersion;
            _applyPendingUpdate = applyPendingUpdate ?? GitHubUpdateService.ApplyPendingUpdate;
            _getCurrentVersion = getCurrentVersion ?? GitHubUpdateService.GetCurrentVersion;
            _cleanupUpdateDir = cleanupUpdateDir ?? GitHubUpdateService.CleanupUpdateDir;
            _hasFailedMarker = hasFailedMarker ?? (() => System.IO.File.Exists(UpdateInstaller.FailedMarkerPath));
            _getDefaultUpdateTemplates = getDefaultUpdateTemplates ?? (() => false);
            _log = log ?? (_ => { });
        }

        /// <summary>
        /// Handles a previously downloaded (pending) update on LaunchBox
        /// startup. A failed attempt is reported once and cleaned up; a stale
        /// pending (not newer than installed) is cleaned silently so the prompt
        /// loop ends.
        /// </summary>
        public StartupUpdateOutcome HandlePendingOnStartup()
        {
            try
            {
                if (_hasFailedMarker())
                {
                    Log("Previous update attempt failed. Showing one-shot info and cleaning up.");
                    _prompts.ShowInfo(LocaleManager.Get("update.apply_failed"));
                    _cleanupUpdateDir();
                    return StartupUpdateOutcome.Continue;
                }

                if (!_hasPendingUpdate())
                {
                    return StartupUpdateOutcome.Continue;
                }

                var version = _getPendingVersion() ?? "?";
                if (IsStalePending(version))
                {
                    Log("Pending update " + version + " is not newer than installed. Cleaning up without prompting.");
                    _cleanupUpdateDir();
                    return StartupUpdateOutcome.Continue;
                }

                var updateTemplates = _getDefaultUpdateTemplates();
                var message = LocaleManager.Get("update.pending_message", version);
                if (_prompts.ConfirmUpdateNow(
                    message,
                    LocaleManager.Get("update.pending_title"),
                    LocaleManager.Get("update.restart_now"),
                    LocaleManager.Get("update.restart_later"),
                    ref updateTemplates,
                    true))
                {
                    Log("Applying pending update: " + version + " (templates=" + updateTemplates + ")");
                    if (_applyPendingUpdate(updateTemplates))
                    {
                        return StartupUpdateOutcome.Applying;
                    }

                    _prompts.ShowInfo(LocaleManager.Get("update.apply_failed"));
                }
                else
                {
                    Log("User deferred pending update. It will be offered again on next launch.");
                }

                return StartupUpdateOutcome.Continue;
            }
            catch (Exception ex)
            {
                Log("Failed to handle pending update: " + ex.Message);
                _cleanupUpdateDir();
                return StartupUpdateOutcome.Continue;
            }
        }

        private bool IsStalePending(string pendingVersion)
        {
            try
            {
                var pending = UpdateVersions.Parse(pendingVersion);
                if (pending == null)
                {
                    return false;
                }

                var current = UpdateVersions.Normalize(_getCurrentVersion());
                if (current == null)
                {
                    return false;
                }

                return pending <= current;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Automatic update check run on LaunchBox startup. Silent when there
        /// is nothing to do; prompts only when a newer version is found.
        /// </summary>
        public async Task<StartupUpdateOutcome> CheckAndPromptOnStartupAsync()
        {
            try
            {
                var result = await _checkForUpdateAsync().ConfigureAwait(true);
                if (result == null || result.Error != null || !result.UpdateAvailable)
                {
                    return StartupUpdateOutcome.Continue;
                }

                return await PromptDownloadAndApplyAsync(result, quietNoAsset: true).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                Log("Update check failed: " + ex.Message);
                return StartupUpdateOutcome.Continue;
            }
        }

        /// <summary>Manual check (Settings button). Always reports the outcome.</summary>
        public async Task RunManualCheckAsync()
        {
            try
            {
                var result = await _checkForUpdateAsync().ConfigureAwait(true);
                if (result == null)
                {
                    _prompts.ShowInfo(LocaleManager.Get("update.download_failed"));
                    return;
                }

                if (!string.IsNullOrEmpty(result.Error))
                {
                    Log("Manual update check failed: " + result.Error);
                    _prompts.ShowInfo(LocaleManager.Get("update.check_failed") + ": " + result.Error);
                    return;
                }

                if (!result.UpdateAvailable)
                {
                    _prompts.ShowInfo(LocaleManager.Get(
                        "update.current_version",
                        UpdateVersions.ToDisplayString(result.CurrentVersion)));
                    return;
                }

                await PromptDownloadAndApplyAsync(result, quietNoAsset: false).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                Log("Manual update check failed: " + ex.Message);
                _prompts.ShowInfo(LocaleManager.Get("update.download_failed") + ": " + ex.Message);
            }
        }

        private async Task<StartupUpdateOutcome> PromptDownloadAndApplyAsync(UpdateCheckResult result, bool quietNoAsset)
        {
            var version = UpdateVersions.ToDisplayString(result.LatestVersion);
            var currentVersion = UpdateVersions.ToDisplayString(result.CurrentVersion);

            if (result.ZipAsset == null)
            {
                Log("No ZIP asset found for update " + version);
                if (!quietNoAsset)
                {
                    _prompts.ShowInfo(LocaleManager.Get("update.no_asset"));
                }

                return StartupUpdateOutcome.Continue;
            }

            var message = LocaleManager.Get("update.available", version, currentVersion);
            if (!string.IsNullOrEmpty(result.ReleaseNotes))
            {
                var notes = result.ReleaseNotes.Length > UpdateConstants.MaxReleaseNotesLength
                    ? result.ReleaseNotes.Substring(0, UpdateConstants.MaxReleaseNotesLength) + "..."
                    : result.ReleaseNotes;
                message += LocaleManager.Get("update.release_notes", notes);
            }

            var updateTemplates = _getDefaultUpdateTemplates();
            if (!_prompts.ConfirmUpdateNow(
                message,
                LocaleManager.Get("update.title"),
                LocaleManager.Get("update.restart_now"),
                LocaleManager.Get("update.restart_later"),
                ref updateTemplates,
                true))
            {
                Log("User chose to be reminded of update " + version + " on next launch.");
                return StartupUpdateOutcome.Continue;
            }

            Log("Downloading update: " + result.ZipAsset.Name);
            var downloaded = await _prompts.DownloadWithProgressAsync(result.ZipAsset, version).ConfigureAwait(true);
            if (!downloaded)
            {
                _prompts.ShowInfo(LocaleManager.Get("update.download_failed"));
                return StartupUpdateOutcome.Continue;
            }

            var applyMessage = LocaleManager.Get("update.downloaded", version);
            if (_prompts.ConfirmUpdateNow(
                applyMessage,
                LocaleManager.Get("update.downloaded_title"),
                LocaleManager.Get("update.restart_now"),
                LocaleManager.Get("update.restart_later"),
                ref updateTemplates,
                true))
            {
                Log("User chose to apply update now: " + version + " (templates=" + updateTemplates + ")");
                if (_applyPendingUpdate(updateTemplates))
                {
                    return StartupUpdateOutcome.Applying;
                }

                _prompts.ShowInfo(LocaleManager.Get("update.apply_failed"));
            }
            else
            {
                Log("User chose to apply update " + version + " on next startup.");
            }

            return StartupUpdateOutcome.Continue;
        }

        private void Log(string message)
        {
            try
            {
                _log(message);
            }
            catch
            {
            }
        }
    }
}
