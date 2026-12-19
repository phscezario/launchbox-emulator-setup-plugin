using System;
using System.Linq;

namespace EmulatorSetup.Core.Helpers
{
    /// <summary>
    /// Detects whether the current process is LaunchBox's recovery instance.
    /// LaunchBox relaunches itself with <c>-recovery</c> after an unclean
    /// shutdown; both instances load plugins and share the same files, so the
    /// automatic startup setup runs only in the primary instance.
    /// </summary>
    public static class LaunchBoxInstance
    {
        public const string RecoverySwitch = "-recovery";

        public static bool IsRecoveryInstance()
        {
            try
            {
                return IsRecoveryInstance(Environment.GetCommandLineArgs());
            }
            catch
            {
                return false;
            }
        }

        public static bool IsRecoveryInstance(string[] args)
        {
            if (args == null)
            {
                return false;
            }

            return args.Any(arg =>
            {
                if (arg == null)
                {
                    return false;
                }

                var value = arg.Trim().Trim('"');
                return string.Equals(value, RecoverySwitch, StringComparison.OrdinalIgnoreCase);
            });
        }
    }
}
