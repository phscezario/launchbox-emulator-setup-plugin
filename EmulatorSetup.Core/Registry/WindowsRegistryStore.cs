using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using EmulatorSetup.Core.Models;
using Microsoft.Win32;

namespace EmulatorSetup.Core.Registry
{
    /// <summary>
    /// Real HKCU registry access. Every subkey is relative to HKEY_CURRENT_USER.
    /// </summary>
    public sealed class WindowsRegistryStore : IRegistryStore
    {
        public bool KeyExists(string subKey)
        {
            if (string.IsNullOrWhiteSpace(subKey))
            {
                return false;
            }

            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(subKey, writable: false))
            {
                return key != null;
            }
        }

        public RegistryValueData GetValue(string subKey, string name)
        {
            var result = new RegistryValueData { Kind = RegValueKind.Other };
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(subKey, writable: false))
                {
                    if (key == null)
                    {
                        return result;
                    }

                    var names = key.GetValueNames();
                    var exists = false;
                    foreach (var existingName in names)
                    {
                        if (string.Equals(existingName, name ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                        {
                            exists = true;
                            break;
                        }
                    }

                    if (!exists)
                    {
                        return result;
                    }

                    var raw = key.GetValue(name ?? string.Empty, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (raw == null)
                    {
                        return result;
                    }

                    var kind = key.GetValueKind(name ?? string.Empty);
                    result.Exists = true;
                    switch (kind)
                    {
                        case RegistryValueKind.DWord:
                            result.Kind = RegValueKind.Dword;
                            result.DwordValue = unchecked((int)Convert.ToUInt32(raw));
                            break;
                        case RegistryValueKind.Binary:
                            result.Kind = RegValueKind.Binary;
                            result.BinaryValue = raw as byte[] ?? Array.Empty<byte>();
                            break;
                        case RegistryValueKind.String:
                        case RegistryValueKind.ExpandString:
                            result.Kind = RegValueKind.String;
                            result.StringValue = raw.ToString();
                            break;
                        default:
                            result.Kind = RegValueKind.Other;
                            result.StringValue = raw.ToString();
                            break;
                    }
                }
            }
            catch
            {
                result.Exists = false;
            }

            return result;
        }

        public void SetValue(RegistryValuePlan value)
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(value.SubKey))
            {
                if (key == null)
                {
                    throw new InvalidOperationException("Could not open registry key HKCU\\" + value.SubKey);
                }

                var name = value.Name ?? string.Empty;
                switch (value.Kind)
                {
                    case RegValueKind.Dword:
                        key.SetValue(name, value.DwordData, RegistryValueKind.DWord);
                        break;
                    case RegValueKind.Binary:
                        key.SetValue(name, value.BinaryData ?? Array.Empty<byte>(), RegistryValueKind.Binary);
                        break;
                    default:
                        key.SetValue(name, value.StringData ?? string.Empty, RegistryValueKind.String);
                        break;
                }
            }
        }

        public bool BackupKey(string subKey, string filePath)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    return true;
                }

                var dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var args = $"export \"HKEY_CURRENT_USER\\{subKey}\" \"{filePath}\" /y";
                var info = new ProcessStartInfo("reg.exe", args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using (var process = Process.Start(info))
                {
                    if (process == null)
                    {
                        return false;
                    }

                    process.WaitForExit(15000);
                    return process.ExitCode == 0 && File.Exists(filePath);
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
