using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ShiftsView.Infrastructure;
using ShiftsView.Model;

namespace ShiftsView.UI
{
    /// <summary>Отдельное окно с графиком работы продавцов (без редактирования).</summary>
    public sealed class ScheduleForm : Form
    {
        private static readonly Color MutedColor = ColorTranslator.FromHtml("#475569");

        private AppSettings _settings;
        private ReadOnlyGridView _grid;
        private Label _subtitle;
        private Label _summary;
        private DateTime _lastDate = DateTime.Today;

        private readonly Font _gridFont = new Font("Segoe UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font _gridBoldFont = new Font("Segoe UI", 8.5f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _gridHeaderFont = new Font("Segoe UI", 8.25f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _titleFont = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _subtitleFont = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Timer _refreshTimer = new Timer();

        public ScheduleForm(AppSettings settings)
        {
            _settings = (settings ?? AppSettings.CreateDefault()).Clone();

            Text = "Смены — график работы";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(940, 620);
            MinimumSize = new Size(760, 480);
            MinimizeBox = true;
            MaximizeBox = false;
            TopMost = false;
            ShowInTaskbar = true;
            Font = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            BackColor = ColorTranslator.FromHtml("#F3F5F8");
            Padding = new Padding(10);
            Icon = AppIcon.Value;

            BuildUi();
            RefreshSchedule(_settings);

            _refreshTimer.Interval = 60000;
            _refreshTimer.Tick += (sender, args) =>
            {
                if (DateTime.Today != _lastDate)
                {
                    RefreshSchedule(_settings);
                }
            };
            _refreshTimer.Start();
        }

        public void RefreshSchedule(AppSettings settings)
        {
            if (settings != null)
            {
                _settings = settings.Clone();
            }

            _lastDate = DateTime.Today;
            BuildGrid();
        }

        private void BuildUi()
        {
            var title = new Label
            {
                Text = "График работы продавцов",
                Font = _titleFont,
                AutoSize = true,
                Dock = DockStyle.Top,
                ForeColor = ColorTranslator.FromHtml("#0F172A"),
                Margin = new Padding(0, 0, 0, 2)
            };

            _subtitle = new Label
            {
                Text = string.Empty,
                Font = _subtitleFont,
                AutoSize = true,
                Dock = DockStyle.Top,
                ForeColor = MutedColor,
                Margin = new Padding(0, 0, 0, 8)
            };

            var subtitleOnDark = _subtitle;

            _grid = new ReadOnlyGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeColumns = false,
                AllowUserToResizeRows = false,
                AllowUserToOrderColumns = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 40,
                EnableHeadersVisualStyles = false,
                GridColor = ColorTranslator.FromHtml("#E2E8F0"),
                Font = _gridFont,
                Margin = new Padding(0)
            };
            _grid.DefaultCellStyle.Font = _gridFont;
            _grid.ColumnHeadersDefaultCellStyle.Font = _gridHeaderFont;
            _grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            _grid.RowTemplate.Height = 30;

            _summary = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Top,
                ForeColor = MutedColor,
                Margin = new Padding(0, 8, 0, 0)
            };

            var closeButton = new Button
            {
                Text = "Закрыть",
                AutoSize = true,
                MinimumSize = new Size(100, 30),
                Margin = new Padding(6, 4, 0, 4)
            };
            closeButton.Click += (sender, args) => Close();

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                WrapContents = false,
                Margin = new Padding(0)
            };
            buttons.Controls.Add(closeButton);

            var bottom = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(0, 8, 0, 0)
            };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.Controls.Add(new Label { Text = string.Empty, AutoSize = false, Dock = DockStyle.Fill }, 0, 0);
            bottom.Controls.Add(buttons, 1, 0);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(subtitleOnDark, 0, 1);
            layout.Controls.Add(_grid, 0, 2);
            layout.Controls.Add(_summary, 0, 3);
            layout.Controls.Add(bottom, 0, 4);

            Controls.Add(layout);
            CancelButton = closeButton;
            AcceptButton = closeButton;
        }

        private void BuildGrid()
        {
            var settings = _settings;
            var palette = ThemeManager.GetPalette(settings.Window.Theme);
            var today = DateTime.Today;
            const int days = 14;

            _grid.SuspendLayout();
            try
            {
                _grid.Rows.Clear();
                _grid.Columns.Clear();
                _grid.BackgroundColor = palette.Surface;
                _grid.GridColor = palette.GridLine;
                _grid.DefaultCellStyle.BackColor = palette.Surface;
                _grid.DefaultCellStyle.SelectionBackColor = palette.TodayCell;
                _grid.DefaultCellStyle.SelectionForeColor = palette.Text;
                _grid.ColumnHeadersDefaultCellStyle.BackColor = palette.GridHeader;
                _grid.ColumnHeadersDefaultCellStyle.ForeColor = palette.Muted;
                _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = palette.GridHeader;
                _grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = palette.Text;

                var dateColumn = new DataGridViewTextBoxColumn
                {
                    Name = "date",
                    HeaderText = "Дата",
                    Width = 120,
                    ReadOnly = true,
                    SortMode = DataGridViewColumnSortMode.NotSortable,
                    Frozen = true,
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.None
                };
                dateColumn.HeaderCell.Style.BackColor = palette.GridHeader;
                dateColumn.HeaderCell.Style.ForeColor = palette.Muted;
                dateColumn.HeaderCell.Style.SelectionBackColor = palette.GridHeader;
                dateColumn.HeaderCell.Style.SelectionForeColor = palette.Muted;
                dateColumn.DefaultCellStyle.BackColor = palette.GridHeader;
                dateColumn.DefaultCellStyle.ForeColor = palette.Muted;
                dateColumn.DefaultCellStyle.Font = _gridBoldFont;
                _grid.Columns.Add(dateColumn);

                foreach (var store in settings.Stores)
                {
                    var column = new DataGridViewTextBoxColumn
                    {
                        Name = "store_" + store.Id,
                        HeaderText = store.Name,
                        ReadOnly = true,
                        SortMode = DataGridViewColumnSortMode.NotSortable,
                        AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                        MinimumWidth = 140,
                        FillWeight = 1
                    };
                    column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    column.HeaderCell.Style.Font = _gridBoldFont;
                    column.HeaderCell.Style.BackColor = palette.GridHeader;
                    column.HeaderCell.Style.ForeColor = palette.Text;
                    column.HeaderCell.Style.SelectionBackColor = palette.GridHeader;
                    column.HeaderCell.Style.SelectionForeColor = palette.Text;
                    _grid.Columns.Add(column);
                }

                for (int day = 0; day < days; day++)
                {
                    var date = today.AddDays(day);
                    int rowIndex = _grid.Rows.Add();
                    var row = _grid.Rows[rowIndex];
                    bool isToday = day == 0;
                    int block = ScheduleEngine.BlockIndex(settings, date);
                    Color rowBack = (block & 1) != 0 ? palette.BlockAlt : palette.Surface;

                    var dateCell = row.Cells[0];
                    dateCell.Value = date.ToString("dd.MM") + " · " + RussianDate.WeekdayShort(date.DayOfWeek);
                    dateCell.Style.BackColor = isToday
                        ? Blend(palette.TodayCell, palette.Surface, 0.25)
                        : palette.GridHeader;
                    dateCell.Style.ForeColor = isToday ? palette.Text : palette.Muted;
                    dateCell.Style.SelectionBackColor = dateCell.Style.BackColor;
                    dateCell.Style.SelectionForeColor = dateCell.Style.ForeColor;

                    for (int i = 0; i < settings.Stores.Count; i++)
                    {
                        var store = settings.Stores[i];
                        var shift = ScheduleEngine.ShiftFor(settings, store, date);
                        var cell = row.Cells[i + 1];
                        cell.Value = shift.HasSeller ? shift.Seller : "—";
                        cell.Style.ForeColor = shift.HasSeller ? palette.Text : palette.Caption;
                        cell.Style.BackColor = isToday ? palette.TodayCell : rowBack;
                        cell.Style.SelectionBackColor = cell.Style.BackColor;
                        cell.Style.SelectionForeColor = cell.Style.ForeColor;
                    }
                }

                _grid.ClearSelection();
                _grid.CurrentCell = null;
            }
            finally
            {
                _grid.ResumeLayout();
            }

            var storeNow = settings.ThisStore;
            if (storeNow == null)
            {
                _subtitle.Text = "Точка этого компьютера не выбрана.";
            }
            else
            {
                var shift = ScheduleEngine.ShiftFor(settings, storeNow, today);
                _subtitle.Text = "Сегодня: " + storeNow.Name + " — " +
                                 (shift.HasSeller ? shift.Seller : "нет продавца") +
                                 " (" + RussianDate.FormatRange(shift.Start, shift.End) + ")" +
                                 " · точка этого компьютера";
            }

            var workload = ScheduleEngine.Workload(settings, DateTime.Today, days);
            if (workload.Count == 0)
            {
                _summary.Text = "Нет данных для графика.";
            }
            else
            {
                var parts = workload
                    .OrderByDescending(pair => pair.Value)
                    .ThenBy(pair => pair.Key, StringComparer.CurrentCulture)
                    .Select(pair => pair.Key + " — " + pair.Value)
                    .ToList();
                _summary.Text = "За 14 дней (по всем точкам): " + string.Join(", ", parts.ToArray()) +
                                ". Один продавец может работать в нескольких точках.";
            }

            _summary.MaximumSize = new Size(Math.Max(300, ClientSize.Width - 40), 0);
        }

        private static Color Blend(Color first, Color second, double secondWeight)
        {
            secondWeight = Math.Max(0, Math.Min(1, secondWeight));
            double firstWeight = 1 - secondWeight;
            return Color.FromArgb(
                (int)Math.Round(first.R * firstWeight + second.R * secondWeight),
                (int)Math.Round(first.G * firstWeight + second.G * secondWeight),
                (int)Math.Round(first.B * firstWeight + second.B * secondWeight));
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            var area = Screen.FromControl(this).WorkingArea;
            if (Width > area.Width - 20)
            {
                Width = Math.Max(720, area.Width - 20);
            }
            if (Height > area.Height - 20)
            {
                Height = Math.Max(480, area.Height - 20);
            }
            if (Left < area.Left)
            {
                Left = area.Left;
            }
            if (Top < area.Top)
            {
                Top = area.Top;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ClearGridSelection();
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            ClearGridSelection();
        }

        private void ClearGridSelection()
        {
            if (_grid == null)
            {
                return;
            }

            _grid.ClearSelection();
            _grid.CurrentCell = null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _refreshTimer.Dispose();
                _gridFont.Dispose();
                _gridBoldFont.Dispose();
                _gridHeaderFont.Dispose();
                _titleFont.Dispose();
                _subtitleFont.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
