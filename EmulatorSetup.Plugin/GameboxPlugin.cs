using System;
using System.Threading.Tasks;
using EmulatorSetup.Core.Engine;
using EmulatorSetup.Core.Helpers;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Logging;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Storage;
using EmulatorSetup.Core.Updates;
using EmulatorSetup.UI.Updates;
using Unbroken.LaunchBox.Plugins;
using Unbroken.LaunchBox.Plugins.Data;

namespace EmulatorSetup.Plugin
{
    /// <summary>
    /// LaunchBox system-events plugin. When LaunchBox finishes starting and the
    /// settings have RunOnStartup enabled, the full emulator setup runs once in
    /// the background (never in the -recovery instance, which shares the same
    /// files with the primary instance).
    /// </summary>
    public sealed class GameboxPlugin : ISystemEventsPlugin
    {
        private static int _running;

        public async void OnEventRaised(string eventType)
        {
            try
            {
                if (!string.Equals(eventType, SystemEventTypes.LaunchBoxStartupCompleted, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                var paths = LaunchBoxPaths.DiscoverFromBaseDirectory();
                if (paths == null)
                {
                    return;
                }

                var settings = SettingsStore.Load(paths);
                try
                {
                    LocaleManager.Initialize(paths.LocalesDir, LocaleManager.ResolveLanguage(settings.Language));
                }
                catch
                {
                }

                if (LaunchBoxInstance.IsRecoveryInstance())
                {
                    return;
                }

                // Self-update runs before the startup setup (and independently of
                // RunOnStartup). Applying the update exits LaunchBox, so nothing
                // else may run in parallel and have the process killed midway.
                var hadPendingUpdate = GitHubUpdateService.HasPendingUpdate();
                var updateOrchestrator = new PluginUpdateOrchestrator(
                    new WinFormsUpdatePrompts(),
                    getDefaultUpdateTemplates: () => settings.UpdateTemplates,
                    log: message =>
                    {
                        try
                        {
                            new SetupLog(paths.LogsDir).Info("[update] " + message);
                        }
                        catch
                        {
                        }
                    });

                if (updateOrchestrator.HandlePendingOnStartup() == StartupUpdateOutcome.Applying)
                {
                    return;
                }

                if (!hadPendingUpdate && settings.AutoUpdateEnabled)
                {
                    if (await updateOrchestrator.CheckAndPromptOnStartupAsync().ConfigureAwait(true) == StartupUpdateOutcome.Applying)
                    {
                        return;
                    }
                }

                if (!settings.RunOnStartup)
                {
                    return;
                }

                if (System.Threading.Interlocked.CompareExchange(ref _running, 1, 0) != 0)
                {
                    return;
                }

                _ = Task.Run(() =>
                {
                    try
                    {
                        var runner = new SetupRunner(paths);
                        var result = runner.Run(settings);
                        if (result.ErrorCount > 0)
                        {
                            new SetupLog(paths.LogsDir).Warn($"Startup setup finished with {result.ErrorCount} error(s).");
                        }
                    }
                    catch (Exception ex)
                    {
                        try
                        {
                            new SetupLog(paths.LogsDir).Error("Startup setup failed", ex);
                        }
                        catch
                        {
                        }
                    }
                    finally
                    {
                        System.Threading.Interlocked.Exchange(ref _running, 0);
                    }
                });
            }
            catch
            {
                // Startup hooks must never break LaunchBox.
            }
        }
    }
}
