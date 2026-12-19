using System;
using System.Drawing;
using System.Windows.Forms;
using EmulatorSetup.Core.Configurators;
using EmulatorSetup.Core.Detection;
using EmulatorSetup.Core.Reporting;
using EmulatorSetup.Core.Locale;
using EmulatorSetup.Core.Models;
using EmulatorSetup.Core.Paths;
using EmulatorSetup.Core.Resolution;
using EmulatorSetup.Core.Storage;

namespace EmulatorSetup.UI
{
    /// <summary>
    /// "Gamebox: Emulators" — lists every emulator the plugin knows about with
    /// its LaunchBox/disk status and resolved ROM root. Opening one (click,
    /// Enter, double-click or the Open button) shows its detail form.
    /// </summary>
    public sealed class EmulatorsListForm : Form
    {
        private readonly LaunchBoxPaths _paths;
        private ListView _list;
        private Button _openButton;
        private bool _detailOpen;

        public EmulatorsListForm(LaunchBoxPaths paths)
        {
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));

            Text = LocaleManager.Get("form.emulators.title");
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1080, 580);
            MinimumSize = new Size(860, 420);
            ShowInTaskbar = true;
            Font = SystemFonts.MessageBoxFont ?? Control.DefaultFont;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(10)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var hint = new Label
            {
                Text = LocaleManager.Get("emulators.hint"),
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(3, 0, 3, 8)
            };
            root.Controls.Add(hint, 0, 0);

            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                GridLines = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable
            };
            _list.Columns.Add(LocaleManager.Get("emulators.col.emulator"), 210);
            _list.Columns.Add(LocaleManager.Get("emulators.col.status"), 190);
            _list.Columns.Add(LocaleManager.Get("emulators.col.rom_root"), 330);
            _list.Columns.Add(LocaleManager.Get("emulators.col.source"), 170);
            _list.Columns.Add(LocaleManager.Get("emulators.col.input"), 90);
            _list.ItemActivate += OnItemActivate;
            _list.MouseClick += OnListMouseClick;
            _list.KeyDown += OnListKeyDown;
            _list.SelectedIndexChanged += (s, e) => UpdateButtons();
            root.Controls.Add(_list, 0, 1);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0, 8, 0, 0)
            };
            _openButton = UiKit.Button(LocaleManager.Get("emulators.open"), (s, e) => OpenSelected());
            buttons.Controls.Add(_openButton);
            buttons.Controls.Add(UiKit.Button(LocaleManager.Get("emulators.refresh"), (s, e) => LoadData()));
            buttons.Controls.Add(UiKit.Button(LocaleManager.Get("emulators.close"), (s, e) => Close()));
            root.Controls.Add(buttons, 0, 2);

            Controls.Add(root);
            Load += (s, e) => LoadData();
        }

        private void LoadData()
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                _list.BeginUpdate();
                _list.Items.Clear();

                var settings = SettingsStore.Load(_paths);
                var romm = RommSettingsReader.Read(_paths);
                var hint = GamesXmlReader.FindRomRootHint(_paths);
                var detections = EmulatorDetector.DetectAll(_paths, EmulatorCatalog.All);

                foreach (var detection in detections)
                {
                    var definition = detection.Definition;
                    var name = EmulatorCatalog.GetDisplayName(definition);

                    string statusText;
                    if (detection.Status == EmulatorStatus.Active && !definition.ManagesConfiguration)
                    {
                        statusText = LocaleManager.Get("status.noManagedConfig");
                    }
                    else
                    {
                        statusText = RunReportFormatter.StatusLabel(detection.Status);
                    }

                    var romRoot = LocaleManager.Get("emulators.none");
                    var source = LocaleManager.Get("emulators.none");
                    var input = LocaleManager.Get("emulators.none");

                    if (definition.ManagesConfiguration && detection.Status != EmulatorStatus.NotInstalled)
                    {
                        var resolution = RomRootResolver.Resolve(settings, definition.Key, romm, _paths, hint);
                        romRoot = resolution.Path;
                        source = RunReportFormatter.SourceLabel(resolution.SourceKey);
                        input = RunReportFormatter.InputLabel(EmulatorSettingsResolver.ResolveInputType(settings, definition.Key));
                    }

                    var item = new ListViewItem(name) { Tag = detection };
                    item.SubItems.Add(statusText);
                    item.SubItems.Add(romRoot);
                    item.SubItems.Add(source);
                    item.SubItems.Add(input);
                    _list.Items.Add(item);
                }

                _list.EndUpdate();
            }
            catch (Exception ex)
            {
                UiKit.ShowError(this, ex, Text);
            }
            finally
            {
                Cursor = Cursors.Default;
                UpdateButtons();
            }
        }

        private void UpdateButtons()
        {
            if (_openButton != null)
            {
                _openButton.Enabled = _list.SelectedItems.Count == 1;
            }
        }

        private void OnItemActivate(object sender, EventArgs e)
        {
            OpenSelected();
        }

        private void OnListMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            var info = _list.HitTest(e.Location);
            if (info.Item != null)
            {
                OpenDetails(info.Item);
            }
        }

        private void OnListKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                OpenSelected();
            }
        }

        private void OpenSelected()
        {
            if (_list.SelectedItems.Count == 1)
            {
                OpenDetails(_list.SelectedItems[0]);
            }
        }

        private void OpenDetails(ListViewItem item)
        {
            if (_detailOpen || item == null)
            {
                return;
            }

            var detection = item.Tag as EmulatorDetection;
            if (detection == null)
            {
                return;
            }

            _detailOpen = true;
            try
            {
                using (var form = new EmulatorDetailForm(_paths, detection.Definition))
                {
                    form.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                UiKit.ShowError(this, ex, Text);
            }
            finally
            {
                _detailOpen = false;
            }

            LoadData();
        }
    }
}
