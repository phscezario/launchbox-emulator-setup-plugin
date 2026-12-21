using System;
using System.Collections.Generic;

namespace EmulatorSetup.Core.Models
{
    /// <summary>
    /// Static description of an emulator: identity, how LaunchBox registers it,
    /// where its executable lives and which targets its configurator owns.
    /// </summary>
    public sealed class EmulatorDefinition
    {
        public string Key { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;

        /// <summary>Folder below Templates\, or null when the emulator has no managed config.</summary>
        public string TemplateFolder { get; set; }

        /// <summary>Executable paths relative to the LaunchBox install root.</summary>
        public List<string> ExecutableCandidates { get; set; } = new List<string>();

        /// <summary>Case-insensitive fragments matched against LaunchBox emulator titles.</summary>
        public List<string> RegistrationTitles { get; set; } = new List<string>();

        public Func<Engine.SetupContext, IEnumerable<TargetPlan>> BuildPlans { get; set; }

        /// <summary>Locale keys with manual notes shown in the UI.</summary>
        public List<string> NoteKeys { get; set; } = new List<string>();

        /// <summary>
        /// System subfolder below romm\roms for this emulator (e.g. GBA, WiiU).
        /// Empty for emulators without a single system folder (RetroArch).
        /// </summary>
        public string RommSubfolder { get; set; } = string.Empty;

        /// <summary>All system subfolders used by this emulator, primary first.</summary>
        public List<string> RommSubfolders { get; set; } = new List<string>();

        public bool ManagesConfiguration => BuildPlans != null;
    }
}
