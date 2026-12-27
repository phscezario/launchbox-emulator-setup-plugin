using System;
using System.Diagnostics;

namespace EmulatorSetup.Core.Tools
{
    /// <summary>Describes a process launch requested by a support tool.</summary>
    public sealed class ProcessRequest
    {
        public string FileName { get; set; } = string.Empty;
        public string Arguments { get; set; } = string.Empty;
        public string WorkingDirectory { get; set; } = string.Empty;
        public bool UseShellExecute { get; set; } = true;
        public bool WaitForExit { get; set; } = true;

        /// <summary>Optional ShellExecute verb (e.g. "runas" for UAC elevation).</summary>
        public string Verb { get; set; } = string.Empty;
    }

    public sealed class ProcessResult
    {
        public bool Started { get; set; }
        public int? ExitCode { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;

        public bool Succeeded => Started && (!ExitCode.HasValue || ExitCode.Value == 0);
    }

    /// <summary>Abstraction over Process.Start so support actions are testable.</summary>
    public interface IProcessRunner
    {
        ProcessResult Run(ProcessRequest request);
    }

    /// <summary>
    /// Default runner. Installers are launched through ShellExecute so Windows
    /// can request elevation, and the tool waits for them to finish.
    /// </summary>
    public sealed class ShellProcessRunner : IProcessRunner
    {
        public ProcessResult Run(ProcessRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = request.FileName ?? string.Empty,
                    Arguments = request.Arguments ?? string.Empty,
                    UseShellExecute = request.UseShellExecute
                };

                if (!string.IsNullOrWhiteSpace(request.WorkingDirectory))
                {
                    startInfo.WorkingDirectory = request.WorkingDirectory;
                }

                if (!string.IsNullOrWhiteSpace(request.Verb))
                {
                    startInfo.Verb = request.Verb;
                }

                if (!startInfo.UseShellExecute)
                {
                    startInfo.CreateNoWindow = true;
                    startInfo.RedirectStandardOutput = true;
                    startInfo.RedirectStandardError = true;
                }

                using (var process = Process.Start(startInfo))
                {
                    if (process == null)
                    {
                        return new ProcessResult
                        {
                            Started = false,
                            ErrorMessage = "The process did not start."
                        };
                    }

                    if (!request.WaitForExit)
                    {
                        return new ProcessResult { Started = true };
                    }

                    process.WaitForExit();
                    return new ProcessResult
                    {
                        Started = true,
                        ExitCode = process.ExitCode
                    };
                }
            }
            catch (Exception ex)
            {
                return new ProcessResult
                {
                    Started = false,
                    ErrorMessage = ex.Message
                };
            }
        }
    }
}
