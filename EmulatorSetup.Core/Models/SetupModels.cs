using System;
using System.Collections.Generic;

namespace EmulatorSetup.Core.Models
{
    public enum EmulatorStatus
    {
        Active,
        PresentNotRegistered,
        NotInstalled
    }

    public enum TargetAction
    {
        Create,
        Update,
        Unchanged,
        Skipped
    }

    public enum RomRootSource
    {
        Override,
        Global,
        Romm,
        Detected,
        Default
    }

    public sealed class RomRootResolution
    {
        /// <summary>
        /// Per-emulator ROM root: the base root plus this emulator's system
        /// subfolder below romm\roms (e.g. ...\romm\roms\GBA).
        /// </summary>
        public string Path { get; set; } = string.Empty;

        /// <summary>
        /// Shared base root before the system subfolder (e.g. ...\romm\roms).
        /// Templates already include their system folder, so rendering uses
        /// this base root.
        /// </summary>
        public string BasePath { get; set; } = string.Empty;

        public RomRootSource Source { get; set; }

        public string SourceKey
        {
            get
            {
                switch (Source)
                {
                    case RomRootSource.Override: return "source.override";
                    case RomRootSource.Global: return "source.global";
                    case RomRootSource.Romm: return "source.romm";
                    case RomRootSource.Detected: return "source.detected";
                    default: return "source.default";
                }
            }
        }
    }

    public sealed class RommSettingsInfo
    {
        public bool Found { get; set; }
        public string FilePath { get; set; } = string.Empty;
        public string RomsPath { get; set; } = string.Empty;
        public string Error { get; set; } = string.Empty;
    }

    public sealed class EmulatorDetection
    {
        public EmulatorDefinition Definition { get; set; }
        public bool Registered { get; set; }
        public bool ExecutablePresent { get; set; }
        public EmulatorStatus Status { get; set; }
        public string MatchedExecutablePath { get; set; } = string.Empty;
        public List<string> RegisteredTitles { get; set; } = new List<string>();
        public List<string> RegisteredApplicationPaths { get; set; } = new List<string>();
    }

    public sealed class FieldChange
    {
        public string Location { get; set; } = string.Empty;
        public string OldValue { get; set; } = string.Empty;
        public string NewValue { get; set; } = string.Empty;

        public override string ToString()
            => string.IsNullOrEmpty(Location) ? $"{OldValue} -> {NewValue}" : $"{Location}: {OldValue} -> {NewValue}";
    }

    public sealed class TargetResult
    {
        public string PlanId { get; set; } = string.Empty;
        public string DisplayTarget { get; set; } = string.Empty;
        public string TargetPath { get; set; } = string.Empty;
        public bool IsRegistry { get; set; }
        public TargetAction Action { get; set; } = TargetAction.Unchanged;
        public string Detail { get; set; } = string.Empty;
        public List<FieldChange> Changes { get; set; } = new List<FieldChange>();
        public string BackupPath { get; set; } = string.Empty;
        public string Error { get; set; } = string.Empty;

        public bool HasChanges => Action == TargetAction.Create || Action == TargetAction.Update;
    }

    public sealed class EmulatorResult
    {
        public string Key { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public EmulatorStatus Status { get; set; }
        public bool Processed { get; set; }
        public string SkipReasonKey { get; set; } = string.Empty;
        public string RomRoot { get; set; } = string.Empty;
        public string RomRootSourceKey { get; set; } = "source.default";
        public string InputType { get; set; } = Rendering.EmulatorInputTypes.Gamepad;
        public int PinballWidth { get; set; }
        public int PinballHeight { get; set; }
        public List<TargetResult> Targets { get; set; } = new List<TargetResult>();
        public List<string> NotesKeys { get; set; } = new List<string>();
        public List<string> Details { get; set; } = new List<string>();
        public string RestoreTemplateNotice { get; set; } = string.Empty;
        public string Error { get; set; } = string.Empty;

        public int CreatedCount => CountBy(TargetAction.Create);
        public int UpdatedCount => CountBy(TargetAction.Update);
        public int UnchangedCount => CountBy(TargetAction.Unchanged);
        public int SkippedCount => CountBy(TargetAction.Skipped);
        public int ErrorCount
        {
            get
            {
                var count = string.IsNullOrEmpty(Error) ? 0 : 1;
                foreach (var target in Targets)
                {
                    if (!string.IsNullOrEmpty(target.Error))
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        private int CountBy(TargetAction action)
        {
            var count = 0;
            foreach (var target in Targets)
            {
                if (target.Action == action)
                {
                    count++;
                }
            }

            return count;
        }
    }

    public sealed class SetupRunResult
    {
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public string InstallRoot { get; set; } = string.Empty;
        public bool DryRun { get; set; }
        public bool RestoreTemplate { get; set; }
        public string RommSettingsPath { get; set; } = string.Empty;
        public bool RommSettingsFound { get; set; }
        public string RommRomsPath { get; set; } = string.Empty;
        public string DetectedRomRootHint { get; set; } = string.Empty;
        public List<EmulatorResult> Emulators { get; set; } = new List<EmulatorResult>();
        public string Error { get; set; } = string.Empty;

        public int CreatedCount { get { var n = 0; foreach (var e in Emulators) n += e.CreatedCount; return n; } }
        public int UpdatedCount { get { var n = 0; foreach (var e in Emulators) n += e.UpdatedCount; return n; } }
        public int UnchangedCount { get { var n = 0; foreach (var e in Emulators) n += e.UnchangedCount; return n; } }
        public int SkippedCount { get { var n = 0; foreach (var e in Emulators) n += e.SkippedCount; return n; } }
        public int ErrorCount { get { var n = string.IsNullOrEmpty(Error) ? 0 : 1; foreach (var e in Emulators) n += e.ErrorCount; return n; } }
        public bool AnyChanges => CreatedCount > 0 || UpdatedCount > 0;
    }

    public sealed class RunOptions
    {
        public bool DryRun { get; set; }
        public bool RestoreTemplate { get; set; }
        public string DetectedRomRootHint { get; set; } = string.Empty;

        /// <summary>
        /// Fallback resolution used for Visual Pinball when PinballWidth /
        /// PinballHeight are 0 ("use the primary screen"). The UI passes the
        /// real primary screen bounds; when 0 the runner falls back to 1920x1080.
        /// </summary>
        public int ScreenWidth { get; set; }
        public int ScreenHeight { get; set; }

        /// <summary>
        /// Registry store used for HKCU targets. Defaults to the real Windows
        /// registry; tests can replace it.
        /// </summary>
        public Registry.IRegistryStore RegistryStore { get; set; }

        /// <summary>
        /// When non-null, only these emulator keys are processed. Explicit targets
        /// are applied while the executable is present (even if not registered in
        /// LaunchBox). When null, only Active emulators are processed.
        /// </summary>
        public IReadOnlyList<string> OnlyEmulators { get; set; }
    }
}
