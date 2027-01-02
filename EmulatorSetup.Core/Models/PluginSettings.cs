using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace EmulatorSetup.Core.Models
{
    /// <summary>
    /// Per-emulator overrides. Empty strings mean "inherit the global setting".
    /// </summary>
    public sealed class EmulatorOverride
    {
        /// <summary>Final ROM root used only for this emulator.</summary>
        public string RomsPath { get; set; } = string.Empty;

        /// <summary>"gamepad" or "arcade"; empty inherits the global InputType.</summary>
        public string InputType { get; set; } = string.Empty;

        public bool IsEmpty => string.IsNullOrWhiteSpace(RomsPath) && string.IsNullOrWhiteSpace(InputType);

        public EmulatorOverride Clone() => new EmulatorOverride
        {
            RomsPath = RomsPath ?? string.Empty,
            InputType = InputType ?? string.Empty
        };
    }

    /// <summary>
    /// Plugin settings stored in settings.json inside the plugin folder.
    /// Defaults mirror settings.json shipped with the repository.
    /// </summary>
    public sealed class PluginSettings
    {
        public string InputType { get; set; } = Rendering.EmulatorInputTypes.Gamepad;
        public int PinballWidth { get; set; }
        public int PinballHeight { get; set; }
        public bool RunOnStartup { get; set; } = true;
        public bool AutoUpdateEnabled { get; set; } = true;
        public bool UpdateTemplates { get; set; }
        public bool AdoptRommRomsPath { get; set; } = true;
        public string RomsPath { get; set; } = string.Empty;
        public string Language { get; set; } = "auto";
        public Dictionary<string, EmulatorOverride> Emulators { get; set; } = new Dictionary<string, EmulatorOverride>(StringComparer.OrdinalIgnoreCase);

        public EmulatorOverride GetOverride(string emulatorKey)
        {
            if (string.IsNullOrWhiteSpace(emulatorKey) || Emulators == null)
            {
                return null;
            }

            if (Emulators.TryGetValue(emulatorKey, out var direct))
            {
                return direct;
            }

            foreach (var pair in Emulators)
            {
                if (string.Equals(pair.Key, emulatorKey, StringComparison.OrdinalIgnoreCase))
                {
                    return pair.Value;
                }
            }

            return null;
        }

        public void SetOverride(string emulatorKey, EmulatorOverride value)
        {
            if (string.IsNullOrWhiteSpace(emulatorKey))
            {
                return;
            }

            if (Emulators == null)
            {
                Emulators = new Dictionary<string, EmulatorOverride>(StringComparer.OrdinalIgnoreCase);
            }

            var existingKey = Emulators.Keys.FirstOrDefault(k => string.Equals(k, emulatorKey, StringComparison.OrdinalIgnoreCase));
            if (value == null || value.IsEmpty)
            {
                if (existingKey != null)
                {
                    Emulators.Remove(existingKey);
                }
                else if (Emulators.ContainsKey(emulatorKey))
                {
                    Emulators.Remove(emulatorKey);
                }

                return;
            }

            if (existingKey != null && existingKey != emulatorKey)
            {
                Emulators.Remove(existingKey);
            }

            Emulators[emulatorKey] = value;
        }

        public PluginSettings Clone()
        {
            var clone = new PluginSettings
            {
                InputType = InputType,
                PinballWidth = PinballWidth,
                PinballHeight = PinballHeight,
                RunOnStartup = RunOnStartup,
                AutoUpdateEnabled = AutoUpdateEnabled,
                UpdateTemplates = UpdateTemplates,
                AdoptRommRomsPath = AdoptRommRomsPath,
                RomsPath = RomsPath,
                Language = Language,
                Emulators = new Dictionary<string, EmulatorOverride>(StringComparer.OrdinalIgnoreCase)
            };

            if (Emulators != null)
            {
                foreach (var pair in Emulators)
                {
                    clone.Emulators[pair.Key] = pair.Value?.Clone() ?? new EmulatorOverride();
                }
            }

            return clone;
        }

        /// <summary>
        /// Normalizes values read from disk (null strings, invalid input type,
        /// case-insensitive override keys).
        /// </summary>
        public void Normalize()
        {
            InputType = Rendering.EmulatorInputTypes.Normalize(InputType);
            RomsPath = RomsPath ?? string.Empty;
            Language = string.IsNullOrWhiteSpace(Language) ? "auto" : Language.Trim();

            if (PinballWidth < 0)
            {
                PinballWidth = 0;
            }

            if (PinballHeight < 0)
            {
                PinballHeight = 0;
            }

            var normalized = new Dictionary<string, EmulatorOverride>(StringComparer.OrdinalIgnoreCase);
            if (Emulators != null)
            {
                foreach (var pair in Emulators)
                {
                    if (pair.Value == null)
                    {
                        continue;
                    }

                    var value = pair.Value.Clone();
                    value.RomsPath = (value.RomsPath ?? string.Empty).Trim();
                    value.InputType = Rendering.EmulatorInputTypes.IsValid(value.InputType)
                        ? Rendering.EmulatorInputTypes.Normalize(value.InputType)
                        : string.Empty;

                    if (!value.IsEmpty)
                    {
                        normalized[pair.Key] = value;
                    }
                }
            }

            Emulators = normalized;
        }
    }
}
