using System;
using System.IO;
using System.Text;

namespace EmulatorSetup.Core.IO
{
    /// <summary>
    /// Atomic file writes: the content is written to a temporary file in the same
    /// folder and then moved/replaced into place, so readers never see a
    /// half-written config file.
    /// </summary>
    public static class SafeFileWriter
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static void WriteAllText(string targetPath, string content)
            => WriteAllBytes(targetPath, Utf8NoBom.GetBytes(content ?? string.Empty));

        public static void WriteAllText(string targetPath, string content, EncodedText encoding)
        {
            if (encoding == null)
            {
                WriteAllText(targetPath, content);
                return;
            }

            var snapshot = encoding.WithText(content ?? string.Empty);
            WriteAllBytes(targetPath, snapshot.ToBytes());
        }

        public static void WriteAllBytes(string targetPath, byte[] bytes)
        {
            var fullPath = Path.GetFullPath(targetPath);
            var dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var tempPath = Path.Combine(
                string.IsNullOrEmpty(dir) ? "." : dir,
                $"{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

            try
            {
                File.WriteAllBytes(tempPath, bytes ?? Array.Empty<byte>());

                if (!File.Exists(fullPath))
                {
                    try
                    {
                        File.Move(tempPath, fullPath);
                        return;
                    }
                    catch (IOException)
                    {
                        // Another writer created the file in between: fall through and replace it.
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                }

                try
                {
                    File.Replace(tempPath, fullPath, null);
                    return;
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
                catch (PlatformNotSupportedException)
                {
                }

                File.Copy(tempPath, fullPath, overwrite: true);
            }
            finally
            {
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                }
            }
        }
    }
}
