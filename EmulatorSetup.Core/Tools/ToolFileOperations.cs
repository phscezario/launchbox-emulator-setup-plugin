using System;
using System.IO;
using EmulatorSetup.Core.IO;

namespace EmulatorSetup.Core.Tools
{
    /// <summary>
    /// Shared backup/copy helpers for support tools. Existing backups are never
    /// overwritten, and existing destination files are backed up before they are
    /// replaced.
    /// </summary>
    public static class ToolFileOperations
    {
        public static string BackupOnce(string sourceFile, string backupDir)
        {
            if (string.IsNullOrWhiteSpace(sourceFile) || !File.Exists(sourceFile))
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(backupDir))
            {
                return null;
            }

            Directory.CreateDirectory(backupDir);
            var backupPath = Path.Combine(backupDir, Path.GetFileName(sourceFile) + ".bak");
            if (!File.Exists(backupPath))
            {
                File.Copy(sourceFile, backupPath, overwrite: false);
            }

            return backupPath;
        }

        public static string BackupOnce(string sourceFile, string backupDir, string relativeFileName)
        {
            if (string.IsNullOrWhiteSpace(sourceFile) || !File.Exists(sourceFile) || string.IsNullOrWhiteSpace(backupDir))
            {
                return null;
            }

            var target = Path.Combine(backupDir, (relativeFileName ?? Path.GetFileName(sourceFile)) + ".bak");
            var dir = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            if (!File.Exists(target))
            {
                File.Copy(sourceFile, target, overwrite: false);
            }

            return target;
        }

        public static bool FilesEqual(string first, string second)
        {
            if (!File.Exists(first) || !File.Exists(second))
            {
                return false;
            }

            var infoA = new FileInfo(first);
            var infoB = new FileInfo(second);
            if (infoA.Length != infoB.Length)
            {
                return false;
            }

            var bytesA = File.ReadAllBytes(first);
            var bytesB = File.ReadAllBytes(second);
            if (bytesA.Length != bytesB.Length)
            {
                return false;
            }

            for (var i = 0; i < bytesA.Length; i++)
            {
                if (bytesA[i] != bytesB[i])
                {
                    return false;
                }
            }

            return true;
        }

        public static ToolOutcome CopyFileBytes(
            string sourcePath,
            string destinationPath,
            string backupDir,
            bool dryRun,
            string itemName = null)
        {
            var item = string.IsNullOrWhiteSpace(itemName) ? Path.GetFileName(sourcePath) : itemName;

            if (!File.Exists(sourcePath))
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Missing,
                    TargetPath = destinationPath,
                    Message = "tools.message.sourceMissing"
                };
            }

            var destinationExisted = File.Exists(destinationPath);
            if (destinationExisted && FilesEqual(sourcePath, destinationPath))
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Unchanged,
                    TargetPath = destinationPath,
                    Message = "tools.message.unchanged"
                };
            }

            if (dryRun)
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Planned,
                    TargetPath = destinationPath,
                    Message = destinationExisted ? "tools.message.wouldReplace" : "tools.message.wouldCreate"
                };
            }

            string backupPath = null;
            if (destinationExisted)
            {
                backupPath = BackupOnce(destinationPath, backupDir);
            }

            SafeFileWriter.WriteAllBytes(destinationPath, File.ReadAllBytes(sourcePath));
            return new ToolOutcome
            {
                Item = item,
                Status = ToolActionStatus.Done,
                TargetPath = destinationPath,
                BackupPath = backupPath ?? string.Empty,
                Message = destinationExisted ? "tools.message.replaced" : "tools.message.created"
            };
        }

        public static ToolOutcome CopyTextFile(
            string sourcePath,
            string destinationPath,
            string backupDir,
            bool dryRun,
            string itemName = null,
            Func<string, string> transform = null)
        {
            var item = string.IsNullOrWhiteSpace(itemName) ? Path.GetFileName(sourcePath) : itemName;
            if (!File.Exists(sourcePath))
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Missing,
                    TargetPath = destinationPath,
                    Message = "tools.message.sourceMissing"
                };
            }

            var content = File.ReadAllText(sourcePath);
            if (transform != null)
            {
                content = transform(content);
            }

            if (File.Exists(destinationPath))
            {
                var existing = File.ReadAllText(destinationPath);
                if (string.Equals(existing, content, StringComparison.Ordinal))
                {
                    return new ToolOutcome
                    {
                        Item = item,
                        Status = ToolActionStatus.Unchanged,
                        TargetPath = destinationPath,
                        Message = "tools.message.unchanged"
                    };
                }
            }

            var destinationExisted = File.Exists(destinationPath);
            if (dryRun)
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Planned,
                    TargetPath = destinationPath,
                    Message = destinationExisted ? "tools.message.wouldReplace" : "tools.message.wouldCreate"
                };
            }

            string backupPath = null;
            if (destinationExisted)
            {
                backupPath = BackupOnce(destinationPath, backupDir);
            }

            SafeFileWriter.WriteAllText(destinationPath, content);
            return new ToolOutcome
            {
                Item = item,
                Status = ToolActionStatus.Done,
                TargetPath = destinationPath,
                BackupPath = backupPath ?? string.Empty,
                Message = destinationExisted ? "tools.message.replaced" : "tools.message.created"
            };
        }
    }
}
