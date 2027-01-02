using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Storage;
using EmulatorSetup.Core.Updates;

namespace EmulatorSetup.CLI
{
    /// <summary>
    /// Applies a downloaded plugin update: closes LaunchBox, copies the new
    /// files into the plugin folder following the repository safety rules
    /// (settings.json, Logs, Backups, Vendor, Modes\Generated, user templates),
    /// reconciles obsolete files, verifies the installed version, restarts
    /// LaunchBox and removes the staging folder.
    /// </summary>
    internal static class UpdateApplier
    {
        private const int CopyRetryCount = 60;
        private const int CopyRetryDelayMs = 500;

        private static string _logDir;
        private static string _logFile;
        private static readonly object LogLock = new object();
        private static Action _closeStatusForm;

        public static int ApplyPluginUpdate(string updateDir, string pluginDir, string launchBoxExe)
        {
            bool createdNew;
            using (var mutex = new Mutex(true, UpdateConstants.UpdateMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    Console.WriteLine("Another update is already in progress, exiting.");
                    return 0;
                }

                return ApplyPluginUpdateCore(updateDir, pluginDir, launchBoxExe);
            }
        }

        private static int ApplyPluginUpdateCore(string updateDir, string pluginDir, string launchBoxExe)
        {
            SetupLogging(pluginDir);
            InitializeLocale(pluginDir);

            LogToFile($"ApplyUpdate started: updateDir={updateDir}, pluginDir={pluginDir}, launchBoxExe={launchBoxExe}");
            Console.WriteLine("Gamebox Emulator Setup Update - Applying pending update...");

            var shown = UpdateStatusForm.ShowOnDedicatedThread();
            var progress = shown.Item1;
            _closeStatusForm = shown.Item2;
            progress?.Indeterminate(LocaleManager.Get("update.status.starting"));

            var zipPath = Path.Combine(updateDir, UpdateConstants.PendingZipFileName);
            var version = ReadPendingVersion(updateDir);
            var updateTemplates = ReadPendingTemplates(updateDir);
            if (!File.Exists(zipPath))
            {
                Console.Error.WriteLine("Update archive not found: " + zipPath);
                LogToFile("ApplyUpdate failed: archive not found: " + zipPath);
                CloseStatusForm();
                return 1;
            }

            var extractDir = Path.Combine(updateDir, "extracted");
            try
            {
                if (Directory.Exists(extractDir))
                {
                    Directory.Delete(extractDir, true);
                }

                Directory.CreateDirectory(extractDir);
                ZipFile.ExtractToDirectory(zipPath, extractDir);
                LogToFile("ApplyUpdate: archive extracted");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Could not extract update: " + ex.Message);
                LogToFile("ApplyUpdate failed to extract: " + ex.Message);
                MarkApplyFailed(updateDir);
                CloseStatusForm();
                return 2;
            }

            var sourceDir = FindUpdatePluginDirectory(extractDir);
            if (sourceDir == null)
            {
                Console.Error.WriteLine("Could not find the plugin directory in the downloaded archive.");
                LogToFile("ApplyUpdate failed: plugin directory not found in archive");
                MarkApplyFailed(updateDir);
                CloseStatusForm();
                return 3;
            }

            LogToFile("ApplyUpdate: killing LaunchBox processes");
            progress?.Indeterminate(LocaleManager.Get("update.status.closing"));
            KillLaunchBox();
            WaitForLaunchBoxExit();

            progress?.Indeterminate(LocaleManager.Get("update.status.copying"));
            var copied = CopyUpdateFiles(sourceDir, pluginDir, updateTemplates, progress, out var copySummary);
            if (!copied)
            {
                LogToFile("ApplyUpdate failed: could not copy files after retries");
                MarkApplyFailed(updateDir);
                Fail("Could not copy update files (files still locked).", launchBoxExe);
                return 4;
            }

            LogToFile("ApplyUpdate: files copied (" + copySummary + ")");
            Console.WriteLine("Update files copied");

            ReconcileObsoleteFiles(sourceDir, pluginDir, dryRun: false);

            progress?.Indeterminate(LocaleManager.Get("update.status.verifying"));
            if (!VerifyInstalledVersion(pluginDir, version))
            {
                LogToFile($"ApplyUpdate failed: installed version mismatch for update {version}");
                MarkApplyFailed(updateDir);
                Fail("Installed files do not match update " + version, launchBoxExe);
                CloseStatusForm();
                return 5;
            }

            LogToFile("ApplyUpdate: installed version verified (" + (version ?? "unknown") + ")");

            StartLaunchBoxIfExists(launchBoxExe);
            CloseStatusForm();
            CleanupUpdateDir(updateDir);
            Console.WriteLine("Update applied and staging files removed");
            LogToFile("ApplyUpdate completed successfully, update dir removed");
            return 0;
        }

        public static int ReconcileDryRun(string pluginDir, string packageDir, bool updateTemplates)
        {
            if (!Directory.Exists(pluginDir))
            {
                Console.Error.WriteLine("Plugin directory not found: " + pluginDir);
                return 1;
            }

            if (!Directory.Exists(packageDir))
            {
                Console.Error.WriteLine("Package directory not found: " + packageDir);
                return 1;
            }

            var packageFiles = Directory.GetFiles(packageDir, "*", SearchOption.AllDirectories)
                .Select(f => GetRelativePath(packageDir, f))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var rel in packageFiles)
            {
                var dest = Path.Combine(pluginDir, rel);
                var action = UpdateReconcile.DecideCopy(rel, File.Exists(dest), updateTemplates);
                if (action == UpdateCopyAction.Skip)
                {
                    Console.WriteLine($"[dry-run] Keep existing '{rel}'");
                }
                else if (action == UpdateCopyAction.CopyAndBackup)
                {
                    Console.WriteLine($"[dry-run] Would back up and replace '{rel}'");
                }
                else
                {
                    Console.WriteLine($"[dry-run] Would copy '{rel}'");
                }
            }

            ReconcileObsoleteFiles(packageDir, pluginDir, dryRun: true);
            return 0;
        }

        private static bool CopyUpdateFiles(
            string sourceDir,
            string pluginDir,
            bool updateTemplates,
            UpdateStatusForm.Reporter progress,
            out string summary)
        {
            summary = string.Empty;
            string[] files;
            try
            {
                files = Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories)
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
            catch (Exception ex)
            {
                LogToFile("ApplyUpdate: could not list update files: " + ex.Message);
                return false;
            }

            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var toCopy = new List<KeyValuePair<string, string>>();
            var skipped = 0;

            foreach (var file in files)
            {
                var rel = GetRelativePath(sourceDir, file);
                var dest = Path.Combine(pluginDir, rel);
                var exists = File.Exists(dest);
                var action = UpdateReconcile.DecideCopy(rel, exists, updateTemplates);
                if (action == UpdateCopyAction.Skip)
                {
                    skipped++;
                    LogToFile($"ApplyUpdate: keeping existing '{rel}'");
                    continue;
                }

                if (action == UpdateCopyAction.CopyAndBackup && exists)
                {
                    BackupFile(pluginDir, rel, dest, stamp);
                }

                toCopy.Add(new KeyValuePair<string, string>(rel, file));
            }

            for (var attempt = 0; attempt < CopyRetryCount; attempt++)
            {
                try
                {
                    var done = 0;
                    foreach (var item in toCopy)
                    {
                        var dest = Path.Combine(pluginDir, item.Key);
                        var dir = Path.GetDirectoryName(dest);
                        if (!string.IsNullOrEmpty(dir))
                        {
                            Directory.CreateDirectory(dir);
                        }

                        File.Copy(item.Value, dest, true);
                        done++;
                        if (progress != null)
                        {
                            progress.Progress(
                                LocaleManager.Get("update.status.copying_files", done, toCopy.Count),
                                done,
                                Math.Max(1, toCopy.Count));
                        }
                    }

                    summary = $"copied={toCopy.Count}, kept={skipped}, templatesUpdated={updateTemplates}";
                    return true;
                }
                catch (Exception ex)
                {
                    if (attempt == 0)
                    {
                        LogToFile("ApplyUpdate: copy attempt failed, retrying up to 30s: " + ex.Message);
                    }

                    Thread.Sleep(CopyRetryDelayMs);
                }
            }

            return false;
        }

        private static void BackupFile(string pluginDir, string rel, string dest, string stamp)
        {
            try
            {
                var backupRel = UpdateReconcile.BackupRelativePath(stamp, rel);
                var backupPath = Path.Combine(pluginDir, backupRel);
                if (File.Exists(backupPath))
                {
                    return;
                }

                var dir = Path.GetDirectoryName(backupPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.Copy(dest, backupPath, true);
                LogToFile($"ApplyUpdate: backed up '{rel}' to '{backupRel}'");
            }
            catch (Exception ex)
            {
                LogToFile($"ApplyUpdate: could not back up '{rel}': {ex.Message}");
            }
        }

        /// <summary>
        /// Makes the update idempotent: removes deployed files that are neither
        /// part of the update package nor protected (settings.json, Logs,
        /// Backups, Vendor, Modes\\Generated, Templates, .bak and _backup_*).
        /// </summary>
        private static void ReconcileObsoleteFiles(string sourceDir, string pluginDir, bool dryRun)
        {
            try
            {
                if (!Directory.Exists(sourceDir) || !Directory.Exists(pluginDir))
                {
                    return;
                }

                var package = Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories)
                    .Select(f => GetRelativePath(sourceDir, f));
                var deployed = Directory.GetFiles(pluginDir, "*", SearchOption.AllDirectories)
                    .Select(f => GetRelativePath(pluginDir, f));

                var obsolete = UpdateReconcile.ComputeObsoleteFiles(deployed, package);

                foreach (var rel in obsolete)
                {
                    var full = Path.Combine(pluginDir, rel);
                    if (dryRun)
                    {
                        Console.WriteLine($"[dry-run] Would remove obsolete '{rel}'");
                        continue;
                    }

                    try
                    {
                        File.Delete(full);
                        Console.WriteLine($"Removed obsolete '{rel}'");
                        LogToFile($"ApplyUpdate: removed obsolete '{rel}'");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Warning: could not remove obsolete '{rel}': {ex.Message}");
                        LogToFile($"ApplyUpdate: could not remove obsolete '{rel}': {ex.Message}");
                    }
                }

                if (!dryRun)
                {
                    RemoveEmptyDirs(pluginDir, pluginDir);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Warning: reconcile failed: " + ex.Message);
                LogToFile("ApplyUpdate: reconcile failed: " + ex.Message);
            }
        }

        private static void RemoveEmptyDirs(string root, string dir)
        {
            string[] subdirs;
            try
            {
                subdirs = Directory.GetDirectories(dir);
            }
            catch
            {
                return;
            }

            foreach (var sub in subdirs)
            {
                RemoveEmptyDirs(root, sub);
            }

            if (!string.Equals(
                    Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase)
                && !IsProtectedDir(root, dir)
                && Directory.Exists(dir)
                && Directory.GetFiles(dir).Length == 0
                && Directory.GetDirectories(dir).Length == 0)
            {
                try
                {
                    Directory.Delete(dir);
                    Console.WriteLine($"Removed empty directory '{GetRelativePath(root, dir)}'");
                }
                catch
                {
                }
            }
        }

        private static bool IsProtectedDir(string root, string dir)
        {
            var rel = GetRelativePath(root, dir).Replace('/', '\\').Trim('\\');
            if (UpdateReconcile.ProtectedDirs.Any(d => UpdateReconcile.IsUnderDir(rel, d)))
            {
                return true;
            }

            var first = rel.Split('\\')[0];
            return first.StartsWith("_backup_", StringComparison.OrdinalIgnoreCase);
        }

        private static string FindUpdatePluginDirectory(string rootDir)
        {
            var directPath = Path.Combine(rootDir, LaunchBoxPaths.PluginFolderName);
            if (Directory.Exists(directPath))
            {
                return directPath;
            }

            var found = Directory.GetDirectories(rootDir, LaunchBoxPaths.PluginFolderName, SearchOption.AllDirectories);
            if (found.Length > 0)
            {
                return found[0];
            }

            var dllPaths = Directory.GetFiles(rootDir, UpdateConstants.PluginAssemblyFileName, SearchOption.AllDirectories);
            return dllPaths.Length > 0 ? Path.GetDirectoryName(dllPaths[0]) : null;
        }

        private static string ReadPendingVersion(string updateDir)
        {
            try
            {
                var path = Path.Combine(updateDir, UpdateConstants.PendingVersionFileName);
                if (File.Exists(path))
                {
                    return File.ReadAllText(path).Trim();
                }
            }
            catch (Exception ex)
            {
                LogToFile("ApplyUpdate: could not read pending version: " + ex.Message);
            }

            return null;
        }

        private static bool ReadPendingTemplates(string updateDir)
        {
            try
            {
                var path = Path.Combine(updateDir, UpdateConstants.PendingTemplatesFileName);
                return File.Exists(path) && File.ReadAllText(path).Trim() == "1";
            }
            catch
            {
                return false;
            }
        }

        private static bool VerifyInstalledVersion(string pluginDir, string expectedVersion)
        {
            try
            {
                var expected = UpdateVersions.Parse(expectedVersion);
                if (expected == null)
                {
                    return true;
                }

                var coreDll = Path.Combine(pluginDir, UpdateConstants.CoreAssemblyFileName);
                if (!File.Exists(coreDll))
                {
                    return false;
                }

                var installed = UpdateVersions.Normalize(AssemblyName.GetAssemblyName(coreDll).Version);
                return installed != null && installed == expected;
            }
            catch (Exception ex)
            {
                LogToFile("ApplyUpdate: could not verify installed version: " + ex.Message);
                return true;
            }
        }

        private static void WaitForLaunchBoxExit()
        {
            for (var i = 0; i < 60; i++)
            {
                var remaining = Process.GetProcessesByName("LaunchBox");
                if (remaining.Length == 0)
                {
                    return;
                }

                Thread.Sleep(500);
            }

            LogToFile("ApplyUpdate: LaunchBox processes still alive after 30s, forcing kill");
            foreach (var proc in Process.GetProcessesByName("LaunchBox"))
            {
                try
                {
                    proc.Kill();
                }
                catch
                {
                }
            }

            Thread.Sleep(2000);
        }

        private static void KillLaunchBox()
        {
            var processes = Process.GetProcessesByName("LaunchBox");
            LogToFile($"Found {processes.Length} LaunchBox process(es)");
            foreach (var proc in processes)
            {
                try
                {
                    proc.Kill();
                    LogToFile($"Killed process: {proc.ProcessName} (PID: {proc.Id})");
                }
                catch (Exception ex)
                {
                    LogToFile($"Could not kill process {proc.ProcessName}: {ex.Message}");
                }
            }
        }

        private static void StartLaunchBoxIfExists(string launchBoxExe)
        {
            CloseStatusForm();

            if (string.IsNullOrEmpty(launchBoxExe) || !File.Exists(launchBoxExe))
            {
                LogToFile($"ApplyUpdate: LaunchBox.exe NOT FOUND at: {launchBoxExe}");
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = launchBoxExe,
                    WorkingDirectory = Path.GetDirectoryName(launchBoxExe)
                });
                LogToFile("ApplyUpdate: LaunchBox restarted successfully");
            }
            catch (Exception ex)
            {
                LogToFile("ApplyUpdate: could not restart LaunchBox: " + ex.Message);
            }
        }

        private static void MarkApplyFailed(string updateDir)
        {
            try
            {
                Directory.CreateDirectory(updateDir);
                File.WriteAllText(
                    Path.Combine(updateDir, UpdateConstants.FailedMarkerFileName),
                    DateTime.UtcNow.ToString("o"));
                LogToFile("ApplyUpdate: failure marker written");
            }
            catch (Exception ex)
            {
                LogToFile("ApplyUpdate: could not write failure marker: " + ex.Message);
            }
        }

        private static void CleanupUpdateDir(string updateDir)
        {
            try
            {
                if (Directory.Exists(updateDir))
                {
                    Directory.Delete(updateDir, true);
                }

                LogToFile($"ApplyUpdate: removed update dir {updateDir}");
            }
            catch (Exception ex)
            {
                LogToFile("ApplyUpdate: could not remove update dir: " + ex.Message);
            }
        }

        private static void Fail(string message, string launchBoxExe)
        {
            Console.Error.WriteLine(message);
            LogToFile("ApplyUpdate failed: " + message);
            StartLaunchBoxIfExists(launchBoxExe);
            CloseStatusForm();
        }

        private static void CloseStatusForm()
        {
            try
            {
                var close = _closeStatusForm;
                _closeStatusForm = null;
                close?.Invoke();
            }
            catch
            {
            }
        }

        private static string GetRelativePath(string root, string full)
        {
            var rootFull = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            var fullPath = Path.GetFullPath(full);
            return fullPath.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase)
                ? fullPath.Substring(rootFull.Length)
                : fullPath;
        }

        private static void SetupLogging(string pluginDir)
        {
            try
            {
                _logDir = Path.Combine(pluginDir, "Logs");
                Directory.CreateDirectory(_logDir);
                _logFile = Path.Combine(_logDir, $"update-{DateTime.Now:yyyy-MM-dd}.log");
            }
            catch
            {
            }
        }

        private static void LogToFile(string message)
        {
            try
            {
                if (string.IsNullOrEmpty(_logFile))
                {
                    return;
                }

                lock (LogLock)
                {
                    Directory.CreateDirectory(_logDir);
                    File.AppendAllText(
                        _logFile,
                        $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}",
                        new UTF8Encoding(false));
                }
            }
            catch
            {
            }
        }

        private static void InitializeLocale(string pluginDir)
        {
            try
            {
                var folder = Path.Combine(pluginDir, "Locales");
                string language = null;
                try
                {
                    var root = Path.GetFullPath(Path.Combine(pluginDir, "..", "..", ".."));
                    if (Directory.Exists(Path.Combine(root, "LaunchBox")))
                    {
                        language = SettingsStore.Load(new LaunchBoxPaths(root)).Language;
                    }
                }
                catch
                {
                }

                LocaleManager.Initialize(folder, LocaleManager.ResolveLanguage(language));
            }
            catch
            {
            }
        }
    }
}
