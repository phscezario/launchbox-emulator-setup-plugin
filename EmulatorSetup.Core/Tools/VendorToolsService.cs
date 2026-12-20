using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EmulatorSetup.Core.Paths;

namespace EmulatorSetup.Core.Tools
{
    /// <summary>
    /// Lists and runs the optional third-party installers stored in
    /// PluginFolder\Vendor\Dependencies and PluginFolder\Vendor\Portals.
    /// Missing files are reported, never downloaded.
    /// </summary>
    public sealed class VendorToolsService
    {
        private readonly LaunchBoxPaths _paths;
        private readonly IProcessRunner _runner;

        public VendorToolsService(LaunchBoxPaths paths, IProcessRunner runner = null)
        {
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
            _runner = runner ?? new ShellProcessRunner();
        }

        public IReadOnlyList<VendorItemStatus> ListDependencies()
            => ListStatus(VendorCatalog.Dependencies, _paths.DependenciesDir);

        public IReadOnlyList<VendorItemStatus> ListPortals()
            => ListStatus(VendorCatalog.Portals, _paths.PortalsDir);

        public ToolSummary InstallDependencies(IEnumerable<string> selectedIds = null, bool dryRun = false)
        {
            var items = SelectItems(VendorCatalog.Dependencies, selectedIds);
            return items.Select(item => InstallItem(item, _paths.DependenciesDir, dryRun)).AsSummary();
        }

        public ToolSummary InstallPortals(IEnumerable<string> selectedIds = null, bool dryRun = false)
        {
            var items = SelectItems(VendorCatalog.Portals, selectedIds);
            return items.Select(item => InstallItem(item, _paths.PortalsDir, dryRun)).AsSummary();
        }

        public ToolSummary InstallPortal(string id, bool dryRun = false)
        {
            return InstallPortals(new[] { id }, dryRun);
        }

        public async System.Threading.Tasks.Task<ToolSummary> InstallDependenciesAsync(
            IEnumerable<string> selectedIds = null,
            bool dryRun = false)
        {
            await System.Threading.Tasks.Task.Yield();
            return InstallDependencies(selectedIds, dryRun);
        }

        public async System.Threading.Tasks.Task<ToolSummary> InstallPortalsAsync(
            IEnumerable<string> selectedIds = null,
            bool dryRun = false)
        {
            await System.Threading.Tasks.Task.Yield();
            return InstallPortals(selectedIds, dryRun);
        }

        public static ProcessRequest BuildRequest(VendorItem item, string installerDirectory)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            var path = Path.Combine(installerDirectory ?? string.Empty, item.FileName ?? string.Empty);
            if (item.Kind == VendorInstallerKind.Msi)
            {
                return new ProcessRequest
                {
                    FileName = "msiexec.exe",
                    Arguments = "/i \"" + path + "\"",
                    WorkingDirectory = installerDirectory ?? string.Empty,
                    UseShellExecute = true,
                    WaitForExit = true
                };
            }

            return new ProcessRequest
            {
                FileName = path,
                Arguments = string.Empty,
                WorkingDirectory = installerDirectory ?? string.Empty,
                UseShellExecute = true,
                WaitForExit = true
            };
        }

        public static ToolOutcome InstallItemWithRunner(
            VendorItem item,
            string installerDirectory,
            IProcessRunner runner,
            bool dryRun)
        {
            var path = Path.Combine(installerDirectory ?? string.Empty, item.FileName ?? string.Empty);
            if (!File.Exists(path))
            {
                return new ToolOutcome
                {
                    Item = item.Name,
                    Status = ToolActionStatus.Missing,
                    TargetPath = path,
                    Message = "tools.message.installerMissing"
                };
            }

            var request = BuildRequest(item, installerDirectory);
            if (dryRun)
            {
                return new ToolOutcome
                {
                    Item = item.Name,
                    Status = ToolActionStatus.Planned,
                    TargetPath = path,
                    Message = "tools.message.wouldRun"
                };
            }

            var result = (runner ?? new ShellProcessRunner()).Run(request);
            if (!result.Succeeded)
            {
                return new ToolOutcome
                {
                    Item = item.Name,
                    Status = ToolActionStatus.Failed,
                    TargetPath = path,
                    ExitCode = result.ExitCode,
                    Message = string.IsNullOrWhiteSpace(result.ErrorMessage)
                        ? "tools.message.processFailed"
                        : result.ErrorMessage
                };
            }

            return new ToolOutcome
            {
                Item = item.Name,
                Status = ToolActionStatus.Done,
                TargetPath = path,
                ExitCode = result.ExitCode,
                Message = "tools.message.installerFinished"
            };
        }

        private ToolOutcome InstallItem(VendorItem item, string directory, bool dryRun)
            => InstallItemWithRunner(item, directory, _runner, dryRun);

        private static IReadOnlyList<VendorItemStatus> ListStatus(IEnumerable<VendorItem> items, string directory)
        {
            var result = new List<VendorItemStatus>();
            foreach (var item in items)
            {
                var path = Path.Combine(directory ?? string.Empty, item.FileName ?? string.Empty);
                result.Add(new VendorItemStatus
                {
                    Item = item,
                    FilePath = path,
                    Exists = File.Exists(path)
                });
            }

            return result;
        }

        private static IReadOnlyList<VendorItem> SelectItems(IEnumerable<VendorItem> catalog, IEnumerable<string> selectedIds)
        {
            if (selectedIds == null)
            {
                return catalog.ToList();
            }

            var set = new HashSet<string>(
                selectedIds.Where(id => !string.IsNullOrWhiteSpace(id)),
                StringComparer.OrdinalIgnoreCase);

            return catalog.Where(item => set.Contains(item.Id)).ToList();
        }
    }
}
