using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace EmulatorSetup.Core.Updates
{
    /// <summary>
    /// Hands a staged (downloaded) plugin update to the CLI, which closes
    /// LaunchBox, copies the new files, reconciles obsolete files, restarts
    /// LaunchBox and removes the staging files.
    /// </summary>
    public static class UpdateInstaller
    {
        public const string PendingZipFileName = UpdateConstants.PendingZipFileName;
        public const string PendingFlagFileName = UpdateConstants.PendingFlagFileName;
        public const string PendingVersionFileName = UpdateConstants.PendingVersionFileName;
        public const string PendingTemplatesFileName = UpdateConstants.PendingTemplatesFileName;
        public const string FailedMarkerFileName = UpdateConstants.FailedMarkerFileName;

        public static string UpdateDirectory => Path.Combine(Path.GetTempPath(), UpdateConstants.StagingFolderName);

        public static string PendingZipPath => Path.Combine(UpdateDirectory, PendingZipFileName);

        public static string PendingFlagPath => Path.Combine(UpdateDirectory, PendingFlagFileName);

        public static string PendingVersionPath => Path.Combine(UpdateDirectory, PendingVersionFileName);

        public static string PendingTemplatesPath => Path.Combine(UpdateDirectory, PendingTemplatesFileName);

        public static string FailedMarkerPath => Path.Combine(UpdateDirectory, FailedMarkerFileName);

        /// <summary>True when both the pending flag and the downloaded archive exist.</summary>
        public static bool HasPendingUpdate()
        {
            return File.Exists(PendingFlagPath) && File.Exists(PendingZipPath);
        }

        /// <summary>The version string stored for the pending download, or null.</summary>
        public static string GetPendingVersion()
        {
            try
            {
                if (File.Exists(PendingVersionPath))
                {
                    return File.ReadAllText(PendingVersionPath).Trim();
                }
            }
            catch
            {
            }

            return null;
        }

        /// <summary>
        /// Launches the staged CLI updater detached from the plugin folder and
        /// exits the current process so LaunchBox can be closed and restarted.
        /// Returns false when staging or launching fails (the pending flag is
        /// restored so the update is offered again next start).
        /// </summary>
        public static bool ApplyPendingUpdate(bool updateTemplates)
        {
            try
            {
                if (!HasPendingUpdate())
                {
                    return false;
                }

                var pluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                if (string.IsNullOrWhiteSpace(pluginDir) || !Directory.Exists(pluginDir))
                {
                    return false;
                }

                var cliPath = Path.Combine(pluginDir, UpdateConstants.CliExecutableName);
                if (!File.Exists(cliPath))
                {
                    return false;
                }

                var launchBoxExe = Path.GetFullPath(Path.Combine(pluginDir, "..", "..", UpdateConstants.LaunchBoxExecutableName));
                if (!File.Exists(launchBoxExe))
                {
                    return false;
                }

                var stagedCliPath = StageCliOutsidePluginFolder(cliPath, pluginDir);
                if (stagedCliPath == null)
                {
                    return false;
                }

                File.WriteAllText(PendingTemplatesPath, updateTemplates ? "1" : "0");
                ConsumePendingFlag();

                var psi = new ProcessStartInfo
                {
                    FileName = stagedCliPath,
                    Arguments = string.Format(
                        "{0} \"{1}\" \"{2}\" \"{3}\"",
                        UpdateConstants.ApplyUpdateSwitch,
                        UpdateDirectory,
                        pluginDir,
                        launchBoxExe),
                    WorkingDirectory = Path.GetDirectoryName(stagedCliPath) ?? UpdateDirectory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };

                try
                {
                    Process.Start(psi);
                }
                catch
                {
                    RestorePendingFlag();
                    throw;
                }

                Environment.Exit(0);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Copies the CLI updater and its dependency closure (config, Core,
        /// Newtonsoft) into the staging folder so the updater process holds no
        /// file locks inside the plugin folder it is about to replace.
        /// </summary>
        private static string StageCliOutsidePluginFolder(string cliPath, string pluginDir)
        {
            try
            {
                var stageBinDir = Path.Combine(UpdateDirectory, UpdateConstants.StagedBinFolderName);
                Directory.CreateDirectory(stageBinDir);
                var stagedCliPath = Path.Combine(stageBinDir, UpdateConstants.CliExecutableName);
                File.Copy(cliPath, stagedCliPath, true);

                foreach (var file in new[]
                {
                    UpdateConstants.CliConfigFileName,
                    UpdateConstants.CoreAssemblyFileName,
                    UpdateConstants.NewtonsoftAssemblyFileName
                })
                {
                    var source = Path.Combine(pluginDir, file);
                    if (File.Exists(source))
                    {
                        File.Copy(source, Path.Combine(stageBinDir, file), true);
                    }
                }

                return stagedCliPath;
            }
            catch
            {
                return null;
            }
        }

        private static void ConsumePendingFlag()
        {
            try
            {
                if (File.Exists(PendingFlagPath))
                {
                    File.Delete(PendingFlagPath);
                }
            }
            catch
            {
            }
        }

        private static void RestorePendingFlag()
        {
            try
            {
                if (File.Exists(PendingZipPath) && !File.Exists(PendingFlagPath))
                {
                    File.WriteAllText(PendingFlagPath, "pending");
                }
            }
            catch
            {
            }
        }

        /// <summary>Removes the temporary staging folder and all its contents.</summary>
        public static void CleanupUpdateDir()
        {
            try
            {
                if (Directory.Exists(UpdateDirectory))
                {
                    Directory.Delete(UpdateDirectory, true);
                }
            }
            catch
            {
            }
        }
    }
}
