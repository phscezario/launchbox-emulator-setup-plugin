using System;
using System.Collections.Generic;
using System.Text;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Models;

namespace EmulatorSetup.Core.Reporting
{
    /// <summary>
    /// Turns setup run results (and dry-run previews) into localized text for the
    /// UI report boxes and the CLI.
    /// </summary>
    public static class RunReportFormatter
    {
        public static string ActionLabel(TargetAction action)
        {
            switch (action)
            {
                case TargetAction.Create: return LocaleManager.Get("action.create");
                case TargetAction.Update: return LocaleManager.Get("action.update");
                case TargetAction.Unchanged: return LocaleManager.Get("action.unchanged");
                default: return LocaleManager.Get("action.skipped");
            }
        }

        public static string StatusLabel(EmulatorStatus status)
        {
            switch (status)
            {
                case EmulatorStatus.Active: return LocaleManager.Get("status.active");
                case EmulatorStatus.PresentNotRegistered: return LocaleManager.Get("status.presentNotRegistered");
                default: return LocaleManager.Get("status.notInstalled");
            }
        }

        public static string InputLabel(string inputType)
        {
            var normalized = Rendering.EmulatorInputTypes.Normalize(inputType);
            return LocaleManager.Get(normalized == Rendering.EmulatorInputTypes.Arcade ? "input.arcade" : "input.gamepad");
        }

        public static string SourceLabel(string sourceKey)
        {
            if (string.IsNullOrWhiteSpace(sourceKey))
            {
                return LocaleManager.Get("source.default");
            }

            return LocaleManager.Get(sourceKey);
        }

        public static string DescribeTargetDetail(TargetResult target)
        {
            if (target == null)
            {
                return string.Empty;
            }

            var key = string.IsNullOrWhiteSpace(target.Detail) ? "detail.unchanged" : target.Detail;
            var changes = target.Changes == null ? 0 : target.Changes.Count;
            switch (key)
            {
                case "detail.updatedFields":
                case "detail.registryUpdated":
                    return LocaleManager.Get(key, changes);
                default:
                    return LocaleManager.Get(key);
            }
        }

        public static string FormatTarget(TargetResult target, int maxChanges = 50)
        {
            var sb = new StringBuilder();
            if (target == null)
            {
                return string.Empty;
            }

            sb.Append("  ");
            sb.Append(ActionLabel(target.Action));
            sb.Append(" — ");
            sb.Append(target.DisplayTarget ?? string.Empty);
            sb.Append(": ");
            sb.Append(DescribeTargetDetail(target));
            if (!string.IsNullOrEmpty(target.Error))
            {
                sb.Append(" — ");
                sb.Append(LocaleManager.Get("message.error", target.Error));
            }

            if (target.Changes != null)
            {
                var shown = 0;
                foreach (var change in target.Changes)
                {
                    if (shown >= maxChanges)
                    {
                        sb.AppendLine();
                        sb.Append(LocaleManager.Get("report.more_changes", target.Changes.Count - shown));
                        break;
                    }

                    sb.AppendLine();
                    sb.Append(LocaleManager.Get("report.change", change.Location, change.OldValue, change.NewValue));
                    shown++;
                }
            }

            if (!string.IsNullOrWhiteSpace(target.BackupPath) && target.HasChanges)
            {
                sb.AppendLine();
                sb.Append(LocaleManager.Get("report.backup", target.BackupPath));
            }

            return sb.ToString();
        }

        public static string FormatEmulator(EmulatorResult emulator, bool includeTargets = true, int maxChangesPerTarget = 50)
        {
            var sb = new StringBuilder();
            if (emulator == null)
            {
                return string.Empty;
            }

            if (!emulator.Processed)
            {
                var reason = string.IsNullOrWhiteSpace(emulator.SkipReasonKey) ? "skip.notInstalled" : emulator.SkipReasonKey;
                sb.Append(LocaleManager.Get("report.emulator.skipped", emulator.DisplayName, LocaleManager.Get(reason)));
                if (!string.IsNullOrEmpty(emulator.Error))
                {
                    sb.AppendLine();
                    sb.Append(LocaleManager.Get("report.error", emulator.Error));
                }

                return sb.ToString();
            }

            sb.Append(LocaleManager.Get(
                "report.emulator",
                emulator.DisplayName,
                InputLabel(emulator.InputType),
                emulator.RomRoot,
                SourceLabel(emulator.RomRootSourceKey)));

            if (!string.IsNullOrEmpty(emulator.Error))
            {
                sb.AppendLine();
                sb.Append(LocaleManager.Get("report.error", emulator.Error));
            }

            if (includeTargets)
            {
                if (emulator.Targets == null || emulator.Targets.Count == 0)
                {
                    sb.AppendLine();
                    sb.Append(LocaleManager.Get("report.no_targets"));
                }
                else
                {
                    foreach (var target in emulator.Targets)
                    {
                        sb.AppendLine();
                        sb.Append(FormatTarget(target, maxChangesPerTarget));
                    }
                }
            }

            return sb.ToString();
        }

        public static string FormatRun(SetupRunResult result, bool includeSkipped = true, int maxChangesPerTarget = 50)
        {
            if (result == null)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            var modeKey = result.DryRun
                ? "report.mode.dryrun"
                : (result.RestoreTemplate ? "report.mode.restore" : "report.mode.apply");

            sb.AppendLine(LocaleManager.Get("report.header", result.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"), LocaleManager.Get(modeKey)));
            sb.AppendLine(LocaleManager.Get("report.install_root", result.InstallRoot));

            if (result.RommSettingsFound)
            {
                sb.AppendLine(LocaleManager.Get("report.romm.found", result.RommSettingsPath, result.RommRomsPath ?? string.Empty));
            }
            else
            {
                sb.AppendLine(LocaleManager.Get("report.romm.missing", result.RommSettingsPath ?? string.Empty));
            }

            sb.AppendLine(LocaleManager.Get(
                "report.hint",
                string.IsNullOrWhiteSpace(result.DetectedRomRootHint) ? LocaleManager.Get("configure.hint.none") : result.DetectedRomRootHint));
            sb.AppendLine();

            var processed = 0;
            if (result.Emulators != null)
            {
                foreach (var emulator in result.Emulators)
                {
                    if (emulator.Processed)
                    {
                        processed++;
                    }
                    else if (!includeSkipped)
                    {
                        continue;
                    }

                    sb.AppendLine(FormatEmulator(emulator, includeTargets: true, maxChangesPerTarget: maxChangesPerTarget));
                }
            }

            if (!string.IsNullOrEmpty(result.Error))
            {
                sb.AppendLine(LocaleManager.Get("report.error", result.Error));
            }

            sb.AppendLine();
            sb.Append(LocaleManager.Get(
                "report.summary",
                processed,
                result.CreatedCount,
                result.UpdatedCount,
                result.UnchangedCount,
                result.SkippedCount,
                result.ErrorCount));
            return sb.ToString();
        }
    }
}
