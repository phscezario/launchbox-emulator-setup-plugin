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
        private bool _resizingColumns;
        private bool _columnFitPending;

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
                ShowItemToolTips = true,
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
            _list.Resize += (s, e) => ScheduleResizeColumns();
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
            UiKit.ConfigureForm(this);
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
                    item.ToolTipText =
                        name + Environment.NewLine +
                        LocaleManager.Get("emulators.col.status") + ": " + statusText + Environment.NewLine +
                        LocaleManager.Get("emulators.col.rom_root") + ": " + romRoot + Environment.NewLine +
                        LocaleManager.Get("emulators.col.source") + ": " + source + Environment.NewLine +
                        LocaleManager.Get("emulators.col.input") + ": " + input;
                    _list.Items.Add(item);
                }

                _list.EndUpdate();
                ResizeColumns();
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

        /// <summary>
        /// ListView scrollbars can change after the Resize event returns, so
        /// fit once more on the next message loop to settle the final state.
        /// </summary>
        private void ScheduleResizeColumns()
        {
            if (_columnFitPending)
            {
                return;
            }

            if (!_list.IsHandleCreated)
            {
                ResizeColumns();
                return;
            }

            _columnFitPending = true;
            _list.BeginInvoke((Action)(() =>
            {
                _columnFitPending = false;
                ResizeColumns();
            }));
        }

        /// <summary>
        /// Measures headers and cell contents and distributes the available
        /// width so columns stay readable at any DPI and window size.
        /// </summary>
        private void ResizeColumns()
        {
            if (_resizingColumns || _list == null || _list.Columns.Count == 0)
            {
                return;
            }

            _resizingColumns = true;
            try
            {
                // Applying widths can make a scrollbar appear or disappear,
                // which changes the client size. Re-run until it settles.
                for (var pass = 0; pass < 4; pass++)
                {
                    var clientWidth = _list.ClientSize.Width;
                    var clientHeight = _list.ClientSize.Height;
                    if (clientWidth <= 10)
                    {
                        return;
                    }

                    var count = _list.Columns.Count;
                    var font = _list.Font;
                    var padding = Math.Max(16, font.Height);
                    var required = new int[count];
                    var minimum = new int[count];
                    for (var i = 0; i < count; i++)
                    {
                        var header = _list.Columns[i].Text ?? string.Empty;
                        var maxText = TextRenderer.MeasureText(header, font).Width;
                        foreach (ListViewItem item in _list.Items)
                        {
                            var text = i < item.SubItems.Count ? item.SubItems[i].Text : string.Empty;
                            maxText = Math.Max(maxText, TextRenderer.MeasureText(text ?? string.Empty, font).Width);
                        }

                        minimum[i] = TextRenderer.MeasureText(header, font).Width + padding;
                        required[i] = Math.Max(minimum[i], maxText + padding);
                    }

                    // ClientSize already excludes a visible vertical scrollbar.
                    // Keep a few pixels of slack so the ListView never adds a
                    // horizontal scrollbar for rounding differences.
                    var available = clientWidth - 4;
                    if (available <= 0)
                    {
                        return;
                    }

                    var totalMinimum = 0;
                    var totalRequired = 0;
                    for (var i = 0; i < count; i++)
                    {
                        totalMinimum += minimum[i];
                        totalRequired += required[i];
                    }

                    var widths = new int[count];
                    if (available >= totalRequired)
                    {
                        Array.Copy(required, widths, count);
                        // Spend the spare width on the ROM root column (index 2).
                        var extra = available - totalRequired;
                        var rootIndex = Math.Min(2, count - 1);
                        widths[rootIndex] += extra;
                    }
                    else
                    {
                        var baseTotal = Math.Min(available, totalMinimum);
                        for (var i = 0; i < count; i++)
                        {
                            widths[i] = totalMinimum > 0
                                ? Math.Max(1, (int)Math.Floor((double)baseTotal * minimum[i] / totalMinimum))
                                : 1;
                        }

                        var spare = available - Sum(widths);
                        var wants = new int[count];
                        var totalWant = 0;
                        for (var i = 0; i < count; i++)
                        {
                            wants[i] = Math.Max(0, required[i] - widths[i]);
                            totalWant += wants[i];
                        }

                        if (spare > 0 && totalWant > 0)
                        {
                            var given = 0;
                            for (var i = 0; i < count; i++)
                            {
                                var share = (int)Math.Floor((double)spare * wants[i] / totalWant);
                                widths[i] += share;
                                given += share;
                            }

                            // Give the rounding remainder to the column with the biggest shortfall.
                            var remainder = spare - given;
                            if (remainder > 0)
                            {
                                var largest = 0;
                                for (var i = 1; i < count; i++)
                                {
                                    if (wants[i] > wants[largest])
                                    {
                                        largest = i;
                                    }
                                }

                                widths[largest] += remainder;
                            }
                        }
                        else if (spare > 0)
                        {
                            widths[Math.Min(2, count - 1)] += spare;
                        }
                    }

                    var overflow = Sum(widths) - available;
                    if (overflow > 0)
                    {
                        widths[Math.Min(2, count - 1)] = Math.Max(1, widths[Math.Min(2, count - 1)] - overflow);
                    }
                    else if (overflow < 0)
                    {
                        widths[Math.Min(2, count - 1)] += -overflow;
                    }

                    UiKit.ApplyColumnWidths(_list, widths);
                    if (_list.ClientSize.Width == clientWidth
                        && _list.ClientSize.Height == clientHeight)
                    {
                        break;
                    }
                }
            }
            finally
            {
                _resizingColumns = false;
            }
        }

        private static int Sum(int[] values)
        {
            var total = 0;
            for (var i = 0; i < values.Length; i++)
            {
                total += values[i];
            }

            return total;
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
