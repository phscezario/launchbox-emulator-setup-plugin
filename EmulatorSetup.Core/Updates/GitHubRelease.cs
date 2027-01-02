using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace EmulatorSetup.Core.Updates
{
    /// <summary>
    /// Represents a GitHub release of the plugin. Only the fields needed by
    /// the updater are mapped.
    /// </summary>
    public sealed class GitHubRelease
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("tag_name")]
        public string TagName { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("body")]
        public string Body { get; set; }

        [JsonProperty("draft")]
        public bool Draft { get; set; }

        [JsonProperty("prerelease")]
        public bool Prerelease { get; set; }

        [JsonProperty("published_at")]
        public DateTime? PublishedAt { get; set; }

        [JsonProperty("assets")]
        public List<GitHubReleaseAsset> Assets { get; set; } = new List<GitHubReleaseAsset>();

        /// <summary>
        /// Parses the release tag ("v1.2.3") into a three-part version so it
        /// compares cleanly with the installed assembly version (x.y.z.0).
        /// </summary>
        public Version GetVersion()
        {
            return UpdateVersions.Parse(TagName);
        }

        /// <summary>
        /// Picks the plugin ZIP asset, ignoring symbols archives. Setup
        /// executables are already excluded by the .zip extension. Note that the
        /// repository name itself contains "setup", so that word cannot be used
        /// as an exclusion filter.
        /// </summary>
        public GitHubReleaseAsset GetZipAsset()
        {
            return Assets?.Find(a =>
                a != null &&
                !string.IsNullOrWhiteSpace(a.Name) &&
                a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
                a.Name.IndexOf("symbols", StringComparison.OrdinalIgnoreCase) < 0);
        }
    }

    /// <summary>A downloadable asset attached to a GitHub release.</summary>
    public sealed class GitHubReleaseAsset
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("label")]
        public string Label { get; set; }

        [JsonProperty("content_type")]
        public string ContentType { get; set; }

        [JsonProperty("size")]
        public long Size { get; set; }

        [JsonProperty("browser_download_url")]
        public string BrowserDownloadUrl { get; set; }
    }
}
