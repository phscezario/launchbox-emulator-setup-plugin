namespace EmulatorSetup.Core.Updates
{
    /// <summary>
    /// Shared names for the plugin self-update flow (GitHub release feed,
    /// staging folder and the files the CLI updater needs to run detached
    /// from the plugin folder).
    /// </summary>
    public static class UpdateConstants
    {
        public const string GitHubOwner = "phscezario";
        public const string GitHubRepo = "launchbox-emulator-setup-plugin";
        public const string ReleasesApiUrl = "https://api.github.com/repos/" + GitHubOwner + "/" + GitHubRepo + "/releases/latest";
        public const string UserAgent = "Gamebox-Emulator-Setup-Plugin";

        public const string StagingFolderName = "EmulatorSetup_Update";
        public const string UpdateMutexName = @"Global\EmulatorSetup_Update";

        public const string PendingZipFileName = "pending.zip";
        public const string PendingFlagFileName = "update.pending";
        public const string PendingVersionFileName = "pending.version";
        public const string PendingTemplatesFileName = "pending.templates";
        public const string FailedMarkerFileName = "update.failed";
        public const string StagedBinFolderName = "bin";

        public const string CliExecutableName = "EmulatorSetup.CLI.exe";
        public const string CliConfigFileName = "EmulatorSetup.CLI.exe.config";
        public const string CoreAssemblyFileName = "EmulatorSetup.Core.dll";
        public const string PluginAssemblyFileName = "EmulatorSetup.Plugin.dll";
        public const string NewtonsoftAssemblyFileName = "Newtonsoft.Json.dll";
        public const string LaunchBoxExecutableName = "LaunchBox.exe";

        public const string ApplyUpdateSwitch = "--apply-update";
        public const string ReconcileDryRunSwitch = "--reconcile-dry-run";

        /// <summary>Maximum release notes length shown in the update prompt.</summary>
        public const int MaxReleaseNotesLength = 500;
    }
}
