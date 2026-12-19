using System;
using System.IO;
using System.Text;

namespace EmulatorSetup.Core.Logging
{
    /// <summary>
    /// Daily file log written below the plugin's Logs folder. Every setup run is
    /// recorded so the "View log" actions can show what was changed.
    /// </summary>
    public sealed class SetupLog
    {
        private readonly string _directory;
        private readonly bool _readOnly;
        private readonly object _lock = new object();

        public SetupLog(string logsDirectory, bool readOnly = false)
        {
            _directory = logsDirectory ?? throw new ArgumentNullException(nameof(logsDirectory));
            _readOnly = readOnly;
        }

        public bool IsReadOnly => _readOnly;

        public string DirectoryPath => _directory;

        public string CurrentLogFile => Path.Combine(_directory, $"emulator-setup-{DateTime.Now:yyyy-MM-dd}.log");

        public void Info(string message) => Write("INFO", message);

        public void Warn(string message) => Write("WARN", message);

        public void Error(string message) => Write("ERROR", message);

        public void Error(string message, Exception exception) => Write("ERROR", message + ": " + exception);

        public void Write(string level, string message)
        {
            if (_readOnly)
            {
                return;
            }

            try
            {
                lock (_lock)
                {
                    System.IO.Directory.CreateDirectory(_directory);
                    var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{level}] {message}{Environment.NewLine}";
                    File.AppendAllText(CurrentLogFile, line, new UTF8Encoding(false));
                }
            }
            catch
            {
            }
        }

        /// <summary>Returns the tail of today's log file (or an earlier one if today's is empty).</summary>
        public string ReadRecent(int maxChars = 200000)
        {
            try
            {
                if (!System.IO.Directory.Exists(_directory))
                {
                    return string.Empty;
                }

                var files = new DirectoryInfo(_directory).GetFiles("emulator-setup-*.log");
                if (files.Length == 0)
                {
                    return string.Empty;
                }

                Array.Sort(files, (a, b) => string.CompareOrdinal(a.Name, b.Name));
                var file = files[files.Length - 1];
                using (var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    var text = reader.ReadToEnd();
                    return text.Length <= maxChars ? text : text.Substring(text.Length - maxChars);
                }
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
