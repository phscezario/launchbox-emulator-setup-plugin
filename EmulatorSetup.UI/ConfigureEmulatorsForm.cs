using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using EmulatorSetup.Core.Engine;
using EmulatorSetup.Core.Logging;
using EmulatorSetup.Core.Reporting;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Rendering;
using EmulatorSetup.Core.Resolution;
using EmulatorSetup.Core.Storage;
using EmulatorSetup.Core.Updates;
using EmulatorSetup.UI.Updates;

namespace EmulatorSetup.UI
{
    /// <summary>
    /// "Gamebox: Configure Emulators" — general settings, environment summary,
    /// dry-run preview, full run of all active emulators and access to the log.
    /// </summary>
    public sealed class ConfigureEmulatorsForm : Form
    {
        private readonly LaunchBoxPaths _paths;
        private readonly SetupRunner _runner;

        private Label _environmentLabel;
        private ComboBox _inputCombo;
        private NumericUpDown _pinballWidth;
        private NumericUpDown _pinballHeight;
        private Label _pinballHint;
        private CheckBox _runOnStartup;
        private CheckBox _autoUpdate;
        private CheckBox _updateTemplates;
        private CheckBox _adoptRomm;
        private TextBox _romsPath;
        private ComboBox _languageCombo;
        private Button _checkUpdatesButton;
        private Label _statusLabel;
        private TextBox _reportBox;

        private PluginSettings _settings;

        public ConfigureEmulatorsForm(LaunchBoxPaths paths)
        {
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
            _runner = new SetupRunner(_paths);
            _settings = SettingsStore.Load(_paths);

            BuildUi();
            LoadSettingsIntoControls();
            RefreshEnvironment();
            UiKit.ConfigureForm(this);
        }

        private void BuildUi()
        {
            Text = LocaleManager.Get("form.configure.title");
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1000, 760);
            MinimumSize = new Size(860, 640);
            ShowInTaskbar = true;
            MaximizeBox = true;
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

            // Environment summary.
            var environmentGroup = new GroupBox
            {
                Text = LocaleManager.Get("configure.info.group"),
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8)
            };
            _environmentLabel = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                MaximumSize = new Size(940, 0)
            };
            environmentGroup.Controls.Add(_environmentLabel);
            root.Controls.Add(environmentGroup, 0, 0);

            // General settings.
            var settingsGroup = new GroupBox
            {
                Text = LocaleManager.Get("settings.group"),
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
                RowCount = 12
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (var i = 0; i < 12; i++)
            {
                grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }

            var row = 0;

            grid.Controls.Add(UiKit.Label(LocaleManager.Get("settings.input_type")), 0, row);
            _inputCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 220,
                Anchor = AnchorStyles.Left | AnchorStyles.Top
            };
            _inputCombo.Items.Add(LocaleManager.Get("input.gamepad"));
            _inputCombo.Items.Add(LocaleManager.Get("input.arcade"));
            grid.Controls.Add(_inputCombo, 1, row++);

            grid.Controls.Add(UiKit.Label(LocaleManager.Get("settings.pinball_width")), 0, row);
            _pinballWidth = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 10000,
                Width = 120,
                Anchor = AnchorStyles.Left | AnchorStyles.Top
            };
            grid.Controls.Add(_pinballWidth, 1, row++);

            grid.Controls.Add(UiKit.Label(LocaleManager.Get("settings.pinball_height")), 0, row);
            _pinballHeight = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 10000,
                Width = 120,
                Anchor = AnchorStyles.Left | AnchorStyles.Top
            };
            grid.Controls.Add(_pinballHeight, 1, row++);

            _pinballHint = new Label
            {
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(3, 0, 3, 8)
            };
            grid.Controls.Add(_pinballHint, 0, row);
            grid.SetColumnSpan(_pinballHint, 2);
            row++;

            _runOnStartup = new CheckBox
            {
                Text = LocaleManager.Get("settings.run_on_startup"),
                AutoSize = true,
                Margin = new Padding(3, 4, 3, 4)
            };
            grid.Controls.Add(_runOnStartup, 0, row);
            grid.SetColumnSpan(_runOnStartup, 2);
            row++;

            _autoUpdate = new CheckBox
            {
                Text = LocaleManager.Get("settings.auto_update"),
                AutoSize = true,
                Margin = new Padding(3, 4, 3, 4)
            };
            grid.Controls.Add(_autoUpdate, 0, row);
            grid.SetColumnSpan(_autoUpdate, 2);
            row++;

            _updateTemplates = new CheckBox
            {
                Text = LocaleManager.Get("settings.update_templates"),
                AutoSize = true,
                Margin = new Padding(3, 4, 3, 4)
            };
            grid.Controls.Add(_updateTemplates, 0, row);
            grid.SetColumnSpan(_updateTemplates, 2);
            row++;

            _adoptRomm = new CheckBox
            {
                Text = LocaleManager.Get("settings.adopt_romm"),
                AutoSize = true,
                Margin = new Padding(3, 4, 3, 4)
            };
            grid.Controls.Add(_adoptRomm, 0, row);
            grid.SetColumnSpan(_adoptRomm, 2);
            row++;

            grid.Controls.Add(UiKit.Label(LocaleManager.Get("settings.roms_path")), 0, row);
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
            _romsPath = new TextBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(3, 3, 6, 3)
            };
            var browseButton = UiKit.Button("...", OnBrowseRomsPath);
            browseButton.MinimumSize = new Size(36, 26);
            browseButton.Margin = new Padding(0, 1, 0, 1);
            romsPanel.Controls.Add(_romsPath, 0, 0);
            romsPanel.Controls.Add(browseButton, 1, 0);
            grid.Controls.Add(romsPanel, 1, row++);

            var romsHint = new Label
            {
                Text = LocaleManager.Get("settings.roms_path.hint"),
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(3, 0, 3, 6)
            };
            grid.Controls.Add(romsHint, 0, row);
            grid.SetColumnSpan(romsHint, 2);
            row++;

            grid.Controls.Add(UiKit.Label(LocaleManager.Get("settings.language")), 0, row);
            _languageCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 260,
                Anchor = AnchorStyles.Left | AnchorStyles.Top
            };
            grid.Controls.Add(_languageCombo, 1, row++);

            var savePanel = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0, 6, 0, 0)
            };
            var saveButton = UiKit.Button(LocaleManager.Get("configure.save_settings"), OnSaveSettings);
            _statusLabel = new Label
            {
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(10, 9, 3, 3)
            };
            savePanel.Controls.Add(saveButton);
            savePanel.Controls.Add(_statusLabel);
            grid.Controls.Add(savePanel, 0, row);
            grid.SetColumnSpan(savePanel, 2);

            settingsGroup.Controls.Add(grid);
            root.Controls.Add(settingsGroup, 0, 1);

            // Action buttons.
            var actions = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 8)
            };
            actions.Controls.Add(UiKit.Button(LocaleManager.Get("configure.dry_run"), OnDryRun));
            actions.Controls.Add(UiKit.Button(LocaleManager.Get("configure.run_setup"), OnRunSetup));
            actions.Controls.Add(UiKit.Button(LocaleManager.Get("configure.view_log"), OnViewLog));
            _checkUpdatesButton = UiKit.Button(LocaleManager.Get("configure.check_updates"), OnCheckForUpdates);
            actions.Controls.Add(_checkUpdatesButton);
            actions.Controls.Add(UiKit.Button(LocaleManager.Get("log.close"), (s, e) => Close()));
            root.Controls.Add(actions, 0, 2);

            // Report.
            var reportGroup = new GroupBox
            {
                Text = LocaleManager.Get("configure.report.title"),
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };
            _reportBox = UiKit.MultiLineReadOnly();
            reportGroup.Controls.Add(_reportBox);
            root.Controls.Add(reportGroup, 0, 3);

            Controls.Add(root);
        }

        private void LoadSettingsIntoControls()
        {
            var screen = UiKit.PrimaryScreenSize();
            _pinballHint.Text = LocaleManager.Get("settings.pinball_hint", screen.Width, screen.Height);
            _inputCombo.SelectedIndex = EmulatorInputTypes.Normalize(_settings.InputType) == EmulatorInputTypes.Arcade ? 1 : 0;
            _pinballWidth.Value = ClampNumeric(_settings.PinballWidth, _pinballWidth);
            _pinballHeight.Value = ClampNumeric(_settings.PinballHeight, _pinballHeight);
            _runOnStartup.Checked = _settings.RunOnStartup;
            _autoUpdate.Checked = _settings.AutoUpdateEnabled;
            _updateTemplates.Checked = _settings.UpdateTemplates;
            _adoptRomm.Checked = _settings.AdoptRommRomsPath;
            _romsPath.Text = _settings.RomsPath ?? string.Empty;

            _languageCombo.Items.Clear();
            _languageCombo.Items.Add(new LanguageOption("auto", LocaleManager.Get("settings.language.auto")));
            foreach (var pair in LocaleManager.GetAvailableLanguages(_paths.LocalesDir))
            {
                _languageCombo.Items.Add(new LanguageOption(pair.Key, pair.Value));
            }

            var current = string.IsNullOrWhiteSpace(_settings.Language) ? "auto" : _settings.Language.Trim();
            var selected = 0;
            for (var i = 0; i < _languageCombo.Items.Count; i++)
            {
                if (string.Equals(((LanguageOption)_languageCombo.Items[i]).Code, current, StringComparison.OrdinalIgnoreCase))
                {
                    selected = i;
                    break;
                }
            }

            _languageCombo.SelectedIndex = selected;
        }

        private static decimal ClampNumeric(int value, NumericUpDown control)
        {
            if (value < control.Minimum) return control.Minimum;
            if (value > control.Maximum) return control.Maximum;
            return value;
        }

        private void RefreshEnvironment()
        {
            var romm = RommSettingsReader.Read(_paths);
            var hint = GamesXmlReader.FindRomRootHint(_paths);
            var lines = new List<string>
            {
                LocaleManager.Get("configure.root", _paths.InstallRoot)
            };

            if (!romm.Found)
            {
                lines.Add(LocaleManager.Get("configure.romm.missing", romm.FilePath));
            }
            else if (string.IsNullOrWhiteSpace(romm.RomsPath))
            {
                lines.Add(LocaleManager.Get("configure.romm.no_path", romm.FilePath));
            }
            else
            {
                lines.Add(LocaleManager.Get("configure.romm.found", romm.FilePath, romm.RomsPath));
            }

            lines.Add(LocaleManager.Get(
                "configure.hint",
                string.IsNullOrWhiteSpace(hint) ? LocaleManager.Get("configure.hint.none") : hint));
            _environmentLabel.Text = string.Join(Environment.NewLine, lines);
        }

        private PluginSettings BuildSettingsFromControls()
        {
            var settings = _settings.Clone();
            settings.InputType = _inputCombo.SelectedIndex == 1 ? EmulatorInputTypes.Arcade : EmulatorInputTypes.Gamepad;
            settings.PinballWidth = (int)_pinballWidth.Value;
            settings.PinballHeight = (int)_pinballHeight.Value;
            settings.RunOnStartup = _runOnStartup.Checked;
            settings.AutoUpdateEnabled = _autoUpdate.Checked;
            settings.UpdateTemplates = _updateTemplates.Checked;
            settings.AdoptRommRomsPath = _adoptRomm.Checked;
            settings.RomsPath = (_romsPath.Text ?? string.Empty).Trim();
            var language = _languageCombo.SelectedItem as LanguageOption;
            settings.Language = language == null ? "auto" : language.Code;
            settings.Normalize();
            return settings;
        }

        private bool SaveSettings()
        {
            try
            {
                var updated = BuildSettingsFromControls();
                SettingsStore.Save(_paths, updated);
                _settings = updated;
                _statusLabel.Text = LocaleManager.Get("configure.saved");
                return true;
            }
            catch (Exception ex)
            {
                UiKit.ShowError(this, ex, Text);
                return false;
            }
        }

        private void OnSaveSettings(object sender, EventArgs e)
        {
            SaveSettings();
        }

        private void OnBrowseRomsPath(object sender, EventArgs e)
        {
            var selected = UiKit.BrowseFolder(this, LocaleManager.Get("settings.roms_path"), _romsPath.Text);
            if (selected != null)
            {
                _romsPath.Text = selected;
            }
        }

        private RunOptions CreateRunOptions(bool dryRun)
        {
            var screen = UiKit.PrimaryScreenSize();
            return new RunOptions
            {
                DryRun = dryRun,
                ScreenWidth = screen.Width,
                ScreenHeight = screen.Height
            };
        }

        private void OnDryRun(object sender, EventArgs e)
        {
            try
            {
                // A dry run must be read-only: use the current form values without saving them.
                var settings = BuildSettingsFromControls();
                var result = _runner.Run(settings, CreateRunOptions(dryRun: true));
                _reportBox.Text = RunReportFormatter.FormatRun(result);
                _reportBox.SelectionStart = 0;
                _reportBox.SelectionLength = 0;
            }
            catch (Exception ex)
            {
                UiKit.ShowError(this, ex, Text);
            }
        }

        private void OnRunSetup(object sender, EventArgs e)
        {
            try
            {
                if (!UiKit.Confirm(this, LocaleManager.Get("configure.confirm_run"), Text))
                {
                    return;
                }

                if (!SaveSettings())
                {
                    return;
                }

                UseWaitCursor = true;
                try
                {
                    var result = _runner.Run(_settings, CreateRunOptions(dryRun: false));
                    _reportBox.Text = RunReportFormatter.FormatRun(result);
                    _reportBox.SelectionStart = 0;
                    _reportBox.SelectionLength = 0;
                    RefreshEnvironment();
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

        private void OnViewLog(object sender, EventArgs e)
        {
            using (var form = new LogViewerForm(_paths))
            {
                form.ShowDialog(this);
            }
        }

        private async void OnCheckForUpdates(object sender, EventArgs e)
        {
            if (_checkUpdatesButton != null)
            {
                _checkUpdatesButton.Enabled = false;
            }

            try
            {
                // Use the current checkbox values as the default for the prompt
                // without saving settings behind the user's back.
                var current = BuildSettingsFromControls();
                var orchestrator = new PluginUpdateOrchestrator(
                    new WinFormsUpdatePrompts(),
                    getDefaultUpdateTemplates: () => current.UpdateTemplates,
                    log: message =>
                    {
                        try
                        {
                            new SetupLog(_paths.LogsDir).Info("[update] " + message);
                        }
                        catch
                        {
                        }
                    });
                await orchestrator.RunManualCheckAsync();
            }
            catch (Exception ex)
            {
                UiKit.ShowError(this, ex, Text);
            }
            finally
            {
                if (_checkUpdatesButton != null)
                {
                    _checkUpdatesButton.Enabled = true;
                }
            }
        }

        private sealed class LanguageOption
        {
            public LanguageOption(string code, string name)
            {
                Code = code;
                Name = name;
            }

            public string Code { get; }
            public string Name { get; }

            public override string ToString() => Name;
        }
    }
}
