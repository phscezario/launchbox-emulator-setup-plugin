using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using EmulatorSetup.Core.Paths;

namespace EmulatorSetup.Core.Rendering
{
    /// <summary>
    /// Reads editable template files shipped under the plugin's Templates folder
    /// (or the build output's Templates folder when running the CLI/tests from
    /// the build directory).
    /// </summary>
    public sealed class TemplateStore
    {
        public string Root { get; }

        public TemplateStore(LaunchBoxPaths paths)
            : this(ResolveRoot(paths))
        {
        }

        public TemplateStore(string root)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
        }

        public static string ResolveRoot(LaunchBoxPaths paths)
        {
            if (paths == null)
            {
                throw new ArgumentNullException(nameof(paths));
            }

            var candidates = new List<string>
            {
                paths.TemplatesDir,
                Path.Combine(paths.AppBaseDir ?? string.Empty, "Templates"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates")
            };

            foreach (var candidate in candidates)
            {
                if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
            }

            return paths.TemplatesDir;
        }

        public string GetFullPath(string relativePath)
        {
            var normalized = (relativePath ?? string.Empty).Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
            return Path.Combine(Root, normalized);
        }

        public bool FileExists(string relativePath) => File.Exists(GetFullPath(relativePath));

        public bool FolderExists(string relativeFolder) => Directory.Exists(GetFullPath(relativeFolder));

        public string ReadText(string relativePath)
        {
            var full = GetFullPath(relativePath);
            if (!File.Exists(full))
            {
                throw new FileNotFoundException("Template not found: " + relativePath, full);
            }

            return File.ReadAllText(full, Encoding.UTF8);
        }

        /// <summary>
        /// Lists files below a template folder returning paths relative to the
        /// Templates root, using '/' separators, sorted case-insensitively.
        /// </summary>
        public IReadOnlyList<string> ListFiles(string relativeFolder)
        {
            var result = new List<string>();
            var full = GetFullPath(relativeFolder);
            if (!Directory.Exists(full))
            {
                return result;
            }

            var prefix = (relativeFolder ?? string.Empty).Replace('\\', '/').Trim('/');
            foreach (var file in Directory.GetFiles(full, "*", SearchOption.AllDirectories))
            {
                var rel = file.Substring(full.Length).TrimStart('\\', '/').Replace('\\', '/');
                result.Add(string.IsNullOrEmpty(prefix) ? rel : prefix + "/" + rel);
            }

            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }
    }
}
