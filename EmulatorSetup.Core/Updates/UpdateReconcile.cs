using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EmulatorSetup.Core.Updates
{
    /// <summary>What the CLI updater should do with one file from the update package.</summary>
    public enum UpdateCopyAction
    {
        /// <summary>Leave the destination untouched.</summary>
        Skip,

        /// <summary>Copy the package file over the destination.</summary>
        Copy,

        /// <summary>Back up the existing destination, then copy the package file over it.</summary>
        CopyAndBackup
    }

    /// <summary>
    /// Pure set/plan logic for applying a plugin update, UI- and IO-free so it
    /// can be unit tested. The CLI performs the actual copies and deletions.
    ///
    /// Repo-specific safety rules:
    /// - <c>settings.json</c> is never overwritten (only seeded when missing);
    /// - <c>Logs</c>, <c>Backups</c>, <c>Vendor</c> (except <c>Vendor\README.md</c>),
    ///   <c>Modes\Generated</c> and <c>Templates</c> are never deleted;
    /// - <c>Templates</c> are user-editable: by default only missing templates
    ///   are added; when the user opts in, package templates overwrite existing
    ///   files after a backup, and extra templates are still never deleted.
    /// </summary>
    public static class UpdateReconcile
    {
        /// <summary>Runtime files inside the plugin folder that are never overwritten or deleted.</summary>
        public static readonly string[] ProtectedFiles =
        {
            "settings.json"
        };

        /// <summary>Runtime directories (relative) whose contents are never deleted.</summary>
        public static readonly string[] ProtectedDirs =
        {
            "Logs",
            "Backups",
            "Vendor",
            "Templates",
            @"Modes\Generated"
        };

        /// <summary>
        /// Returns the deployed relative paths that can be removed: neither part
        /// of the package nor protected. Comparison is case-insensitive and
        /// separator-agnostic.
        /// </summary>
        public static List<string> ComputeObsoleteFiles(
            IEnumerable<string> deployedRelativePaths,
            IEnumerable<string> packageRelativePaths,
            IEnumerable<string> protectedFiles = null,
            IEnumerable<string> protectedDirs = null)
        {
            var package = new HashSet<string>(
                (packageRelativePaths ?? Enumerable.Empty<string>())
                    .Select(Normalize)
                    .Where(p => p != null),
                StringComparer.OrdinalIgnoreCase);

            var protectedFileList = (protectedFiles ?? ProtectedFiles)
                .Select(Normalize)
                .Where(p => p != null)
                .ToList();

            var protectedDirList = (protectedDirs ?? ProtectedDirs)
                .Select(Normalize)
                .Where(p => p != null)
                .ToList();

            var obsolete = new List<string>();
            foreach (var raw in deployedRelativePaths ?? Enumerable.Empty<string>())
            {
                var path = Normalize(raw);
                if (path == null)
                {
                    continue;
                }

                if (package.Contains(path))
                {
                    continue;
                }

                if (protectedFileList.Any(f => string.Equals(f, path, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                if (protectedDirList.Any(d => IsUnderDir(path, d)))
                {
                    continue;
                }

                if (IsProtectedBackupPath(path))
                {
                    continue;
                }

                obsolete.Add(path);
            }

            return obsolete;
        }

        /// <summary>True when <paramref name="relativePath"/> is the directory itself or inside it.</summary>
        public static bool IsUnderDir(string relativePath, string directory)
        {
            var path = Normalize(relativePath);
            var dir = Normalize(directory);
            if (path == null || dir == null)
            {
                return false;
            }

            return string.Equals(path, dir, StringComparison.OrdinalIgnoreCase)
                || path.StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsTemplatesPath(string relativePath)
        {
            return IsUnderDir(relativePath, "Templates");
        }

        /// <summary>
        /// Deploy-Plugin.ps1 keeps previous builds in <c>_backup_&lt;timestamp&gt;</c>
        /// folders, and setup/restore actions keep <c>.bak</c> copies. Neither is
        /// ever part of the update package, so reconciliation must never delete them.
        /// </summary>
        public static bool IsProtectedBackupPath(string relativePath)
        {
            var path = Normalize(relativePath);
            if (path == null)
            {
                return false;
            }

            if (path.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var first = path.Split('\\')[0];
            return first.StartsWith("_backup_", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Decides how a package file should be handled. Pure: the caller
        /// supplies whether the destination exists and the user's template choice.
        /// </summary>
        public static UpdateCopyAction DecideCopy(string relativePath, bool destinationExists, bool updateTemplates)
        {
            var rel = Normalize(relativePath);
            if (rel == null)
            {
                return UpdateCopyAction.Skip;
            }

            // User settings: seed only when missing, never overwrite.
            if (string.Equals(rel, "settings.json", StringComparison.OrdinalIgnoreCase))
            {
                return destinationExists ? UpdateCopyAction.Skip : UpdateCopyAction.Copy;
            }

            // Runtime data folders are never shipped in the package and must never be replaced.
            if (IsUnderDir(rel, "Logs") || IsUnderDir(rel, "Backups") || IsUnderDir(rel, @"Modes\Generated"))
            {
                return UpdateCopyAction.Skip;
            }

            // Vendor is user-managed: refresh only the tracked README.
            if (IsUnderDir(rel, "Vendor"))
            {
                return string.Equals(rel, @"Vendor\README.md", StringComparison.OrdinalIgnoreCase)
                    ? UpdateCopyAction.Copy
                    : UpdateCopyAction.Skip;
            }

            // Templates are user-editable: new templates always arrive, existing
            // ones only change when the user opts in (with a backup first).
            if (IsTemplatesPath(rel))
            {
                if (!destinationExists)
                {
                    return UpdateCopyAction.Copy;
                }

                return updateTemplates ? UpdateCopyAction.CopyAndBackup : UpdateCopyAction.Skip;
            }

            return UpdateCopyAction.Copy;
        }

        /// <summary>Backup folder (relative to the plugin folder) for a template update.</summary>
        public static string BackupRelativePath(string timestamp, string relativePath)
        {
            var rel = Normalize(relativePath) ?? string.Empty;
            var stamp = string.IsNullOrWhiteSpace(timestamp) ? "Update" : "Update_" + timestamp.Trim();
            return Normalize(Path.Combine("Backups", stamp, rel));
        }

        private static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            return path.Replace('/', '\\').Trim().Trim('\\');
        }
    }
}
