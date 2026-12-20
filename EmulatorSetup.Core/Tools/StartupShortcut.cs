using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace EmulatorSetup.Core.Tools
{
    public sealed class StartupShortcutRequest
    {
        /// <summary>Shortcut file name without the .lnk extension (e.g. "BIGBOX").</summary>
        public string Name { get; set; } = string.Empty;
        public string TargetPath { get; set; } = string.Empty;
        public string Arguments { get; set; } = string.Empty;
        public string WorkingDirectory { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    public interface IStartupShortcutWriter
    {
        void Create(string linkPath, StartupShortcutRequest shortcut);
    }

    /// <summary>Creates standard Windows .lnk files through WScript.Shell.</summary>
    public sealed class WScriptShellShortcutWriter : IStartupShortcutWriter
    {
        public void Create(string linkPath, StartupShortcutRequest shortcut)
        {
            var dir = Path.GetDirectoryName(linkPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null)
            {
                throw new InvalidOperationException("WScript.Shell is not available.");
            }

            object shell = null;
            object link = null;
            try
            {
                shell = Activator.CreateInstance(shellType);
                link = shellType.InvokeMember(
                    "CreateShortcut",
                    BindingFlags.InvokeMethod,
                    null,
                    shell,
                    new object[] { linkPath });

                var linkType = link.GetType();
                linkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { shortcut.TargetPath ?? string.Empty });
                linkType.InvokeMember("Arguments", BindingFlags.SetProperty, null, link, new object[] { shortcut.Arguments ?? string.Empty });
                linkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { shortcut.WorkingDirectory ?? string.Empty });
                linkType.InvokeMember("Description", BindingFlags.SetProperty, null, link, new object[] { shortcut.Description ?? string.Empty });
                linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
            }
            finally
            {
                if (link != null && Marshal.IsComObject(link))
                {
                    Marshal.FinalReleaseComObject(link);
                }

                if (shell != null && Marshal.IsComObject(shell))
                {
                    Marshal.FinalReleaseComObject(shell);
                }
            }
        }
    }
}
