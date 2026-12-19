using System;
using System.Collections.Generic;
using System.IO;
using EmulatorSetup.Core.Engine;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Registry;

namespace EmulatorSetup.Core.Patching
{
    /// <summary>
    /// Applies registry targets (HKCU only) described by a <see cref="TargetPlan"/>.
    /// Template .reg targets seed every value when the root key is absent; when
    /// the root key exists only the managed values (those whose template line
    /// contains a token) are patched. AppCompatFlags targets merge the
    /// compatibility flag into the existing space-separated list.
    /// </summary>
    public static class RegistryApplier
    {
        public static void Apply(
            TargetPlan plan,
            SetupContext context,
            bool dryRun,
            bool restoreTemplate,
            string backupsRoot,
            IRegistryStore store,
            string emulatorKey,
            TargetResult result)
        {
            result.IsRegistry = true;
            if (plan == null || plan.Registry == null)
            {
                result.Action = TargetAction.Skipped;
                result.Error = "Missing registry plan.";
                return;
            }

            if (store == null)
            {
                store = new WindowsRegistryStore();
            }

            try
            {
                var registryPlan = ResolvePlan(plan, context);
                if (registryPlan.MergeFlags)
                {
                    ApplyFlags(plan, registryPlan, backupsRoot, store, emulatorKey, dryRun, result);
                }
                else
                {
                    ApplyTemplatePlan(plan, registryPlan, context, backupsRoot, store, emulatorKey, dryRun, result);
                }
            }
            catch (Exception ex)
            {
                result.Action = TargetAction.Skipped;
                result.Error = ex.Message;
            }
        }

        private static RegistryPlan ResolvePlan(TargetPlan plan, SetupContext context)
        {
            var registryPlan = plan.Registry;
            if (registryPlan.Sections.Count == 0 && !string.IsNullOrEmpty(registryPlan.TemplatePath) && context?.Templates != null)
            {
                var raw = context.Templates.ReadText(registryPlan.TemplatePath);
                var rendered = context.Render(raw);
                return RegFileParser.BuildPlan(
                    rendered,
                    raw,
                    registryPlan.RootSubKey,
                    registryPlan.BackupName,
                    registryPlan.TemplatePath);
            }

            return registryPlan;
        }

        private static void ApplyTemplatePlan(
            TargetPlan plan,
            RegistryPlan registryPlan,
            SetupContext context,
            string backupsRoot,
            IRegistryStore store,
            string emulatorKey,
            bool dryRun,
            TargetResult result)
        {
            var rootExists = store.KeyExists(registryPlan.RootSubKey);
            result.TargetPath = @"HKCU\" + registryPlan.RootSubKey;

            if (!rootExists && registryPlan.SeedAllWhenRootMissing)
            {
                var seeded = 0;
                foreach (var section in registryPlan.Sections)
                {
                    foreach (var value in section.Values)
                    {
                        if (!dryRun)
                        {
                            store.SetValue(value.Clone());
                        }

                        seeded++;
                    }
                }

                result.Action = TargetAction.Create;
                result.Detail = seeded > 0 ? "detail.registrySeeded" : "detail.unchanged";
                if (seeded == 0)
                {
                    result.Action = TargetAction.Unchanged;
                }

                return;
            }

            var pending = new List<KeyValuePair<RegistryValuePlan, RegistryValueData>>();
            var changes = new List<FieldChange>();
            var backupPath = BuildBackupPath(backupsRoot, emulatorKey, registryPlan);

            foreach (var section in registryPlan.Sections)
            {
                foreach (var value in section.Values)
                {
                    if (!value.Managed)
                    {
                        continue;
                    }

                    var current = store.GetValue(value.SubKey, value.Name);
                    var replacement = value.Clone();

                    if (replacement.Kind == RegValueKind.Dword)
                    {
                        if (current.Exists && current.Kind == RegValueKind.Dword && current.DwordValue == replacement.DwordData)
                        {
                            continue;
                        }

                        pending.Add(new KeyValuePair<RegistryValuePlan, RegistryValueData>(replacement, current));
                        changes.Add(new FieldChange
                        {
                            Location = FormatLocation(replacement),
                            OldValue = Describe(current),
                            NewValue = replacement.DescribeValue()
                        });
                    }
                    else if (replacement.Kind == RegValueKind.Binary)
                    {
                        if (current.Exists && current.Kind == RegValueKind.Binary && BytesEqual(current.BinaryValue, replacement.BinaryData))
                        {
                            continue;
                        }

                        pending.Add(new KeyValuePair<RegistryValuePlan, RegistryValueData>(replacement, current));
                        changes.Add(new FieldChange
                        {
                            Location = FormatLocation(replacement),
                            OldValue = Describe(current),
                            NewValue = replacement.DescribeValue()
                        });
                    }
                    else
                    {
                        var existing = current.Exists && current.Kind == RegValueKind.String
                            ? (current.StringValue ?? string.Empty)
                            : string.Empty;

                        var resolved = string.IsNullOrEmpty(replacement.RawValueTemplate)
                            ? replacement.StringData
                            : PathValueResolver.Resolve(existing, replacement.StringData, replacement.RawValueTemplate, context);

                        resolved = resolved ?? string.Empty;

                        if (current.Exists && current.Kind == RegValueKind.String &&
                            string.Equals(existing, resolved, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        replacement.StringData = resolved;
                        pending.Add(new KeyValuePair<RegistryValuePlan, RegistryValueData>(replacement, current));
                        changes.Add(new FieldChange
                        {
                            Location = FormatLocation(replacement),
                            OldValue = Describe(current),
                            NewValue = resolved
                        });
                    }
                }
            }

            if (pending.Count == 0)
            {
                result.Action = TargetAction.Unchanged;
                result.Detail = "detail.unchanged";
                return;
            }

            if (!dryRun)
            {
                if (rootExists)
                {
                    store.BackupKey(registryPlan.RootSubKey, backupPath);
                }

                foreach (var pair in pending)
                {
                    store.SetValue(pair.Key);
                }
            }

            result.Action = TargetAction.Update;
            result.Detail = "detail.registryUpdated";
            result.Changes = changes;
            if (rootExists)
            {
                result.BackupPath = backupPath;
            }
        }

        private static void ApplyFlags(
            TargetPlan plan,
            RegistryPlan registryPlan,
            string backupsRoot,
            IRegistryStore store,
            string emulatorKey,
            bool dryRun,
            TargetResult result)
        {
            var pending = new List<KeyValuePair<RegistryValuePlan, RegistryValueData>>();
            var changes = new List<FieldChange>();
            var backupPath = BuildBackupPath(backupsRoot, emulatorKey, registryPlan);
            var anyKeyExists = false;

            foreach (var section in registryPlan.Sections)
            {
                foreach (var value in section.Values)
                {
                    anyKeyExists |= store.KeyExists(value.SubKey);
                    var current = store.GetValue(value.SubKey, value.Name);
                    var flag = value.StringData ?? string.Empty;

                    if (current.Exists && current.Kind == RegValueKind.String && ContainsFlag(current.StringValue, flag))
                    {
                        continue;
                    }

                    var existing = current.Exists && current.Kind == RegValueKind.String
                        ? (current.StringValue ?? string.Empty).Trim()
                        : string.Empty;

                    var replacement = value.Clone();
                    replacement.StringData = existing.Length == 0 ? flag : existing + " " + flag;
                    pending.Add(new KeyValuePair<RegistryValuePlan, RegistryValueData>(replacement, current));
                    changes.Add(new FieldChange
                    {
                        Location = FormatLocation(replacement),
                        OldValue = Describe(current),
                        NewValue = replacement.StringData
                    });
                }
            }

            if (pending.Count == 0)
            {
                result.Action = TargetAction.Unchanged;
                result.Detail = "detail.unchanged";
                return;
            }

            if (!dryRun)
            {
                if (anyKeyExists)
                {
                    var backupSubKey = pending[0].Key.SubKey;
                    store.BackupKey(backupSubKey, backupPath);
                }

                foreach (var pair in pending)
                {
                    store.SetValue(pair.Key);
                }
            }

            result.Action = TargetAction.Update;
            result.Detail = "detail.registryUpdated";
            result.Changes = changes;
            if (anyKeyExists)
            {
                result.BackupPath = backupPath;
            }
        }

        public static bool ContainsFlag(string existing, string flag)
        {
            if (string.IsNullOrWhiteSpace(existing) || string.IsNullOrWhiteSpace(flag))
            {
                return false;
            }

            foreach (var token in existing.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (string.Equals(token, flag.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static string BuildBackupPath(string backupsRoot, string emulatorKey, RegistryPlan registryPlan)
        {
            var name = string.IsNullOrWhiteSpace(registryPlan.BackupName)
                ? "registry"
                : registryPlan.BackupName;
            return Path.Combine(backupsRoot ?? string.Empty, emulatorKey ?? "emulator", name + ".reg");
        }

        private static string FormatLocation(RegistryValuePlan value)
            => @"HKCU\" + value.SubKey + "\\" + value.Name;

        private static string Describe(RegistryValueData data)
            => data == null || !data.Exists ? string.Empty : data.Describe();

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            a = a ?? Array.Empty<byte>();
            b = b ?? Array.Empty<byte>();
            if (a.Length != b.Length)
            {
                return false;
            }

            for (var i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
