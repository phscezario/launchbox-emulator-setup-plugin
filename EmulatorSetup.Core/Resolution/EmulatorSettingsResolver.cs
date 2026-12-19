using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Rendering;

namespace EmulatorSetup.Core.Resolution
{
    public static class EmulatorSettingsResolver
    {
        /// <summary>
        /// Per-emulator input override when valid, otherwise the global input type.
        /// Always returns "gamepad" or "arcade".
        /// </summary>
        public static string ResolveInputType(PluginSettings settings, string emulatorKey)
        {
            var perEmulator = settings?.GetOverride(emulatorKey);
            if (perEmulator != null && EmulatorInputTypes.IsValid(perEmulator.InputType))
            {
                return EmulatorInputTypes.Normalize(perEmulator.InputType);
            }

            return EmulatorInputTypes.Normalize(settings?.InputType);
        }
    }
}
