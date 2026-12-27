using System;
using System.Collections.Generic;

namespace EmulatorSetup.Core.Models
{
    public enum RegValueKind
    {
        String,
        Dword,
        Binary,
        Other
    }

    public sealed class RegistryValuePlan
    {
        public string SubKey { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public RegValueKind Kind { get; set; } = RegValueKind.String;
        public string StringData { get; set; } = string.Empty;
        public int DwordData { get; set; }
        public byte[] BinaryData { get; set; } = Array.Empty<byte>();
        public bool Managed { get; set; }

        /// <summary>
        /// Raw value template (escaped-token style normalized to plain backslash
        /// tokens) for values whose template line contains a token. Null otherwise.
        /// </summary>
        public string RawValueTemplate { get; set; }

        public RegistryValuePlan Clone() => new RegistryValuePlan
        {
            SubKey = SubKey,
            Name = Name,
            Kind = Kind,
            StringData = StringData,
            DwordData = DwordData,
            BinaryData = BinaryData == null ? Array.Empty<byte>() : (byte[])BinaryData.Clone(),
            Managed = Managed,
            RawValueTemplate = RawValueTemplate
        };

        public string DescribeValue()
        {
            switch (Kind)
            {
                case RegValueKind.Dword: return "dword:" + unchecked((uint)DwordData).ToString("x8");
                case RegValueKind.Binary: return "hex:" + BitConverter.ToString(BinaryData ?? Array.Empty<byte>()).Replace("-", ",").ToLowerInvariant();
                default: return StringData ?? string.Empty;
            }
        }
    }

    public sealed class RegSectionPlan
    {
        public string SubKey { get; set; } = string.Empty;
        public List<RegistryValuePlan> Values { get; set; } = new List<RegistryValuePlan>();
    }

    public sealed class RegistryPlan
    {
        /// <summary>Subkey relative to HKCU that is checked for "target already exists".</summary>
        public string RootSubKey { get; set; } = string.Empty;
        public string BackupName { get; set; } = string.Empty;

        /// <summary>True for .reg templates: seed every value only when the root key is absent.</summary>
        public bool SeedAllWhenRootMissing { get; set; } = true;

        /// <summary>
        /// When true the value is treated as a space-separated list of compatibility
        /// flags (AppCompatFlags\Layers): the desired flag is appended to any
        /// existing flags instead of replacing them.
        /// </summary>
        public bool MergeFlags { get; set; }

        public string TemplatePath { get; set; } = string.Empty;
        public List<RegSectionPlan> Sections { get; set; } = new List<RegSectionPlan>();
    }

    public sealed class RegistryValueData
    {
        public bool Exists { get; set; }
        public RegValueKind Kind { get; set; }
        public string StringValue { get; set; }
        public int DwordValue { get; set; }
        public byte[] BinaryValue { get; set; }

        public string Describe()
        {
            if (!Exists)
            {
                return string.Empty;
            }

            switch (Kind)
            {
                case RegValueKind.Dword: return "dword:" + unchecked((uint)DwordValue).ToString("x8");
                case RegValueKind.Binary: return "hex:" + BitConverter.ToString(BinaryValue ?? Array.Empty<byte>()).Replace("-", ",").ToLowerInvariant();
                default: return StringValue ?? string.Empty;
            }
        }
    }

    /// <summary>
    /// Existing-file patches beyond the generic legacy path rewrite and the
    /// template-derived managed field rebase. Receives the current text, the
    /// fully rendered template and the setup context; returns the new text.
    /// </summary>
    public delegate string ExistingFilePatcher(string existingText, string renderedTemplate, Engine.SetupContext context);

    public sealed class TargetPlan
    {
        public string PlanId { get; set; } = string.Empty;
        public string DisplayTarget { get; set; } = string.Empty;

        /// <summary>Absolute path for file targets.</summary>
        public string TargetPath { get; set; } = string.Empty;

        /// <summary>Template path relative to the Templates root.</summary>
        public string TemplatePath { get; set; } = string.Empty;

        /// <summary>Inline seed used when the target is generated (no template file).</summary>
        public string InlineSeed { get; set; }

        /// <summary>When true an existing file is never patched (only seeded when absent).</summary>
        public bool SeedOnly { get; set; }

        /// <summary>
        /// When true the template only carries managed fields. "Restore template"
        /// patches those fields instead of overwriting the whole existing file,
        /// so unrelated user preferences are preserved.
        /// </summary>
        public bool PartialTemplate { get; set; }

        public ExistingFilePatcher Patcher { get; set; }

        public RegistryPlan Registry { get; set; }

        public bool IsRegistry => Registry != null;
    }
}
