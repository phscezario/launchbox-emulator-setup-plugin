using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EmulatorSetup.Core.Configurators;
using EmulatorSetup.Core.Detection;
using EmulatorSetup.Core.IO;
using EmulatorSetup.Core.Logging;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Patching;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Registry;
using EmulatorSetup.Core.Rendering;
using EmulatorSetup.Core.Resolution;
using EmulatorSetup.Core.Storage;

namespace EmulatorSetup.Core.Engine
{
    /// <summary>
    /// Orchestrates a full setup run: detects which emulators LaunchBox has
    /// registered and which executables exist, resolves the ROM root per
    /// emulator, builds each emulator's target plans and applies them (seed
    /// missing files, patch managed fields in existing files, seed/patch HKCU
    /// registry values). Supports dry-run and template restore.
    /// </summary>
    public sealed class SetupRunner
    {
        private readonly LaunchBoxPaths _paths;

        public SetupRunner(LaunchBoxPaths paths)
        {
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        }

        public LaunchBoxPaths Paths => _paths;

        public SetupRunResult Run(RunOptions options = null)
        {
            var settings = SettingsStore.Load(_paths);
            return Run(settings, options);
        }

        public SetupRunResult Run(PluginSettings settings, RunOptions options = null)
        {
            options = options ?? new RunOptions();
            settings = (settings ?? new PluginSettings()).Clone();
            settings.Normalize();

            var result = new SetupRunResult
            {
                InstallRoot = _paths.InstallRoot,
                DryRun = options.DryRun,
                RestoreTemplate = options.RestoreTemplate
            };

            // A dry run is strictly read-only: it must not create or touch the log directory.
            var log = new SetupLog(_paths.LogsDir, readOnly: options.DryRun);
            try
            {
                var templates = new TemplateStore(_paths);
                var registryStore = options.RegistryStore ?? new WindowsRegistryStore();
                var romm = RommSettingsReader.Read(_paths);
                var detectedHint = !string.IsNullOrWhiteSpace(options.DetectedRomRootHint)
                    ? options.DetectedRomRootHint
                    : GamesXmlReader.FindRomRootHint(_paths);

                result.RommSettingsPath = romm.FilePath;
                result.RommSettingsFound = romm.Found;
                result.RommRomsPath = romm.RomsPath ?? string.Empty;
                result.DetectedRomRootHint = detectedHint ?? string.Empty;

                var detections = EmulatorDetector.DetectAll(_paths, EmulatorCatalog.All);
                var only = options.OnlyEmulators == null
                    ? null
                    : new HashSet<string>(options.OnlyEmulators, StringComparer.OrdinalIgnoreCase);

                foreach (var detection in detections)
                {
                    var definition = detection.Definition;
                    if (only != null && !only.Contains(definition.Key))
                    {
                        continue;
                    }

                    var emulatorResult = new EmulatorResult
                    {
                        Key = definition.Key,
                        DisplayName = EmulatorCatalog.GetDisplayName(definition),
                        Status = detection.Status,
                        NotesKeys = new List<string>(definition.NoteKeys ?? new List<string>())
                    };
                    result.Emulators.Add(emulatorResult);

                    var isActive = detection.Status == EmulatorStatus.Active;
                    if (only == null && !isActive)
                    {
                        emulatorResult.SkipReasonKey = detection.Status == EmulatorStatus.NotInstalled
                            ? "skip.notInstalled"
                            : "skip.notRegistered";
                        continue;
                    }

                    if (only != null && !detection.ExecutablePresent)
                    {
                        emulatorResult.SkipReasonKey = "skip.notInstalled";
                        continue;
                    }

                    if (detection.Status == EmulatorStatus.NotInstalled)
                    {
                        emulatorResult.SkipReasonKey = "skip.notInstalled";
                        continue;
                    }

                    if (!definition.ManagesConfiguration)
                    {
                        emulatorResult.SkipReasonKey = "skip.noManagedConfig";
                        continue;
                    }

                    emulatorResult.Processed = true;
                    ProcessEmulator(
                        emulatorResult,
                        definition,
                        settings,
                        options,
                        romm,
                        detectedHint,
                        templates,
                        registryStore,
                        log,
                        result);
                }

                if (only != null)
                {
                    foreach (var key in only)
                    {
                        if (!EmulatorCatalog.All.Any(d => string.Equals(d.Key, key, StringComparison.OrdinalIgnoreCase)))
                        {
                            result.Emulators.Add(new EmulatorResult
                            {
                                Key = key,
                                DisplayName = key,
                                Status = EmulatorStatus.NotInstalled,
                                SkipReasonKey = "skip.unknown"
                            });
                        }
                    }
                }

                log.Info(
                    $"Run finished{(options.DryRun ? " (dry-run)" : string.Empty)}{(options.RestoreTemplate ? " (restore template)" : string.Empty)}: " +
                    $"created={result.CreatedCount} updated={result.UpdatedCount} unchanged={result.UnchangedCount} " +
                    $"skipped={result.SkippedCount} errors={result.ErrorCount}");
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                log.Error("Run failed", ex);
            }

            return result;
        }

        private void ProcessEmulator(
            EmulatorResult emulatorResult,
            EmulatorDefinition definition,
            PluginSettings settings,
            RunOptions options,
            RommSettingsInfo romm,
            string detectedHint,
            TemplateStore templates,
            IRegistryStore registryStore,
            SetupLog log,
            SetupRunResult runResult)
        {
            try
            {
                var resolution = RomRootResolver.Resolve(settings, definition.Key, romm, _paths, detectedHint);
                emulatorResult.RomRoot = resolution.Path;
                emulatorResult.RomRootSourceKey = resolution.SourceKey;

                // Templates append their own system folder (e.g. {{RomRoot}}\WiiU),
                // so rendering keeps using the shared base root.
                var templateRomRoot = string.IsNullOrWhiteSpace(resolution.BasePath)
                    ? resolution.Path
                    : resolution.BasePath;

                var inputType = EmulatorSettingsResolver.ResolveInputType(settings, definition.Key);
                emulatorResult.InputType = inputType;

                var width = settings.PinballWidth > 0
                    ? settings.PinballWidth
                    : (options.ScreenWidth > 0 ? options.ScreenWidth : 1920);
                var height = settings.PinballHeight > 0
                    ? settings.PinballHeight
                    : (options.ScreenHeight > 0 ? options.ScreenHeight : 1080);
                emulatorResult.PinballWidth = width;
                emulatorResult.PinballHeight = height;

                var context = new SetupContext
                {
                    Paths = _paths,
                    Settings = settings,
                    Definition = definition,
                    Templates = templates,
                    RomRoot = templateRomRoot,
                    InputType = inputType,
                    PinballWidth = width,
                    PinballHeight = height
                };

                var plans = (definition.BuildPlans(context) ?? Enumerable.Empty<TargetPlan>()).ToList();
                var prefix = options.DryRun ? "[dry-run] " : string.Empty;
                log.Info(
                    $"{prefix}{definition.Key}: romRoot={resolution.Path} ({resolution.SourceKey}), " +
                    $"input={context.InputSuffix}, targets={plans.Count}");

                foreach (var plan in plans)
                {
                    var targetResult = new TargetResult
                    {
                        PlanId = plan.PlanId,
                        DisplayTarget = plan.DisplayTarget,
                        TargetPath = plan.TargetPath
                    };

                    if (plan.IsRegistry)
                    {
                        RegistryApplier.Apply(
                            plan,
                            context,
                            options.DryRun,
                            options.RestoreTemplate,
                            _paths.BackupsDir,
                            registryStore,
                            definition.Key,
                            targetResult);
                    }
                    else
                    {
                        ApplyFileTarget(plan, context, templates, options, targetResult);
                    }

                    emulatorResult.Targets.Add(targetResult);
                    LogTarget(log, definition.Key, targetResult, options.DryRun);

                    if (!string.IsNullOrEmpty(targetResult.Error))
                    {
                        log.Error($"{prefix}{definition.Key}: target {targetResult.DisplayTarget} failed: {targetResult.Error}");
                    }
                }

                runResult.DetectedRomRootHint = runResult.DetectedRomRootHint ?? string.Empty;
            }
            catch (Exception ex)
            {
                emulatorResult.Error = ex.Message;
                log.Error($"{definition.Key}: failed", ex);
            }
        }

        private static void ApplyFileTarget(
            TargetPlan plan,
            SetupContext context,
            TemplateStore templates,
            RunOptions options,
            TargetResult result)
        {
            var dryRun = options.DryRun;
            try
            {
                string raw = null;
                string rendered;
                if (!string.IsNullOrEmpty(plan.TemplatePath))
                {
                    raw = templates.ReadText(plan.TemplatePath);
                    rendered = context.Render(raw);
                }
                else
                {
                    rendered = plan.InlineSeed ?? string.Empty;
                }

                var targetPath = plan.TargetPath;
                if (string.IsNullOrWhiteSpace(targetPath))
                {
                    result.Action = TargetAction.Skipped;
                    result.Error = "Target path is empty.";
                    return;
                }

                result.TargetPath = targetPath;

                if (!File.Exists(targetPath))
                {
                    if (!dryRun)
                    {
                        SafeFileWriter.WriteAllText(targetPath, rendered);
                    }

                    result.Action = TargetAction.Create;
                    result.Detail = "detail.seeded";
                    return;
                }

                if (plan.SeedOnly)
                {
                    result.Action = TargetAction.Unchanged;
                    result.Detail = "detail.seedOnlyExisting";
                    return;
                }

                var snapshot = EncodedText.Read(targetPath);
                var existing = snapshot.Text ?? string.Empty;

                if (string.Equals(existing, rendered, StringComparison.Ordinal))
                {
                    result.Action = TargetAction.Unchanged;
                    result.Detail = "detail.unchanged";
                    return;
                }

                var backupPath = targetPath + ".bak";

                if (options.RestoreTemplate && !plan.PartialTemplate)
                {
                    if (!dryRun)
                    {
                        EnsureBackup(targetPath, backupPath);
                        SafeFileWriter.WriteAllText(targetPath, rendered, snapshot);
                    }

                    result.Action = TargetAction.Update;
                    result.Detail = "detail.restored";
                    result.BackupPath = backupPath;
                    return;
                }

                string newText;
                List<FieldChange> changes;
                var detailKey = "detail.updatedFields";

                if (plan.Patcher != null)
                {
                    newText = plan.Patcher(existing, rendered, context) ?? existing;
                    changes = new List<FieldChange>();
                    detailKey = "detail.patched";
                }
                else if (raw != null)
                {
                    var outcome = TemplatePatcher.Patch(existing, raw, rendered, context);
                    newText = outcome.Text ?? existing;
                    changes = outcome.Changes;
                }
                else
                {
                    newText = existing;
                    changes = new List<FieldChange>();
                }

                if (string.Equals(newText, existing, StringComparison.Ordinal))
                {
                    result.Action = TargetAction.Unchanged;
                    result.Detail = "detail.unchanged";
                    return;
                }

                if (!dryRun)
                {
                    EnsureBackup(targetPath, backupPath);
                    SafeFileWriter.WriteAllText(targetPath, newText, snapshot);
                }

                result.Action = TargetAction.Update;
                result.Detail = detailKey;
                result.Changes = changes;
                result.BackupPath = backupPath;
            }
            catch (Exception ex)
            {
                result.Action = TargetAction.Skipped;
                result.Error = ex.Message;
            }
        }

        private static void EnsureBackup(string targetPath, string backupPath)
        {
            if (File.Exists(backupPath))
            {
                return;
            }

            var directory = Path.GetDirectoryName(backupPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.Copy(targetPath, backupPath, overwrite: false);
        }

        private static void LogTarget(SetupLog log, string emulatorKey, TargetResult target, bool dryRun)
        {
            var prefix = dryRun ? "[dry-run] " : string.Empty;
            var action = target.Action.ToString();
            var extra = string.Empty;
            if (!string.IsNullOrEmpty(target.Detail))
            {
                extra = " (" + target.Detail + (target.Changes.Count > 0 ? ", fields=" + target.Changes.Count : string.Empty) + ")";
            }

            if (!string.IsNullOrEmpty(target.BackupPath) && target.HasChanges)
            {
                extra += " backup=" + target.BackupPath;
            }

            log.Info($"{prefix}{emulatorKey} {action} {target.DisplayTarget}{extra}");
            foreach (var change in target.Changes)
            {
                log.Info($"{prefix}  {emulatorKey} {change.Location}: '{change.OldValue}' -> '{change.NewValue}'");
            }
        }
    }
}
