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
        private readonly List<Action> _localeRefresh = new List<Action>();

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
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8)
            };
            TrackLocale(environmentGroup, "Text", "configure.info.group");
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
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 8, 0, 8)
            };
            TrackLocale(settingsGroup, "Text", "settings.group");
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

            grid.Controls.Add(CreateLocalizedLabel("settings.input_type"), 0, row);
            _inputCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 220,
                Anchor = AnchorStyles.Left | AnchorStyles.Top
            };
            grid.Controls.Add(_inputCombo, 1, row++);

            grid.Controls.Add(CreateLocalizedLabel("settings.pinball_width"), 0, row);
            _pinballWidth = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 10000,
                Width = 120,
                Anchor = AnchorStyles.Left | AnchorStyles.Top
            };
            grid.Controls.Add(_pinballWidth, 1, row++);

            grid.Controls.Add(CreateLocalizedLabel("settings.pinball_height"), 0, row);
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
                AutoSize = true,
                Margin = new Padding(3, 4, 3, 4)
            };
            TrackLocale(_runOnStartup, "Text", "settings.run_on_startup");
            grid.Controls.Add(_runOnStartup, 0, row);
            grid.SetColumnSpan(_runOnStartup, 2);
            row++;

            _autoUpdate = new CheckBox
            {
                AutoSize = true,
                Margin = new Padding(3, 4, 3, 4)
            };
            TrackLocale(_autoUpdate, "Text", "settings.auto_update");
            grid.Controls.Add(_autoUpdate, 0, row);
            grid.SetColumnSpan(_autoUpdate, 2);
            row++;

            _updateTemplates = new CheckBox
            {
                AutoSize = true,
                Margin = new Padding(3, 4, 3, 4)
            };
            TrackLocale(_updateTemplates, "Text", "settings.update_templates");
            grid.Controls.Add(_updateTemplates, 0, row);
            grid.SetColumnSpan(_updateTemplates, 2);
            row++;

            _adoptRomm = new CheckBox
            {
                AutoSize = true,
                Margin = new Padding(3, 4, 3, 4)
            };
            TrackLocale(_adoptRomm, "Text", "settings.adopt_romm");
            grid.Controls.Add(_adoptRomm, 0, row);
            grid.SetColumnSpan(_adoptRomm, 2);
            row++;

            grid.Controls.Add(CreateLocalizedLabel("settings.roms_path"), 0, row);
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
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(3, 0, 3, 6)
            };
            TrackLocale(romsHint, "Text", "settings.roms_path.hint");
            grid.Controls.Add(romsHint, 0, row);
            grid.SetColumnSpan(romsHint, 2);
            row++;

            grid.Controls.Add(CreateLocalizedLabel("settings.language"), 0, row);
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
            TrackLocale(saveButton, "Text", "configure.save_settings");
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
            var dryRunButton = UiKit.Button(LocaleManager.Get("configure.dry_run"), OnDryRun);
            TrackLocale(dryRunButton, "Text", "configure.dry_run");
            actions.Controls.Add(dryRunButton);
            var runSetupButton = UiKit.Button(LocaleManager.Get("configure.run_setup"), OnRunSetup);
            TrackLocale(runSetupButton, "Text", "configure.run_setup");
            actions.Controls.Add(runSetupButton);
            var viewLogButton = UiKit.Button(LocaleManager.Get("configure.view_log"), OnViewLog);
            TrackLocale(viewLogButton, "Text", "configure.view_log");
            actions.Controls.Add(viewLogButton);
            _checkUpdatesButton = UiKit.Button(LocaleManager.Get("configure.check_updates"), OnCheckForUpdates);
            TrackLocale(_checkUpdatesButton, "Text", "configure.check_updates");
            actions.Controls.Add(_checkUpdatesButton);
            var closeButton = UiKit.Button(LocaleManager.Get("log.close"), (s, e) => Close());
            TrackLocale(closeButton, "Text", "log.close");
            actions.Controls.Add(closeButton);
            root.Controls.Add(actions, 0, 2);

            // Report.
            var reportGroup = new GroupBox
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };
            TrackLocale(reportGroup, "Text", "configure.report.title");
            _reportBox = UiKit.MultiLineReadOnly();
            reportGroup.Controls.Add(_reportBox);
            root.Controls.Add(reportGroup, 0, 3);

            Controls.Add(root);
        }

        private Label CreateLocalizedLabel(string key)
        {
            var label = UiKit.Label(LocaleManager.Get(key));
            TrackLocale(label, "Text", key);
            return label;
        }

        /// <summary>
        /// Registers a control text refresh so switching the language in Settings
        /// updates the already-open form immediately (without a LaunchBox restart).
        /// </summary>
        private void TrackLocale(Control control, string propertyName, string key)
        {
            if (control == null)
            {
                return;
            }

            var property = control.GetType().GetProperty(propertyName);
            Action apply = () =>
            {
                var value = LocaleManager.Get(key);
                if (property != null && property.CanWrite)
                {
                    property.SetValue(control, value, null);
                }
            };
            apply();
            _localeRefresh.Add(apply);
        }

        private void ApplyLanguageToControls()
        {
            Text = LocaleManager.Get("form.configure.title");
            foreach (var refresh in _localeRefresh)
            {
                refresh();
            }

            LoadSettingsIntoControls();
            RefreshEnvironment();
        }

        private void LoadSettingsIntoControls()
        {
            var screen = UiKit.PrimaryScreenSize();
            _pinballHint.Text = LocaleManager.Get("settings.pinball_hint", screen.Width, screen.Height);
            _inputCombo.Items.Clear();
            _inputCombo.Items.Add(LocaleManager.Get("input.gamepad"));
            _inputCombo.Items.Add(LocaleManager.Get("input.arcade"));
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
                var resolvedLanguage = LocaleManager.ResolveLanguage(updated.Language);
                var languageChanged = !string.Equals(
                    LocaleManager.CurrentLanguage,
                    resolvedLanguage,
                    StringComparison.OrdinalIgnoreCase);

                SettingsStore.Save(_paths, updated);
                _settings = updated;

                if (languageChanged)
                {
                    LocaleManager.Initialize(_paths.LocalesDir, resolvedLanguage);
                    ApplyLanguageToControls();
                }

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
