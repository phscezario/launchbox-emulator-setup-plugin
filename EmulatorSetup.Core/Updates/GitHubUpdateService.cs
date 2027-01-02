using System;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace EmulatorSetup.Core.Updates
{
    /// <summary>
    /// Checks GitHub releases for a newer plugin build and stages the download
    /// in the shared update folder consumed by the CLI updater.
    /// </summary>
    public static class GitHubUpdateService
    {
        private const int HttpBufferSize = 81920;

        private static readonly HttpClient Http = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(5)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(UpdateConstants.UserAgent);
            return client;
        }

        /// <summary>Version of the installed plugin (from the Core assembly).</summary>
        public static Version GetCurrentVersion()
        {
            return UpdateVersions.Normalize(Assembly.GetExecutingAssembly().GetName().Version);
        }

        public static bool HasPendingUpdate() => UpdateInstaller.HasPendingUpdate();

        public static string GetPendingVersion() => UpdateInstaller.GetPendingVersion();

        /// <summary>Checks the GitHub releases API for a newer version.</summary>
        public static async Task<UpdateCheckResult> CheckForUpdateAsync()
        {
            var currentVersion = GetCurrentVersion();
            var result = new UpdateCheckResult
            {
                CurrentVersion = currentVersion
            };

            try
            {
                using (var response = await Http.GetAsync(UpdateConstants.ReleasesApiUrl).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var release = JsonConvert.DeserializeObject<GitHubRelease>(json);

                    if (release == null || release.Draft)
                    {
                        return result;
                    }

                    var latestVersion = release.GetVersion();
                    if (latestVersion == null)
                    {
                        return result;
                    }

                    result.LatestVersion = latestVersion;
                    result.ReleaseNotes = release.Body;
                    result.ZipAsset = release.GetZipAsset();
                    result.UpdateAvailable = UpdateVersions.IsNewer(latestVersion, currentVersion);
                }

                return result;
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                return result;
            }
        }

        /// <summary>
        /// Downloads a release asset to the staging folder and marks it pending.
        /// The flag is written last so a crashed download never looks installable.
        /// </summary>
        public static async Task<bool> DownloadUpdateAsync(
            GitHubReleaseAsset asset,
            string version,
            Action<int> progressCallback = null)
        {
            if (asset == null || string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl))
            {
                return false;
            }

            var partPath = UpdateInstaller.PendingZipPath + ".part";
            try
            {
                Directory.CreateDirectory(UpdateInstaller.UpdateDirectory);

                // Invalidate any previous pending update before touching the archive.
                TryDelete(UpdateInstaller.PendingFlagPath);
                TryDelete(UpdateInstaller.PendingVersionPath);
                TryDelete(UpdateInstaller.PendingTemplatesPath);
                TryDelete(UpdateInstaller.FailedMarkerPath);
                TryDelete(partPath);

                progressCallback?.Invoke(0);

                using (var response = await Http.GetAsync(asset.BrowserDownloadUrl, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    var totalBytes = response.Content.Headers.ContentLength ?? 0;

                    using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var fileStream = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        var buffer = new byte[HttpBufferSize];
                        long bytesRead = 0;
                        int read;
                        while ((read = await stream.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                        {
                            await fileStream.WriteAsync(buffer, 0, read).ConfigureAwait(false);
                            bytesRead += read;

                            if (totalBytes > 0)
                            {
                                var progress = (int)((bytesRead * 100) / totalBytes);
                                progressCallback?.Invoke(Math.Max(0, Math.Min(100, progress)));
                            }
                        }
                    }
                }

                if (File.Exists(UpdateInstaller.PendingZipPath))
                {
                    File.Delete(UpdateInstaller.PendingZipPath);
                }

                File.Move(partPath, UpdateInstaller.PendingZipPath);
                File.WriteAllText(UpdateInstaller.PendingVersionPath, version ?? string.Empty);
                File.WriteAllText(UpdateInstaller.PendingFlagPath, "pending");
                progressCallback?.Invoke(100);
                return true;
            }
            catch
            {
                TryDelete(partPath);
                return false;
            }
        }

        public static bool ApplyPendingUpdate(bool updateTemplates) => UpdateInstaller.ApplyPendingUpdate(updateTemplates);

        public static void CleanupUpdateDir() => UpdateInstaller.CleanupUpdateDir();

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }
    }
}
