using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EmulatorSetup.Core.Configurators;
using EmulatorSetup.Core.Detection;
using EmulatorSetup.Core.Engine;
using EmulatorSetup.Core.Reporting;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Rendering;
using EmulatorSetup.Core.Resolution;
using EmulatorSetup.Core.Storage;

namespace EmulatorSetup.UI
{
    /// <summary>
    /// Per-emulator detail window: overview (status, executable, registration),
    /// resolved ROM root, per-emulator override, dry-run preview, "apply this
    /// one", "restore template" and the log.
    /// </summary>
    public sealed class EmulatorDetailForm : Form
    {
        private readonly LaunchBoxPaths _paths;
        private readonly EmulatorDefinition _definition;
        private readonly SetupRunner _runner;

        private PluginSettings _settings;
        private EmulatorDetection _detection;
        private RommSettingsInfo _romm;
        private string _hint;
        private bool _loading;

        private Label _overviewLabel;
        private TextBox _romsPathBox;
        private ComboBox _inputCombo;
        private Label _resolvedLabel;
        private Label _feedbackLabel;
        private TextBox _previewBox;
        private Button _applyButton;
        private Button _restoreButton;

        public EmulatorDetailForm(LaunchBoxPaths paths, EmulatorDefinition definition)
        {
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
            _definition = definition ?? throw new ArgumentNullException(nameof(definition));
            _runner = new SetupRunner(_paths);

            BuildUi();
            LoadData();
            UiKit.ConfigureForm(this);
        }

        private string EmulatorName => EmulatorCatalog.GetDisplayName(_definition);

        private void BuildUi()
        {
            Text = LocaleManager.Get("form.detail.title", EmulatorName);
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1000, 800);
            MinimumSize = new Size(860, 660);
            ShowInTaskbar = false;
            MinimizeBox = false;
            Font = SystemFonts.MessageBoxFont ?? Control.DefaultFont;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(10)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // Overview.
            var overviewGroup = new GroupBox
            {
                Text = LocaleManager.Get("detail.group.overview"),
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8)
            };
            _overviewLabel = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                MaximumSize = new Size(930, 0)
            };
            overviewGroup.Controls.Add(_overviewLabel);
            root.Controls.Add(overviewGroup, 0, 0);

            // Override.
            var overrideGroup = new GroupBox
            {
                Text = LocaleManager.Get("detail.override.group"),
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 8, 0, 8)
            };
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 7
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (var i = 0; i < 7; i++)
            {
                grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }

            var row = 0;
            grid.Controls.Add(UiKit.Label(LocaleManager.Get("detail.override.roms_path")), 0, row);
            var romsPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0)
            };
            romsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            romsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _romsPathBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(3, 3, 6, 3)
            };
            _romsPathBox.TextChanged += (s, e) => OnOverrideEdited();
            var browseButton = UiKit.Button("...", OnBrowseOverride);
            browseButton.MinimumSize = new Size(36, 26);
            browseButton.Margin = new Padding(0, 1, 0, 1);
            romsPanel.Controls.Add(_romsPathBox, 0, 0);
            romsPanel.Controls.Add(browseButton, 1, 0);
            grid.Controls.Add(romsPanel, 1, row++);

            grid.Controls.Add(UiKit.Label(LocaleManager.Get("detail.override.input")), 0, row);
            _inputCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 260,
                Anchor = AnchorStyles.Left | AnchorStyles.Top
            };
            _inputCombo.SelectedIndexChanged += (s, e) => OnOverrideEdited();
            grid.Controls.Add(_inputCombo, 1, row++);

            var hintLabel = new Label
            {
                Text = LocaleManager.Get("detail.override.hint"),
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(3, 2, 3, 6)
            };
            grid.Controls.Add(hintLabel, 0, row);
            grid.SetColumnSpan(hintLabel, 2);
            row++;

            _resolvedLabel = new Label
            {
                AutoSize = true,
                Font = new Font(SystemFonts.MessageBoxFont ?? Control.DefaultFont, FontStyle.Bold),
                Margin = new Padding(3, 4, 3, 4)
            };
            grid.Controls.Add(_resolvedLabel, 0, row);
            grid.SetColumnSpan(_resolvedLabel, 2);
            row++;

            var overrideButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0, 4, 0, 0)
            };
            overrideButtons.Controls.Add(UiKit.Button(LocaleManager.Get("detail.save_override"), (s, e) => SaveOverride()));
            _feedbackLabel = new Label
            {
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(10, 9, 3, 3)
            };
            overrideButtons.Controls.Add(_feedbackLabel);
            grid.Controls.Add(overrideButtons, 0, row);
            grid.SetColumnSpan(overrideButtons, 2);

            overrideGroup.Controls.Add(grid);
            root.Controls.Add(overrideGroup, 0, 1);

            // Action buttons.
            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 8)
            };
            actions.Controls.Add(UiKit.Button(LocaleManager.Get("detail.preview"), (s, e) => Preview()));
            _applyButton = UiKit.Button(LocaleManager.Get("detail.apply"), OnApply);
            _restoreButton = UiKit.Button(LocaleManager.Get("detail.restore"), OnRestore);
            actions.Controls.Add(_applyButton);
            actions.Controls.Add(_restoreButton);
            actions.Controls.Add(UiKit.Button(LocaleManager.Get("detail.view_log"), OnViewLog));
            actions.Controls.Add(UiKit.Button(LocaleManager.Get("detail.close"), (s, e) => Close()));
            root.Controls.Add(actions, 0, 2);

            // Preview / result.
            var previewGroup = new GroupBox
            {
                Text = LocaleManager.Get("detail.preview.title"),
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };
            _previewBox = UiKit.MultiLineReadOnly();
            previewGroup.Controls.Add(_previewBox);
            root.Controls.Add(previewGroup, 0, 3);

            Controls.Add(root);
        }

        private void LoadData()
        {
            _loading = true;
            try
            {
                _settings = SettingsStore.Load(_paths);
                _romm = RommSettingsReader.Read(_paths);
                _hint = GamesXmlReader.FindRomRootHint(_paths);
                _detection = EmulatorDetector.Detect(_paths, _definition);

                var perEmulator = _settings.GetOverride(_definition.Key) ?? new EmulatorOverride();

                _inputCombo.Items.Clear();
                _inputCombo.Items.Add(LocaleManager.Get(
                    "detail.override.inherit",
                    RunReportFormatter.InputLabel(EmulatorInputTypes.Normalize(_settings.InputType))));
                _inputCombo.Items.Add(LocaleManager.Get("input.gamepad"));
                _inputCombo.Items.Add(LocaleManager.Get("input.arcade"));

                if (string.Equals(perEmulator.InputType, EmulatorInputTypes.Gamepad, StringComparison.OrdinalIgnoreCase))
                {
                    _inputCombo.SelectedIndex = 1;
                }
                else if (string.Equals(perEmulator.InputType, EmulatorInputTypes.Arcade, StringComparison.OrdinalIgnoreCase))
                {
                    _inputCombo.SelectedIndex = 2;
                }
                else
                {
                    _inputCombo.SelectedIndex = 0;
                }

                _romsPathBox.Text = perEmulator.RomsPath ?? string.Empty;
                _feedbackLabel.Text = string.Empty;
            }
            finally
            {
                _loading = false;
            }

            UpdateOverview();
            UpdateResolved();
            Preview();
        }

        private void OnOverrideEdited()
        {
            if (_loading)
            {
                return;
            }

            _feedbackLabel.Text = string.Empty;
            UpdateOverview();
            UpdateResolved();
        }

        private PluginSettings BuildSettingsFromControls()
        {
            var settings = _settings.Clone();
            var overridePath = (_romsPathBox.Text ?? string.Empty).Trim();
            var overrideInput = string.Empty;
            if (_inputCombo.SelectedIndex == 1)
            {
                overrideInput = EmulatorInputTypes.Gamepad;
            }
            else if (_inputCombo.SelectedIndex == 2)
            {
                overrideInput = EmulatorInputTypes.Arcade;
            }

            if (overridePath.Length == 0 && overrideInput.Length == 0)
            {
                settings.SetOverride(_definition.Key, null);
            }
            else
            {
                settings.SetOverride(_definition.Key, new EmulatorOverride
                {
                    RomsPath = overridePath,
                    InputType = overrideInput
                });
            }

            settings.Normalize();
            return settings;
        }

        private string EffectiveStatusText()
        {
            if (_detection != null && _detection.Status == EmulatorStatus.Active && !_definition.ManagesConfiguration)
            {
                return LocaleManager.Get("status.noManagedConfig");
            }

            return RunReportFormatter.StatusLabel(_detection?.Status ?? EmulatorStatus.NotInstalled);
        }

        private void UpdateOverview()
        {
            var settings = BuildSettingsFromControls();
            var lines = new List<string>
            {
                LocaleManager.Get("detail.status", EffectiveStatusText())
            };

            if (_detection != null && !string.IsNullOrWhiteSpace(_detection.MatchedExecutablePath))
            {
                lines.Add(LocaleManager.Get("detail.executable", _detection.MatchedExecutablePath));
            }
            else
            {
                lines.Add(LocaleManager.Get("detail.executable.none"));
            }

            if (_detection != null && _definition.RegistrationTitles != null && _detection.RegisteredTitles.Count > 0)
            {
                lines.Add(LocaleManager.Get("detail.registration", string.Join(", ", _detection.RegisteredTitles)));
            }
            else
            {
                lines.Add(LocaleManager.Get("detail.registration", LocaleManager.Get("detail.registration.none")));
            }

            lines.Add(LocaleManager.Get(
                "detail.input",
                RunReportFormatter.InputLabel(EmulatorSettingsResolver.ResolveInputType(settings, _definition.Key))));

            var screen = UiKit.PrimaryScreenSize();
            var width = settings.PinballWidth > 0 ? settings.PinballWidth : screen.Width;
            var height = settings.PinballHeight > 0 ? settings.PinballHeight : screen.Height;
            lines.Add(LocaleManager.Get(
                "detail.global",
                RunReportFormatter.InputLabel(settings.InputType),
                width,
                height));

            if (_definition.NoteKeys != null)
            {
                foreach (var noteKey in _definition.NoteKeys.Where(k => !string.IsNullOrWhiteSpace(k)))
                {
                    lines.Add(LocaleManager.Get("detail.notes") + ": " + LocaleManager.Get(noteKey));
                }
            }

            _overviewLabel.Text = string.Join(Environment.NewLine, lines);
        }

        private void UpdateResolved()
        {
            var settings = BuildSettingsFromControls();
            var resolution = RomRootResolver.Resolve(settings, _definition.Key, _romm, _paths, _hint);
            _resolvedLabel.Text = LocaleManager.Get(
                "detail.resolved",
                resolution.Path,
                RunReportFormatter.SourceLabel(resolution.SourceKey));
        }

        private RunOptions CreateRunOptions(bool dryRun, bool restoreTemplate = false)
        {
            var screen = UiKit.PrimaryScreenSize();
            return new RunOptions
            {
                DryRun = dryRun,
                RestoreTemplate = restoreTemplate,
                OnlyEmulators = new[] { _definition.Key },
                ScreenWidth = screen.Width,
                ScreenHeight = screen.Height
            };
        }

        private void Preview()
        {
            try
            {
                var settings = BuildSettingsFromControls();
                var result = _runner.Run(settings, CreateRunOptions(dryRun: true));
                var text = RunReportFormatter.FormatRun(result, includeSkipped: false);
                _previewBox.Text = string.IsNullOrWhiteSpace(text) ? LocaleManager.Get("detail.preview.empty") : text;
                _previewBox.SelectionStart = 0;
                _previewBox.SelectionLength = 0;

                _applyButton.Enabled = _definition.ManagesConfiguration;
                _restoreButton.Enabled = _definition.ManagesConfiguration;
            }
            catch (Exception ex)
            {
                UiKit.ShowError(this, ex, Text);
            }
        }

        private bool SaveOverride()
        {
            try
            {
                var updated = BuildSettingsFromControls();
                SettingsStore.Save(_paths, updated);
                _settings = updated;
                _feedbackLabel.Text = LocaleManager.Get("detail.saved");
                return true;
            }
            catch (Exception ex)
            {
                UiKit.ShowError(this, ex, Text);
                return false;
            }
        }

        private void OnApply(object sender, EventArgs e)
        {
            try
            {
                if (!UiKit.Confirm(this, LocaleManager.Get("detail.confirm_apply", EmulatorName), Text))
                {
                    return;
                }

                if (!SaveOverride())
                {
                    return;
                }

                UseWaitCursor = true;
                try
                {
                    var result = _runner.Run(_settings, CreateRunOptions(dryRun: false));
                    var report = RunReportFormatter.FormatRun(result, includeSkipped: false);
                    _previewBox.Text = LocaleManager.Get("detail.result.applied") + Environment.NewLine + Environment.NewLine + report;
                    _previewBox.SelectionStart = 0;
                    _previewBox.SelectionLength = 0;
                }
                finally
                {
                    UseWaitCursor = false;
                }
            }
            catch (Exception ex)
            {
                UiKit.ShowError(this, ex, Text);
            }
        }

        private void OnRestore(object sender, EventArgs e)
        {
            try
            {
                if (!UiKit.Confirm(this, LocaleManager.Get("detail.confirm_restore", EmulatorName), Text))
                {
                    return;
                }

                if (!SaveOverride())
                {
                    return;
                }

                UseWaitCursor = true;
                try
                {
                    var result = _runner.Run(_settings, CreateRunOptions(dryRun: false, restoreTemplate: true));
                    _previewBox.Text = RunReportFormatter.FormatRun(result, includeSkipped: false);
                    _previewBox.SelectionStart = 0;
                    _previewBox.SelectionLength = 0;
                }
                finally
                {
                    UseWaitCursor = false;
                }
            }
            catch (Exception ex)
            {
                UiKit.ShowError(this, ex, Text);
            }
        }

        private void OnBrowseOverride(object sender, EventArgs e)
        {
            var initial = _romsPathBox.Text;
            if (string.IsNullOrWhiteSpace(initial))
            {
                var settings = BuildSettingsFromControls();
                var resolution = RomRootResolver.Resolve(settings, _definition.Key, _romm, _paths, _hint);
                initial = resolution.Path;
            }

            var selected = UiKit.BrowseFolder(this, LocaleManager.Get("detail.override.roms_path"), initial);
            if (selected != null)
            {
                _romsPathBox.Text = selected;
            }
        }

        private void OnViewLog(object sender, EventArgs e)
        {
            using (var form = new LogViewerForm(_paths))
            {
                form.ShowDialog(this);
            }
        }
    }
}
