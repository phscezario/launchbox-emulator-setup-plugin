using System;
using System.Collections.Generic;
using System.IO;
using EmulatorSetup.Core.Paths;
using Microsoft.Win32;

namespace EmulatorSetup.Core.Tools
{
    public enum PinballRegistrationState
    {
        Missing,
        Stale,
        Registered
    }

    /// <summary>Snapshot of the live Visual Pinball / VPinMAME installation.</summary>
    public sealed class PinballStatus
    {
        public string VisualPinballDir { get; set; } = string.Empty;
        public string VPinMameDir { get; set; } = string.Empty;
        public string VPinMame64Dll { get; set; } = string.Empty;
        public string VPinMame32Dll { get; set; } = string.Empty;
        public bool VPinMame64Present { get; set; }
        public bool VPinMame32Present { get; set; }
        public string Bass64Dll { get; set; } = string.Empty;
        public string Bass32Dll { get; set; } = string.Empty;
        public bool Bass64Present { get; set; }
        public bool Bass32Present { get; set; }

        public string Com64Path { get; set; } = string.Empty;
        public PinballRegistrationState Com64 { get; set; }
        public string Com32Path { get; set; } = string.Empty;
        public PinballRegistrationState Com32 { get; set; }

        public string PluginsFolder { get; set; } = string.Empty;
        public bool PluginsFolderPresent { get; set; }
        public string IniPath { get; set; } = string.Empty;
        public string PinMamePathIni { get; set; } = string.Empty;
        public bool PinMamePathConfigured => !string.IsNullOrWhiteSpace(PinMamePathIni);
    }

    /// <summary>
    /// Read-only lookup of the COM InprocServer32 path registered for a ProgID
    /// in the 64-bit or 32-bit registry view. Injectable so tests never read
    /// the real machine registry.
    /// </summary>
    public interface IVPinMameComRegistry
    {
        string GetInprocServerPath(string progId, bool is32Bit);
    }

    /// <summary>Default implementation backed by HKCR\\CLSID and its registry views.</summary>
    public sealed class WindowsVPinMameComRegistry : IVPinMameComRegistry
    {
        public string GetInprocServerPath(string progId, bool is32Bit)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(progId))
                {
                    return string.Empty;
                }

                var view = is32Bit ? RegistryView.Registry32 : RegistryView.Registry64;
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, view))
                {
                    using (var progIdKey = baseKey.OpenSubKey(progId.Trim() + @"\CLSID"))
                    {
                        var clsid = Convert.ToString(progIdKey?.GetValue(string.Empty))?.Trim();
                        if (string.IsNullOrEmpty(clsid))
                        {
                            return string.Empty;
                        }

                        using (var inprocKey = baseKey.OpenSubKey(@"CLSID\" + clsid + @"\InprocServer32"))
                        {
                            return Convert.ToString(inprocKey?.GetValue(string.Empty))?.Trim() ?? string.Empty;
                        }
                    }
                }
            }
            catch
            {
                return string.Empty;
            }
        }
    }

    /// <summary>
    /// Visual Pinball / VPinMAME support tool: inspects the existing VPinMAME
    /// DLLs, COM registration and VPinballX.ini, and repairs COM registration
    /// with an elevated regsvr32 call. Never copies, downloads or deletes files.
    /// </summary>
    public sealed class PinballToolsService
    {
        public const string ControllerProgId = "VPinMAME.Controller";

        private readonly LaunchBoxPaths _paths;
        private readonly IProcessRunner _runner;
        private readonly IVPinMameComRegistry _com;

        public PinballToolsService(
            LaunchBoxPaths paths,
            IProcessRunner runner = null,
            IVPinMameComRegistry comRegistry = null)
        {
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
            _runner = runner ?? new ShellProcessRunner();
            _com = comRegistry ?? new WindowsVPinMameComRegistry();
        }

        public string VisualPinballDir => Path.Combine(_paths.EmulatorsDir, "Pinball");
        public string VPinMameDir => Path.Combine(VisualPinballDir, "VPinMAME");
        public string VPinMame64Dll => Path.Combine(VPinMameDir, "VPinMAME64.dll");
        public string VPinMame32Dll => Path.Combine(VPinMameDir, "VPinMAME.dll");
        public string Bass64Dll => Path.Combine(VPinMameDir, "Bass64.dll");
        public string Bass32Dll => Path.Combine(VPinMameDir, "Bass.dll");
        public string PluginsDir => Path.Combine(VisualPinballDir, "plugins");
        public string PortableIni => Path.Combine(VisualPinballDir, "VPinballX.ini");
        public string IniPath => File.Exists(PortableIni)
            ? PortableIni
            : Path.Combine(_paths.AppDataDir, "VPinballX", "VPinballX.ini");

        public PinballStatus GetStatus()
        {
            var status = new PinballStatus
            {
                VisualPinballDir = VisualPinballDir,
                VPinMameDir = VPinMameDir,
                VPinMame64Dll = VPinMame64Dll,
                VPinMame32Dll = VPinMame32Dll,
                VPinMame64Present = File.Exists(VPinMame64Dll),
                VPinMame32Present = File.Exists(VPinMame32Dll),
                Bass64Dll = Bass64Dll,
                Bass32Dll = Bass32Dll,
                Bass64Present = File.Exists(Bass64Dll),
                Bass32Present = File.Exists(Bass32Dll),
                PluginsFolder = PluginsDir,
                PluginsFolderPresent = Directory.Exists(PluginsDir),
                IniPath = IniPath
            };

            status.Com64Path = _com.GetInprocServerPath(ControllerProgId, is32Bit: false) ?? string.Empty;
            status.Com64 = EvaluateRegistration(status.Com64Path, status.VPinMame64Dll);
            status.Com32Path = _com.GetInprocServerPath(ControllerProgId, is32Bit: true) ?? string.Empty;
            status.Com32 = EvaluateRegistration(status.Com32Path, status.VPinMame32Dll);
            status.PinMamePathIni = ReadIniValue(status.IniPath, "Plugin.PinMAME", "PinMAMEPath");
            return status;
        }

        /// <summary>
        /// Registers the existing VPinMAME 64-bit and 32-bit DLLs with
        /// regsvr32 (UAC elevation through ShellExecute "runas"). Missing
        /// DLLs are reported, never copied or downloaded; dry run never starts
        /// a process.
        /// </summary>
        public ToolSummary RegisterCom(bool dryRun = false)
        {
            var status = GetStatus();
            var outcomes = new List<ToolOutcome>
            {
                RegisterOne("VPinMAME COM (64-bit)", status, is32Bit: false, dryRun: dryRun),
                RegisterOne("VPinMAME COM (32-bit)", status, is32Bit: true, dryRun: dryRun)
            };
            return outcomes.AsSummary();
        }

        private ToolOutcome RegisterOne(string item, PinballStatus status, bool is32Bit, bool dryRun)
        {
            var dllPath = is32Bit ? status.VPinMame32Dll : status.VPinMame64Dll;
            var state = is32Bit ? status.Com32 : status.Com64;
            var registeredPath = is32Bit ? status.Com32Path : status.Com64Path;

            if (!File.Exists(dllPath))
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Missing,
                    TargetPath = dllPath,
                    Message = "tools.message.vpinmameDllMissing"
                };
            }

            var dependencyPath = is32Bit ? status.Bass32Dll : status.Bass64Dll;
            if (!File.Exists(dependencyPath))
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Missing,
                    TargetPath = dependencyPath,
                    Message = "tools.message.vpinmameDependencyMissing"
                };
            }

            if (state == PinballRegistrationState.Registered)
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Unchanged,
                    TargetPath = string.IsNullOrWhiteSpace(registeredPath) ? dllPath : registeredPath,
                    Message = "tools.message.comAlreadyRegistered"
                };
            }

            if (dryRun)
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Planned,
                    TargetPath = dllPath,
                    Message = "tools.message.wouldRegisterCom"
                };
            }

            // VPinMAME depends on Bass64.dll / Bass.dll in its own folder. An
            // elevated ShellExecute process may reset the working directory, so
            // run regsvr32 through cmd /c "cd /d ..." to guarantee the folder is
            // the current directory when the loader resolves Bass.
            var result = _runner.Run(new ProcessRequest
            {
                FileName = CmdPath(),
                Arguments = BuildRegisterArguments(dllPath, status.VPinMameDir, is32Bit),
                WorkingDirectory = status.VPinMameDir,
                UseShellExecute = true,
                Verb = "runas",
                WaitForExit = true
            });

            if (!result.Succeeded)
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Failed,
                    TargetPath = dllPath,
                    ExitCode = result.ExitCode,
                    Message = string.IsNullOrWhiteSpace(result.ErrorMessage)
                        ? "tools.message.comRegisterFailed"
                        : result.ErrorMessage
                };
            }

            var verifiedPath = _com.GetInprocServerPath(ControllerProgId, is32Bit) ?? string.Empty;
            if (EvaluateRegistration(verifiedPath, dllPath) != PinballRegistrationState.Registered)
            {
                return new ToolOutcome
                {
                    Item = item,
                    Status = ToolActionStatus.Failed,
                    TargetPath = dllPath,
                    ExitCode = result.ExitCode,
                    Message = "tools.message.comRegisterNotApplied"
                };
            }

            return new ToolOutcome
            {
                Item = item,
                Status = ToolActionStatus.Done,
                TargetPath = dllPath,
                Message = "tools.message.comRegistered"
            };
        }

        private static PinballRegistrationState EvaluateRegistration(string registeredPath, string expectedPath)
        {
            if (string.IsNullOrWhiteSpace(registeredPath))
            {
                return PinballRegistrationState.Missing;
            }

            if (!File.Exists(registeredPath))
            {
                return PinballRegistrationState.Stale;
            }

            return PathsEqual(registeredPath, expectedPath)
                ? PinballRegistrationState.Registered
                : PinballRegistrationState.Stale;
        }

        private static bool PathsEqual(string left, string right)
        {
            var a = NormalizePath(left);
            var b = NormalizePath(right);
            return a.Length > 0 && b.Length > 0 && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizePath(string path)
        {
            var value = (path ?? string.Empty).Trim().Trim('"');
            if (value.Length == 0)
            {
                return string.Empty;
            }

            try
            {
                value = Environment.ExpandEnvironmentVariables(value);
                return Path.GetFullPath(value).TrimEnd('\\', '/');
            }
            catch
            {
                return value.Replace('/', '\\').TrimEnd('\\');
            }
        }

        private static string WindowsRoot()
        {
            var root = Environment.GetEnvironmentVariable("SystemRoot");
            if (string.IsNullOrWhiteSpace(root))
            {
                root = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            }

            return root;
        }

        private static string CmdPath()
            => Path.Combine(WindowsRoot(), "System32", "cmd.exe");

        private static string Regsvr32Path(bool is32Bit)
            => Path.Combine(WindowsRoot(), is32Bit ? "SysWOW64" : "System32", "regsvr32.exe");

        private static string BuildRegisterArguments(string dllPath, string vpinMameDir, bool is32Bit)
        {
            return "/d /s /c \"cd /d \"" + vpinMameDir + "\" && \"" +
                   Regsvr32Path(is32Bit) + "\" /s \"" + dllPath + "\"\"";
        }

        internal static string ReadIniValue(string path, string sectionName, string keyName)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return string.Empty;
            }

            try
            {
                var inSection = false;
                foreach (var raw in File.ReadLines(path))
                {
                    var line = raw.Trim().TrimStart('\uFEFF');
                    if (line.Length == 0 || line.StartsWith(";", StringComparison.Ordinal) ||
                        line.StartsWith("#", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
                    {
                        var section = line.Substring(1, line.Length - 2).Trim();
                        inSection = string.Equals(section, sectionName, StringComparison.OrdinalIgnoreCase);
                        continue;
                    }

                    if (!inSection)
                    {
                        continue;
                    }

                    var eq = line.IndexOf('=');
                    if (eq < 0)
                    {
                        continue;
                    }

                    if (!string.Equals(line.Substring(0, eq).Trim(), keyName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var value = line.Substring(eq + 1).Trim();
                    if (value.Length >= 2 &&
                        ((value[0] == '"' && value[value.Length - 1] == '"') ||
                         (value[0] == '\'' && value[value.Length - 1] == '\'')))
                    {
                        value = value.Substring(1, value.Length - 2);
                    }

                    return value;
                }
            }
            catch
            {
            }

            return string.Empty;
        }
    }
}
