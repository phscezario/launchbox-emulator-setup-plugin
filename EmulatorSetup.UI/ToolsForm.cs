using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Tools;

namespace EmulatorSetup.UI
{
    /// <summary>
    /// "Gamebox: Tools" — WinForms replacement for the old _Config helper
    /// scripts: dependencies, store portals, controller tools, Visual Pinball /
    /// VPinMAME repair and machine modes. All logic lives in
    /// EmulatorSetup.Core.Tools; this form only presents and invokes it.
    /// </summary>
    public sealed class ToolsForm : Form
    {
        private readonly LaunchBoxPaths _paths;
        private readonly VendorToolsService _vendor;
        private readonly ControllerToolsService _controllers;
        private readonly PinballToolsService _pinball;
        private readonly ModesService _modes;

        private ListView _dependenciesList;
        private ListView _portalsList;
        private ListView _driversList;
        private Label _xpadderStatus;
        private Label _x360ceStatus;
        private Label _ppjoyStatus;
        private Label _pinballStatusLabel;
        private Label _pinballWarningLabel;
        private ComboBox _platformXmlCombo;
        private CheckBox _dryRun;
        private TextBox _resultBox;
        private bool _busy;

        public ToolsForm(LaunchBoxPaths paths)
        {
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
            _vendor = new VendorToolsService(_paths);
            _controllers = new ControllerToolsService(_paths);
            _pinball = new PinballToolsService(_paths);
            _modes = new ModesService(_paths);

            BuildUi();
            RefreshAll();
            UiKit.ConfigureForm(this);
        }

        private void BuildUi()
        {
            Text = LocaleManager.Get("form.tools.title");
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1080, 780);
            MinimumSize = new Size(900, 640);
            ShowInTaskbar = true;
            MaximizeBox = true;
            Font = SystemFonts.MessageBoxFont ?? Control.DefaultFont;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(10)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 190f));

            var tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 8)
            };
            tabs.TabPages.Add(BuildDependenciesTab());
            tabs.TabPages.Add(BuildPortalsTab());
            tabs.TabPages.Add(BuildControllersTab());
            tabs.TabPages.Add(BuildPinballTab());
            tabs.TabPages.Add(BuildModesTab());
            root.Controls.Add(tabs, 0, 0);

            var bottom = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0)
            };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _dryRun = new CheckBox
            {
                Text = LocaleManager.Get("tools.dry_run"),
                AutoSize = true,
                Margin = new Padding(3, 0, 3, 6)
            };
            bottom.Controls.Add(_dryRun, 0, 0);

            var resultGroup = new GroupBox
            {
                Text = LocaleManager.Get("tools.result"),
                Dock = DockStyle.Top,
                Height = 150,
                Padding = new Padding(8, 6, 8, 8),
                Margin = new Padding(0)
            };
            _resultBox = UiKit.MultiLineReadOnly();
            _resultBox.Text = LocaleManager.Get("tools.result.empty");
            resultGroup.Controls.Add(_resultBox);
            bottom.Controls.Add(resultGroup, 0, 1);

            root.Controls.Add(bottom, 0, 1);
            Controls.Add(root);
        }

        private TabPage BuildDependenciesTab()
        {
            return BuildVendorTab(
                "tools.tab.dependencies",
                LocaleManager.Get("tools.hint.dependencies", _paths.DependenciesDir),
                out _dependenciesList,
                OnInstallDependencies);
        }

        private TabPage BuildPortalsTab()
        {
            return BuildVendorTab(
                "tools.tab.portals",
                LocaleManager.Get("tools.hint.portals", _paths.PortalsDir),
                out _portalsList,
                OnInstallPortals);
        }

        private TabPage BuildVendorTab(string titleKey, string hintText, out ListView list, EventHandler onRun)
        {
            var page = new TabPage(LocaleManager.Get(titleKey)) { Padding = new Padding(8) };
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var hint = new Label
            {
                Text = hintText,
                AutoSize = true,
                Dock = DockStyle.Fill,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(3, 0, 3, 8)
            };
            layout.Controls.Add(hint, 0, 0);

            var listView = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                CheckBoxes = true,
                HideSelection = false,
                ShowItemToolTips = true,
                Margin = new Padding(0, 0, 0, 8)
            };
            listView.Columns.Add(LocaleManager.Get("tools.col.item"), 420);
            listView.Columns.Add(LocaleManager.Get("tools.col.file"), 330);
            listView.Columns.Add(LocaleManager.Get("tools.col.status"), 130);
            listView.Resize += (s, e) => UiKit.FitListColumns(listView, 1);
            layout.Controls.Add(listView, 0, 1);
            list = listView;

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0)
            };
            var refreshButton = UiKit.Button(LocaleManager.Get("tools.refresh"), (s, e) => RefreshAll());
            var runButton = UiKit.Button(LocaleManager.Get("tools.run_selected"), onRun);
            buttons.Controls.Add(refreshButton);
            buttons.Controls.Add(runButton);
            layout.Controls.Add(buttons, 0, 2);

            page.Controls.Add(layout);
            return page;
        }

        private TabPage BuildControllersTab()
        {
            var page = new TabPage(LocaleManager.Get("tools.tab.controllers")) { Padding = new Padding(8), AutoScroll = true };
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 4
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            // XPadder.
            var xpadderGroup = new GroupBox
            {
                Text = LocaleManager.Get("tools.controllers.xpadder"),
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 8)
            };
            var xpadderLayout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 2 };
            xpadderLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _xpadderStatus = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 6) };
            xpadderLayout.Controls.Add(_xpadderStatus, 0, 0);
            var xpadderButtons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = new Padding(0) };
            xpadderButtons.Controls.Add(UiKit.Button(
                LocaleManager.Get("tools.controllers.xpadder.compat"),
                async (s, e) => await RunAction(
                    LocaleManager.Get("tools.controllers.xpadder.compat"),
                    () => new ToolSummary { Outcomes = new[] { _controllers.ApplyXpadderCompatibility(_dryRun.Checked) } })));
            xpadderButtons.Controls.Add(UiKit.Button(
                LocaleManager.Get("tools.controllers.xpadder.launch"),
                async (s, e) => await RunAction(
                    LocaleManager.Get("tools.controllers.xpadder.launch"),
                    () => new ToolSummary { Outcomes = new[] { _controllers.LaunchXpadder(_dryRun.Checked) } })));
            xpadderButtons.Controls.Add(UiKit.Button(
                LocaleManager.Get("tools.controllers.xpadder.startup"),
                async (s, e) => await RunAction(
                    LocaleManager.Get("tools.controllers.xpadder.startup"),
                    () => new ToolSummary { Outcomes = new[] { _controllers.CreateXpadderStartupShortcut(_dryRun.Checked) } })));
            xpadderLayout.Controls.Add(xpadderButtons, 0, 1);
            xpadderGroup.Controls.Add(xpadderLayout);
            layout.Controls.Add(xpadderGroup, 0, 0);

            // X360CE.
            var x360Group = new GroupBox
            {
                Text = LocaleManager.Get("tools.controllers.x360ce"),
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 8)
            };
            var x360Layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 2 };
            x360Layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _x360ceStatus = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 6) };
            x360Layout.Controls.Add(_x360ceStatus, 0, 0);
            var x360Buttons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = new Padding(0) };
            x360Buttons.Controls.Add(UiKit.Button(
                LocaleManager.Get("tools.controllers.x360ce.presets"),
                OnCopyX360cePresets));
            x360Buttons.Controls.Add(UiKit.Button(
                LocaleManager.Get("tools.controllers.x360ce.launch"),
                async (s, e) => await RunAction(
                    LocaleManager.Get("tools.controllers.x360ce.launch"),
                    () => new ToolSummary { Outcomes = new[] { _controllers.LaunchX360ce(_dryRun.Checked) } })));
            x360Buttons.Controls.Add(UiKit.Button(
                LocaleManager.Get("tools.controllers.x360ce.startup"),
                async (s, e) => await RunAction(
                    LocaleManager.Get("tools.controllers.x360ce.startup"),
                    () => new ToolSummary { Outcomes = new[] { _controllers.CreateX360ceStartupShortcut(_dryRun.Checked) } })));
            x360Layout.Controls.Add(x360Buttons, 0, 1);
            x360Group.Controls.Add(x360Layout);
            layout.Controls.Add(x360Group, 0, 1);

            // Drivers.
            var driversGroup = new GroupBox
            {
                Text = LocaleManager.Get("tools.controllers.drivers"),
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 8)
            };
            var driversLayout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 3 };
            driversLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            var driversHint = new Label
            {
                Text = _paths.ControllersDir,
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(3, 0, 3, 6)
            };
            driversLayout.Controls.Add(driversHint, 0, 0);
            _driversList = new ListView
            {
                Dock = DockStyle.Top,
                Height = 74,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                ShowItemToolTips = true,
                Margin = new Padding(0, 0, 0, 6)
            };
            _driversList.Columns.Add(LocaleManager.Get("tools.col.item"), 240);
            _driversList.Columns.Add(LocaleManager.Get("tools.col.file"), 320);
            _driversList.Columns.Add(LocaleManager.Get("tools.col.status"), 120);
            _driversList.Resize += (s, e) => UiKit.FitListColumns(_driversList, 1);
            driversLayout.Controls.Add(_driversList, 0, 1);
            var driverButtons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = new Padding(0) };
            driverButtons.Controls.Add(UiKit.Button(
                LocaleManager.Get("tools.controllers.drivers.install"),
                OnInstallControllerDrivers));
            driversLayout.Controls.Add(driverButtons, 0, 2);
            driversGroup.Controls.Add(driversLayout);
            layout.Controls.Add(driversGroup, 0, 2);

            // PPJoy.
            var ppjoyGroup = new GroupBox
            {
                Text = LocaleManager.Get("tools.controllers.ppjoy"),
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0)
            };
            var ppjoyLayout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 2 };
            ppjoyLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _ppjoyStatus = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(3, 0, 3, 6) };
            ppjoyLayout.Controls.Add(_ppjoyStatus, 0, 0);
            var ppjoyButtons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = new Padding(0) };
            ppjoyButtons.Controls.Add(UiKit.Button(LocaleManager.Get("tools.controllers.ppjoy.install"), OnInstallPpJoy));
            ppjoyLayout.Controls.Add(ppjoyButtons, 0, 1);
            ppjoyGroup.Controls.Add(ppjoyLayout);
            layout.Controls.Add(ppjoyGroup, 0, 3);

            page.Controls.Add(layout);
            return page;
        }

        private TabPage BuildPinballTab()
        {
            var page = new TabPage(LocaleManager.Get("tools.tab.pinball")) { Padding = new Padding(8), AutoScroll = true };
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 2
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            var group = new GroupBox
            {
                Text = LocaleManager.Get("tools.pinball.group"),
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 8)
            };
            var groupLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 3
            };
            groupLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            var hint = new Label
            {
                Text = LocaleManager.Get("tools.pinball.hint"),
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(3, 0, 3, 8)
            };
            groupLayout.Controls.Add(hint, 0, 0);

            _pinballStatusLabel = new Label
            {
                AutoSize = true,
                Margin = new Padding(3, 0, 3, 8)
            };
            groupLayout.Controls.Add(_pinballStatusLabel, 0, 1);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0)
            };
            buttons.Controls.Add(UiKit.Button(LocaleManager.Get("tools.refresh"), (s, e) => RefreshPinballStatus()));
            buttons.Controls.Add(UiKit.Button(
                LocaleManager.Get("tools.pinball.com.register"),
                OnRegisterVpinMameCom));
            groupLayout.Controls.Add(buttons, 0, 2);

            group.Controls.Add(groupLayout);
            layout.Controls.Add(group, 0, 0);

            _pinballWarningLabel = new Label
            {
                AutoSize = true,
                ForeColor = Color.DarkRed,
                Margin = new Padding(3, 0, 3, 0)
            };
            layout.Controls.Add(_pinballWarningLabel, 0, 1);

            page.Controls.Add(layout);
            return page;
        }

        private TabPage BuildModesTab()
        {
            var page = new TabPage(LocaleManager.Get("tools.tab.modes")) { Padding = new Padding(8), AutoScroll = true };
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 3
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            // Emulator modes.
            var modeGroup = new GroupBox
            {
                Text = LocaleManager.Get("tools.modes.group.emulators"),
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 8)
            };
            var modeGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 4
            };
            modeGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            modeGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            AddModeRow(modeGrid, 0, LocaleManager.Get("tools.modes.reset"), null, OnResetEmulators);
            AddModeRow(modeGrid, 1, LocaleManager.Get("tools.modes.gamebox"), LocaleManager.Get("tools.modes.gamebox_hint"), OnGameboxMode);
            AddModeRow(modeGrid, 2, LocaleManager.Get("tools.modes.arcade"), LocaleManager.Get("tools.modes.arcade_hint"), OnArcadeMode);
            AddModeRow(modeGrid, 3, LocaleManager.Get("tools.modes.lpt"), LocaleManager.Get("tools.modes.lpt_hint"), OnLptSwitchMode);
            modeGroup.Controls.Add(modeGrid);
            layout.Controls.Add(modeGroup, 0, 0);

            // Windows platform XML.
            var xmlGroup = new GroupBox
            {
                Text = LocaleManager.Get("tools.modes.xml.group"),
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, 8)
            };
            var xmlLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 3
            };
            xmlLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            xmlLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _platformXmlCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Fill,
                Margin = new Padding(3, 3, 7, 3)
            };
            foreach (var option in ModesService.PlatformXmlOptions)
            {
                _platformXmlCombo.Items.Add(LocaleManager.Get(option.VariantLabelKey));
            }
            if (_platformXmlCombo.Items.Count > 0)
            {
                _platformXmlCombo.SelectedIndex = 0;
            }
            xmlLayout.Controls.Add(_platformXmlCombo, 0, 0);
            xmlLayout.Controls.Add(UiKit.Button(LocaleManager.Get("tools.modes.xml.copy"), OnCopyPlatformXml), 1, 0);
            var xmlHint = new Label
            {
                Text = LocaleManager.Get("tools.modes.xml.hint"),
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(3, 4, 3, 0)
            };
            xmlLayout.Controls.Add(xmlHint, 0, 1);
            xmlLayout.SetColumnSpan(xmlHint, 2);
            xmlGroup.Controls.Add(xmlLayout);
            layout.Controls.Add(xmlGroup, 0, 1);

            var safety = new Label
            {
                Text = LocaleManager.Get("tools.modes.backup_hint"),
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(3, 0, 3, 0)
            };
            layout.Controls.Add(safety, 0, 2);

            page.Controls.Add(layout);
            return page;
        }

        private static void AddModeRow(TableLayoutPanel grid, int row, string buttonText, string hintText, EventHandler onClick)
        {
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var button = UiKit.Button(buttonText, onClick);
            button.Margin = new Padding(0, 2, 10, 2);
            grid.Controls.Add(button, 0, row);
            var hint = new Label
            {
                Text = hintText ?? string.Empty,
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Anchor = AnchorStyles.Left | AnchorStyles.Top,
                Margin = new Padding(0, 6, 0, 2)
            };
            grid.Controls.Add(hint, 1, row);
        }

        private void RefreshAll()
        {
            RefreshVendorList(_dependenciesList, _vendor.ListDependencies());
            RefreshVendorList(_portalsList, _vendor.ListPortals());
            RefreshControllerStatus();
            RefreshPinballStatus();
        }

        private static void RefreshVendorList(ListView list, IReadOnlyList<VendorItemStatus> statuses)
        {
            if (list == null)
            {
                return;
            }

            list.BeginUpdate();
            try
            {
                list.Items.Clear();
                foreach (var status in statuses)
                {
                    var item = new ListViewItem(status.Item.Name)
                    {
                        Tag = status.Item,
                        Checked = status.Exists
                    };
                    item.SubItems.Add(status.Item.FileName);
                    var presence = LocaleManager.Get(status.Exists ? "tools.available" : "tools.missing");
                    item.SubItems.Add(presence);
                    item.ToolTipText =
                        status.Item.Name + Environment.NewLine +
                        LocaleManager.Get("tools.col.file") + ": " + status.Item.FileName + Environment.NewLine +
                        LocaleManager.Get("tools.col.status") + ": " + presence;
                    if (!status.Exists)
                    {
                        item.ForeColor = SystemColors.GrayText;
                    }

                    list.Items.Add(item);
                }
            }
            finally
            {
                list.EndUpdate();
            }

            UiKit.FitListColumns(list, 1);
        }

        private void RefreshControllerStatus()
        {
            if (_xpadderStatus != null)
            {
                _xpadderStatus.Text = LocaleManager.Get(
                    "tools.controllers.xpadder_hint",
                    _controllers.XpadderExe,
                    PresenceText(_controllers.XpadderExists));
            }

            if (_x360ceStatus != null)
            {
                _x360ceStatus.Text = LocaleManager.Get(
                    "tools.controllers.x360ce_hint",
                    _controllers.X360ceExe,
                    PresenceText(_controllers.X360ceExists),
                    _controllers.X360cePresetSourceDir,
                    PresenceText(_controllers.X360cePresetsExist));
            }

            if (_ppjoyStatus != null)
            {
                _ppjoyStatus.Text = LocaleManager.Get(
                    "tools.controllers.ppjoy_hint",
                    _controllers.PpJoyInstaller,
                    PresenceText(_controllers.PpJoyExists));
            }

            if (_driversList != null)
            {
                _driversList.BeginUpdate();
                try
                {
                    _driversList.Items.Clear();
                    foreach (var status in _controllers.ListControllerDrivers())
                    {
                        var item = new ListViewItem(status.Item.Name);
                        item.SubItems.Add(status.Item.FileName);
                        var presence = LocaleManager.Get(status.Exists ? "tools.available" : "tools.missing");
                        item.SubItems.Add(presence);
                        item.ToolTipText =
                            status.Item.Name + Environment.NewLine +
                            LocaleManager.Get("tools.col.file") + ": " + status.Item.FileName + Environment.NewLine +
                            LocaleManager.Get("tools.col.status") + ": " + presence;
                        if (!status.Exists)
                        {
                            item.ForeColor = SystemColors.GrayText;
                        }

                        _driversList.Items.Add(item);
                    }
                }
                finally
                {
                    _driversList.EndUpdate();
                }

                UiKit.FitListColumns(_driversList, 1);
            }
        }

        private void RefreshPinballStatus()
        {
            if (_pinballStatusLabel == null)
            {
                return;
            }

            var status = _pinball.GetStatus();
            var lines = new List<string>
            {
                LocaleManager.Get("tools.pinball.dll64", status.VPinMame64Dll, PresenceText(status.VPinMame64Present)),
                LocaleManager.Get("tools.pinball.dll32", status.VPinMame32Dll, PresenceText(status.VPinMame32Present)),
                LocaleManager.Get(
                    "tools.pinball.bass",
                    PresenceText(status.Bass64Present),
                    PresenceText(status.Bass32Present)),
                LocaleManager.Get("tools.pinball.com64", ComStateText(status.Com64, status.Com64Path)),
                LocaleManager.Get("tools.pinball.com32", ComStateText(status.Com32, status.Com32Path)),
                LocaleManager.Get("tools.pinball.plugins", status.PluginsFolder, PresenceText(status.PluginsFolderPresent)),
                LocaleManager.Get("tools.pinball.ini", status.IniPath),
                LocaleManager.Get(
                    "tools.pinball.pinmamepath",
                    status.PinMamePathConfigured
                        ? status.PinMamePathIni
                        : LocaleManager.Get("tools.pinball.not_configured"))
            };
            _pinballStatusLabel.Text = string.Join(Environment.NewLine, lines);

            if (_pinballWarningLabel != null)
            {
                var warnings = new List<string>();
                if (!status.PluginsFolderPresent)
                {
                    warnings.Add(LocaleManager.Get("tools.pinball.plugins.warning", status.PluginsFolder));
                }

                if (!status.PinMamePathConfigured)
                {
                    warnings.Add(LocaleManager.Get("tools.pinball.ini.warning", status.IniPath));
                }

                if (!status.Bass64Present || !status.Bass32Present)
                {
                    warnings.Add(LocaleManager.Get("tools.pinball.bass.warning"));
                }

                if (status.Com64 != PinballRegistrationState.Registered ||
                    status.Com32 != PinballRegistrationState.Registered)
                {
                    warnings.Add(LocaleManager.Get("tools.pinball.com.warning"));
                }

                _pinballWarningLabel.Text = string.Join(Environment.NewLine, warnings);
                _pinballWarningLabel.Visible = warnings.Count > 0;
            }
        }

        private static string ComStateText(PinballRegistrationState state, string registeredPath)
        {
            switch (state)
            {
                case PinballRegistrationState.Registered:
                    return LocaleManager.Get("tools.pinball.com.registered", registeredPath);
                case PinballRegistrationState.Stale:
                    return LocaleManager.Get("tools.pinball.com.stale", registeredPath);
                default:
                    return LocaleManager.Get("tools.pinball.com.missing");
            }
        }

        private async void OnRegisterVpinMameCom(object sender, EventArgs e)
        {
            var dryRun = _dryRun.Checked;
            if (!dryRun && !UiKit.Confirm(this, LocaleManager.Get("tools.confirm.vpinmame_com"), Text))
            {
                return;
            }

            await RunAction(
                LocaleManager.Get("tools.pinball.com.register"),
                () => _pinball.RegisterCom(dryRun));
        }

        private static string PresenceText(bool present)
            => LocaleManager.Get(present ? "tools.present" : "tools.absent");

        private static List<string> GetCheckedIds(ListView list)
        {
            var ids = new List<string>();
            if (list == null)
            {
                return ids;
            }

            foreach (ListViewItem item in list.CheckedItems)
            {
                if (item.Tag is VendorItem vendor)
                {
                    ids.Add(vendor.Id);
                }
            }

            return ids;
        }

        private async void OnInstallDependencies(object sender, EventArgs e)
        {
            var ids = GetCheckedIds(_dependenciesList);
            if (ids.Count == 0)
            {
                AppendResult(LocaleManager.Get("tools.no_selection"));
                return;
            }

            var dryRun = _dryRun.Checked;
            if (!dryRun && !UiKit.Confirm(this, LocaleManager.Get("tools.confirm.install"), Text))
            {
                return;
            }

            await RunAction(
                LocaleManager.Get("tools.install_selected"),
                () => _vendor.InstallDependencies(ids, dryRun));
        }

        private async void OnInstallPortals(object sender, EventArgs e)
        {
            var ids = GetCheckedIds(_portalsList);
            if (ids.Count == 0)
            {
                AppendResult(LocaleManager.Get("tools.no_selection"));
                return;
            }

            var dryRun = _dryRun.Checked;
            if (!dryRun && !UiKit.Confirm(this, LocaleManager.Get("tools.confirm.install"), Text))
            {
                return;
            }

            await RunAction(
                LocaleManager.Get("tools.run_selected"),
                () => _vendor.InstallPortals(ids, dryRun));
        }

        private async void OnCopyX360cePresets(object sender, EventArgs e)
        {
            var dryRun = _dryRun.Checked;
            if (!dryRun && !UiKit.Confirm(this, LocaleManager.Get("tools.confirm.x360ce_presets"), Text))
            {
                return;
            }

            await RunAction(
                LocaleManager.Get("tools.controllers.x360ce.presets"),
                () => new ToolSummary { Outcomes = _controllers.CopyX360cePresets(dryRun) });
        }

        private async void OnInstallControllerDrivers(object sender, EventArgs e)
        {
            var dryRun = _dryRun.Checked;
            if (!dryRun && !UiKit.Confirm(this, LocaleManager.Get("tools.confirm.drivers"), Text))
            {
                return;
            }

            await RunAction(
                LocaleManager.Get("tools.controllers.drivers.install"),
                () => _controllers.InstallControllerDrivers(dryRun));
        }

        private async void OnInstallPpJoy(object sender, EventArgs e)
        {
            var dryRun = _dryRun.Checked;
            if (!dryRun && !UiKit.Confirm(this, LocaleManager.Get("tools.confirm.ppjoy"), Text))
            {
                return;
            }

            await RunAction(
                LocaleManager.Get("tools.controllers.ppjoy.install"),
                () => new ToolSummary { Outcomes = new[] { _controllers.InstallPpJoy(dryRun) } });
        }

        private async void OnResetEmulators(object sender, EventArgs e)
        {
            var dryRun = _dryRun.Checked;
            if (!dryRun && !UiKit.Confirm(this, LocaleManager.Get("tools.confirm.mode"), Text))
            {
                return;
            }

            await RunAction(
                LocaleManager.Get("tools.modes.reset"),
                () => new ToolSummary { Outcomes = new[] { _modes.ResetEmulators(dryRun) } });
        }

        private async void OnGameboxMode(object sender, EventArgs e)
        {
            var dryRun = _dryRun.Checked;
            if (!dryRun && !UiKit.Confirm(this, LocaleManager.Get("tools.confirm.mode"), Text))
            {
                return;
            }

            await RunAction(LocaleManager.Get("tools.modes.gamebox"), () => _modes.ApplyGameboxMode(dryRun));
        }

        private async void OnArcadeMode(object sender, EventArgs e)
        {
            var dryRun = _dryRun.Checked;
            if (!dryRun && !UiKit.Confirm(this, LocaleManager.Get("tools.confirm.mode"), Text))
            {
                return;
            }

            await RunAction(LocaleManager.Get("tools.modes.arcade"), () => _modes.ApplyArcadeMode(dryRun));
        }

        private async void OnLptSwitchMode(object sender, EventArgs e)
        {
            var dryRun = _dryRun.Checked;
            if (!dryRun && !UiKit.Confirm(this, LocaleManager.Get("tools.confirm.mode"), Text))
            {
                return;
            }

            await RunAction(LocaleManager.Get("tools.modes.lpt"), () => _modes.ApplyLptSwitchMode(dryRun));
        }

        private async void OnCopyPlatformXml(object sender, EventArgs e)
        {
            var index = _platformXmlCombo?.SelectedIndex ?? -1;
            if (index < 0 || index >= ModesService.PlatformXmlOptions.Count)
            {
                return;
            }

            var dryRun = _dryRun.Checked;
            if (!dryRun && !UiKit.Confirm(this, LocaleManager.Get("tools.confirm.mode"), Text))
            {
                return;
            }

            var option = ModesService.PlatformXmlOptions[index];
            await RunAction(
                LocaleManager.Get("tools.modes.xml.copy"),
                () => new ToolSummary { Outcomes = new[] { _modes.CopyPlatformXml(option, dryRun) } });
        }

        private async Task RunAction(string label, Func<ToolSummary> action)
        {
            if (_busy)
            {
                return;
            }

            _busy = true;
            UseWaitCursor = true;
            try
            {
                var summary = await Task.Run(action);
                AppendOutcomes(label, summary);
                RefreshAll();
            }
            catch (Exception ex)
            {
                AppendResult(LocaleManager.Get("message.error", ex.Message));
            }
            finally
            {
                _busy = false;
                UseWaitCursor = false;
            }
        }

        private void AppendOutcomes(string label, ToolSummary summary)
        {
            var outcomes = summary?.Outcomes ?? Array.Empty<ToolOutcome>();
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("== " + label + " ==");
            foreach (var outcome in outcomes)
            {
                var line = new StringBuilder();
                line.Append('[').Append(LocaleManager.Get(outcome.StatusKey)).Append("] ").Append(outcome.Item);
                var message = LocalizeMessage(outcome.Message);
                if (!string.IsNullOrWhiteSpace(message))
                {
                    line.Append(" - ").Append(message);
                }

                if (!string.IsNullOrWhiteSpace(outcome.TargetPath))
                {
                    line.Append(" | ").Append(outcome.TargetPath);
                }

                if (!string.IsNullOrWhiteSpace(outcome.BackupPath))
                {
                    line.Append(" | ").Append(LocaleManager.Get("tools.result.backup", outcome.BackupPath));
                }

                if (outcome.ExitCode.HasValue)
                {
                    line.Append(" | ").Append(LocaleManager.Get("tools.result.exit", outcome.ExitCode.Value));
                }

                sb.AppendLine(line.ToString());
            }

            var count = outcomes.Count;
            var problems = summary?.ProblemCount ?? outcomes.Count(o => o.IsProblem);
            sb.AppendLine(problems > 0
                ? LocaleManager.Get("tools.done.problems", count, problems)
                : LocaleManager.Get("tools.done.ok", count));

            AppendResult(sb.ToString());
        }

        private static string LocalizeMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return string.Empty;
            }

            return message.StartsWith("tools.", StringComparison.Ordinal)
                ? LocaleManager.Get(message)
                : message;
        }

        private void AppendResult(string text)
        {
            if (_resultBox == null || string.IsNullOrEmpty(text))
            {
                return;
            }

            if (_resultBox.TextLength == 0 || _resultBox.Text == LocaleManager.Get("tools.result.empty"))
            {
                _resultBox.Text = string.Empty;
            }

            _resultBox.AppendText(text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine));
            if (!_resultBox.Text.EndsWith(Environment.NewLine, StringComparison.Ordinal))
            {
                _resultBox.AppendText(Environment.NewLine);
            }

            _resultBox.SelectionStart = _resultBox.TextLength;
            _resultBox.ScrollToCaret();
        }
    }
}
