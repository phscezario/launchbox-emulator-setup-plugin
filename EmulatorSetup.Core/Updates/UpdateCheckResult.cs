using System;

namespace EmulatorSetup.Core.Updates
{
    /// <summary>Result of checking GitHub for a newer plugin release.</summary>
    public sealed class UpdateCheckResult
    {
        public bool UpdateAvailable { get; set; }

        public Version CurrentVersion { get; set; }

        public Version LatestVersion { get; set; }

        public string ReleaseNotes { get; set; }

        public GitHubReleaseAsset ZipAsset { get; set; }

        /// <summary>Set when the release check itself failed (network, rate limit, bad JSON).</summary>
        public string Error { get; set; }
    }

    /// <summary>
    /// Version helpers shared by the updater. Assembly versions are four-part
    /// (x.y.z.0) while release tags are three-part (x.y.z); comparisons always
    /// normalize to three parts so equality works.
    /// </summary>
    public static class UpdateVersions
    {
        public static Version Normalize(Version version)
        {
            if (version == null)
            {
                return null;
            }

            return new Version(version.Major, version.Minor, Math.Max(version.Build, 0));
        }

        public static Version Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            Version parsed;
            if (!Version.TryParse(text.Trim().TrimStart('v', 'V'), out parsed))
            {
                return null;
            }

            return Normalize(parsed);
        }

        public static bool IsNewer(Version latest, Version current)
        {
            latest = Normalize(latest);
            current = Normalize(current);
            return latest != null && current != null && latest > current;
        }

        public static string ToDisplayString(Version version)
        {
            return version == null ? "?" : Normalize(version).ToString(3);
        }
    }
}
