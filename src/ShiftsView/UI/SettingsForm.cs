using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ShiftsView.Infrastructure;
using ShiftsView.Model;

namespace ShiftsView.UI
{
    /// <summary>Окно настроек: точки, продавцы, график, вид виджета, автозапуск.</summary>
    public sealed class SettingsForm : Form
    {
        private static readonly Color MutedColor = ColorTranslator.FromHtml("#475569");
        private static readonly Color ErrorColor = ColorTranslator.FromHtml("#B91C1C");
        private static readonly Color PageColor = Color.White;

        private readonly SettingsStore _store;
        private AppSettings _draft;
        private bool _loading;

        private TabControl _tabs;
        private TabPage _scheduleTab;
        private TabPage _previewTab;
        private TabPage _optionsTab;

        private ComboBox _thisStore;
        private NumericUpDown _blockDays;
        private DateTimePicker _cycleStart;

        private ListBox _storesList;
        private ListBox _queueList;
        private TextBox _sellerInput;
        private GroupBox _queueGroup;

        private Button _addStoreButton;
        private Button _renameStoreButton;
        private Button _removeStoreButton;
        private Button _addSellerButton;
        private Button _renameSellerButton;
        private Button _removeSellerButton;
        private Button _moveUpButton;
        private Button _moveDownButton;

        private DataGridView _preview;
        private Label _previewSummary;
        private Label _status;

        private CheckBox _compact;
        private CheckBox _topMost;
        private CheckBox _autoStart;
        private ComboBox _theme;
        private Button _resetPosition;

        private readonly Font _gridFont = new Font("Segoe UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font _gridBoldFont = new Font("Segoe UI", 8.5f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _gridHeaderFont = new Font("Segoe UI", 8.25f, FontStyle.Bold, GraphicsUnit.Point);

        public SettingsForm(AppSettings settings, SettingsStore store, bool autoStartEnabled)
        {
            _store = store;
            _draft = (settings ?? AppSettings.CreateDefault()).Clone();
            AutoStartEnabled = autoStartEnabled;

            Text = "Смены — настройки";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1000, 660);
            MinimumSize = new Size(800, 540);
            MaximizeBox = false;
            MinimizeBox = true;
            TopMost = false;
            ShowInTaskbar = true;
            Font = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            BackColor = ColorTranslator.FromHtml("#F3F5F8");
            Padding = new Padding(10);
            Icon = AppIcon.Value;

            BuildUi();
            PopulateFromDraft();
        }

        public AppSettings Result { get; private set; }

        public bool AutoStartEnabled { get; private set; }

        /// <summary>Настройки сохранены и записаны в файл. Окно остаётся обычным, не поверх других окон.</summary>
        public event EventHandler SettingsSaved;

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
                Height = Math.Max(500, area.Height - 20);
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

        private void BuildUi()
        {
            _tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = Font,
                Padding = new Point(14, 6)
            };

            _scheduleTab = new TabPage("Расписание") { BackColor = PageColor, Padding = new Padding(10) };
            _previewTab = new TabPage("График на 14 дней") { BackColor = PageColor, Padding = new Padding(10) };
            _optionsTab = new TabPage("Окно и запуск") { BackColor = PageColor, Padding = new Padding(10) };

            _scheduleTab.Controls.Add(BuildScheduleTab());
            _previewTab.Controls.Add(BuildPreviewTab());
            _optionsTab.Controls.Add(BuildOptionsTab());

            _tabs.TabPages.Add(_scheduleTab);
            _tabs.TabPages.Add(_previewTab);
            _tabs.TabPages.Add(_optionsTab);
            _tabs.SelectedIndexChanged += (sender, args) =>
            {
                if (_tabs.SelectedTab == _previewTab)
                {
                    UpdatePreview();
                }
            };

            var bottom = BuildBottomBar();
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(_tabs, 0, 0);
            layout.Controls.Add(bottom, 0, 1);

            Controls.Add(layout);
        }

        private Control BuildScheduleTab()
        {
            _thisStore = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Top
            };
            _thisStore.SelectedIndexChanged += (sender, args) =>
            {
                if (_loading)
                {
                    return;
                }

                int index = _thisStore.SelectedIndex;
                if (index >= 0 && index < _draft.Stores.Count)
                {
                    _draft.ThisStoreId = _draft.Stores[index].Id;
                    if (_storesList != null && _storesList.SelectedIndex != index)
                    {
                        _storesList.SelectedIndex = index;
                    }
                }
                UpdateStatus();
            };

            _blockDays = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 31,
                Value = 2,
                Width = 80,
                TextAlign = HorizontalAlignment.Left
            };
            _blockDays.ValueChanged += (sender, args) =>
            {
                if (!_loading)
                {
                    UpdateStatus();
                    if (_tabs.SelectedTab == _previewTab)
                    {
                        UpdatePreview();
                    }
                }
            };

            _cycleStart = new DateTimePicker
            {
                Format = DateTimePickerFormat.Long,
                Dock = DockStyle.Top,
                Value = DateTime.Today
            };
            _cycleStart.ValueChanged += (sender, args) =>
            {
                if (!_loading)
                {
                    UpdateStatus();
                    if (_tabs.SelectedTab == _previewTab)
                    {
                        UpdatePreview();
                    }
                }
            };

            var fields = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 3,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 8)
            };
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
            fields.Controls.Add(BuildField("Точка, на которой стоит этот компьютер", _thisStore), 0, 0);
            fields.Controls.Add(BuildField("Длина смены, дней", _blockDays), 1, 0);
            fields.Controls.Add(BuildField("Первый день графика", _cycleStart), 2, 0);

            _storesList = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0)
            };
            _storesList.SelectedIndexChanged += StoresListOnSelectedIndexChanged;
            _storesList.DoubleClick += (sender, args) => RenameStore();

            _addStoreButton = MakeButton("Добавить", (sender, args) => AddStore());
            _renameStoreButton = MakeButton("Переименовать", (sender, args) => RenameStore());
            _removeStoreButton = MakeButton("Удалить", (sender, args) => RemoveStore());
            var storeButtons = MakeButtonRow(_addStoreButton, _renameStoreButton, _removeStoreButton);

            var storesGroup = new GroupBox
            {
                Text = "Точки (магазины)",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };
            var storesInner = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };
            storesInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            storesInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            storesInner.Controls.Add(_storesList, 0, 0);
            storesInner.Controls.Add(storeButtons, 0, 1);
            storesGroup.Controls.Add(storesInner);

            _queueGroup = new GroupBox
            {
                Text = "Продавцы в точке — по порядку",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };

            _queueList = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0)
            };
            _queueList.SelectedIndexChanged += (sender, args) => UpdateQueueButtons();
            _queueList.DoubleClick += (sender, args) => RenameSeller();

            _sellerInput = new TextBox { Dock = DockStyle.Fill, MaxLength = 40 };
            _sellerInput.KeyDown += (sender, args) =>
            {
                if (args.KeyCode == Keys.Enter)
                {
                    AddSellersFromInput();
                    args.SuppressKeyPress = true;
                }
            };
            _addSellerButton = MakeButton("Добавить", (sender, args) => AddSellersFromInput());
            var inputPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 6, 0, 0)
            };
            inputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            inputPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            inputPanel.Controls.Add(_sellerInput, 0, 0);
            inputPanel.Controls.Add(_addSellerButton, 1, 0);

            _renameSellerButton = MakeButton("Переименовать", (sender, args) => RenameSeller());
            _removeSellerButton = MakeButton("Удалить", (sender, args) => RemoveSeller());
            _moveUpButton = MakeButton("Вверх", (sender, args) => MoveSeller(-1));
            _moveDownButton = MakeButton("Вниз", (sender, args) => MoveSeller(1));
            var sellerButtons = MakeButtonRow(_renameSellerButton, _removeSellerButton, _moveUpButton, _moveDownButton);

            var queueHint = new Label
            {
                Text = "Смена переходит к следующему по списку. Когда список заканчивается, он начинается снова. " +
                       "Двойной щелчок — переименовать.",
                AutoSize = true,
                ForeColor = MutedColor,
                Dock = DockStyle.Top,
                MaximumSize = new Size(600, 0),
                Margin = new Padding(0, 0, 0, 6)
            };

            var queueInner = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4
            };
            queueInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            queueInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            queueInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            queueInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            queueInner.Controls.Add(queueHint, 0, 0);
            queueInner.Controls.Add(_queueList, 0, 1);
            queueInner.Controls.Add(inputPanel, 0, 2);
            queueInner.Controls.Add(sellerButtons, 0, 3);
            _queueGroup.Controls.Add(queueInner);

            var lists = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 4, 0, 8)
            };
            lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f));
            lists.Controls.Add(storesGroup, 0, 0);
            lists.Controls.Add(_queueGroup, 1, 0);

            var hint = new Label
            {
                Text = "График строится автоматически: каждая точка идёт по своему списку продавцов, " +
                       "смена меняется каждые N дней. Первый день графика — день, когда в каждой точке " +
                       "работает первый продавец из её списка. Менять дату каждый месяц или год не нужно — " +
                       "это постоянная точка отсчёта. Чтобы продавец работал в двух точках, " +
                       "добавьте его в списки обеих точек.",
                AutoSize = true,
                ForeColor = MutedColor,
                Dock = DockStyle.Top,
                MaximumSize = new Size(940, 0)
            };

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(fields, 0, 0);
            root.Controls.Add(lists, 0, 1);
            root.Controls.Add(hint, 0, 2);
            return root;
        }

        private Control BuildPreviewTab()
        {
            var title = new Label
            {
                Text = "Ближайшие две недели: строки — дни, столбцы — точки. Сегодняшний день выделен.",
                AutoSize = true,
                ForeColor = MutedColor,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 0, 0, 8)
            };

            _preview = new ReadOnlyGridView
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
                ColumnHeadersHeight = 44,
                EnableHeadersVisualStyles = false,
                GridColor = ColorTranslator.FromHtml("#E2E8F0"),
                Font = _gridFont
            };
            _preview.DefaultCellStyle.Font = _gridFont;
            _preview.DefaultCellStyle.SelectionBackColor = ColorTranslator.FromHtml("#DBEAFE");
            _preview.DefaultCellStyle.SelectionForeColor = ColorTranslator.FromHtml("#0F172A");
            _preview.ColumnHeadersDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#F1F5F9");
            _preview.ColumnHeadersDefaultCellStyle.ForeColor = ColorTranslator.FromHtml("#475569");
            _preview.ColumnHeadersDefaultCellStyle.Font = _gridHeaderFont;
            _preview.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _preview.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            _preview.RowTemplate.Height = 30;

            _previewSummary = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Top,
                ForeColor = MutedColor,
                MaximumSize = new Size(940, 0),
                Margin = new Padding(0, 8, 0, 0)
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(_preview, 0, 1);
            layout.Controls.Add(_previewSummary, 0, 2);
            return layout;
        }

        private Control BuildOptionsTab()
        {
            _compact = new CheckBox
            {
                Text = "Компактный вид — только имя продавца и точка",
                AutoSize = true,
                Margin = new Padding(0, 4, 0, 8)
            };
            _compact.CheckedChanged += (sender, args) => UpdateStatus();

            _topMost = new CheckBox
            {
                Text = "Держать виджет поверх панели задач и остальных окон",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 8)
            };

            _theme = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 220
            };
            _theme.Items.AddRange(new object[] { "Как в Windows", "Светлая", "Тёмная" });
            _theme.SelectedIndex = 0;
            _theme.SelectedIndexChanged += (sender, args) =>
            {
                if (!_loading && _tabs.SelectedTab == _previewTab)
                {
                    UpdatePreview();
                }
            };

            var themeRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 8)
            };
            themeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150f));
            themeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            themeRow.Controls.Add(new Label
            {
                Text = "Тема оформления",
                AutoSize = true,
                ForeColor = MutedColor,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 4, 0, 0)
            }, 0, 0);
            themeRow.Controls.Add(_theme, 1, 0);

            _resetPosition = MakeButton("Вернуть на место", (sender, args) =>
            {
                _draft.Window.CustomPosition = false;
                _draft.Window.X = -1;
                _draft.Window.Y = -1;
                SetStatus("Позиция окна будет сброшена после сохранения.", false);
            });
            _resetPosition.AutoSize = true;
            _resetPosition.Margin = new Padding(0, 0, 0, 4);

            var windowHint = new Label
            {
                Text = "Окно можно перетащить мышью в любое место панели задач. Если панель задач " +
                       "скрыта автоматически, окно появится в правом нижнем углу экрана.",
                AutoSize = true,
                ForeColor = MutedColor,
                Dock = DockStyle.Top,
                MaximumSize = new Size(600, 0),
                Margin = new Padding(0, 4, 0, 0)
            };

            var windowInner = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 5
            };
            for (int i = 0; i < 5; i++)
            {
                windowInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
            windowInner.Controls.Add(_compact, 0, 0);
            windowInner.Controls.Add(_topMost, 0, 1);
            windowInner.Controls.Add(themeRow, 0, 2);
            windowInner.Controls.Add(_resetPosition, 0, 3);
            windowInner.Controls.Add(windowHint, 0, 4);

            var windowGroup = new GroupBox
            {
                Text = "Окно на панели задач",
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(10),
                Margin = new Padding(0, 0, 0, 10)
            };
            windowGroup.Controls.Add(windowInner);

            _autoStart = new CheckBox
            {
                Text = "Запускать при входе в Windows",
                AutoSize = true,
                Checked = AutoStartEnabled,
                Margin = new Padding(0, 0, 0, 10)
            };

            var exportButton = MakeButton("Сохранить настройки в файл…", (sender, args) => ExportSettings());
            var importButton = MakeButton("Загрузить настройки из файла…", (sender, args) => ImportSettings());
            var openFolderButton = MakeButton("Открыть папку настроек", (sender, args) => OpenSettingsFolder());
            exportButton.AutoSize = true;
            importButton.AutoSize = true;
            openFolderButton.AutoSize = true;
            var transferButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 8)
            };
            transferButtons.Controls.Add(exportButton);
            transferButtons.Controls.Add(importButton);
            transferButtons.Controls.Add(openFolderButton);

            var pathBox = new TextBox
            {
                Text = _store.FilePath,
                ReadOnly = true,
                Dock = DockStyle.Top,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = ColorTranslator.FromHtml("#F8FAFC"),
                ForeColor = MutedColor,
                Margin = new Padding(0, 0, 0, 6)
            };

            var transferHint = new Label
            {
                Text = "Чтобы перенести график на второй кассовый компьютер, сохраните настройки в файл, " +
                       "перенесите его и загрузите там. После загрузки выберите точку, на которой стоит этот компьютер.",
                AutoSize = true,
                ForeColor = MutedColor,
                Dock = DockStyle.Top,
                MaximumSize = new Size(600, 0),
                Margin = new Padding(0, 0, 0, 8)
            };

            var versionText = Application.ProductVersion;
            int plusIndex = versionText.IndexOf('+');
            if (plusIndex >= 0)
            {
                versionText = versionText.Substring(0, plusIndex);
            }

            var version = new Label
            {
                Text = "Смены, версия " + versionText + " · .NET Framework 4.8",
                AutoSize = true,
                ForeColor = MutedColor,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 4, 0, 0)
            };

            var startInner = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 5
            };
            for (int i = 0; i < 5; i++)
            {
                startInner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
            startInner.Controls.Add(_autoStart, 0, 0);
            startInner.Controls.Add(transferButtons, 0, 1);
            startInner.Controls.Add(pathBox, 0, 2);
            startInner.Controls.Add(transferHint, 0, 3);
            startInner.Controls.Add(version, 0, 4);

            var startGroup = new GroupBox
            {
                Text = "Запуск и перенос настроек",
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(10),
                Margin = new Padding(0, 0, 0, 10)
            };
            startGroup.Controls.Add(startInner);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.Controls.Add(windowGroup, 0, 0);
            root.Controls.Add(startGroup, 0, 1);
            return root;
        }

        private Control BuildBottomBar()
        {
            _status = new Label
            {
                AutoSize = false,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = MutedColor,
                AutoEllipsis = true,
                Margin = new Padding(2, 0, 8, 0)
            };

            var okButton = new Button
            {
                Text = "Сохранить",
                AutoSize = true,
                MinimumSize = new Size(100, 30),
                Margin = new Padding(6, 4, 0, 4)
            };
            okButton.Click += (sender, args) => SaveAndClose();

            var cancelButton = new Button
            {
                Text = "Отмена",
                AutoSize = true,
                MinimumSize = new Size(100, 30),
                Margin = new Padding(6, 4, 0, 4)
            };
            cancelButton.Click += (sender, args) => Close();

            var hideButton = new Button
            {
                Text = "Скрыть",
                AutoSize = true,
                MinimumSize = new Size(90, 30),
                Margin = new Padding(6, 4, 0, 4)
            };
            hideButton.Click += (sender, args) => WindowState = FormWindowState.Minimized;

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                WrapContents = false,
                Margin = new Padding(0)
            };
            buttons.Controls.Add(cancelButton);
            buttons.Controls.Add(okButton);
            buttons.Controls.Add(hideButton);

            var bar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(4, 8, 4, 0)
            };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.Controls.Add(_status, 0, 0);
            bar.Controls.Add(buttons, 1, 0);

            AcceptButton = okButton;
            CancelButton = cancelButton;
            return bar;
        }

        private void PopulateFromDraft()
        {
            _loading = true;
            try
            {
                _draft.Normalize();
                _blockDays.Value = Math.Max(_blockDays.Minimum, Math.Min(_blockDays.Maximum, _draft.BlockDays));
                if (_draft.CycleStart.Year >= 2000 && _draft.CycleStart.Year <= 2100)
                {
                    _cycleStart.Value = _draft.CycleStart;
                }

                _compact.Checked = _draft.Window.Compact;
                _topMost.Checked = _draft.Window.TopMost;
                _theme.SelectedIndex = _draft.Window.Theme == "light" ? 1 : _draft.Window.Theme == "dark" ? 2 : 0;

                RebuildStoreLists(_draft.ThisStoreId);
                _loading = false;
                FillQueue(0);
            }
            finally
            {
                _loading = false;
            }

            UpdateStatus();
            UpdateQueueButtons();
            UpdateQueueTitle();
        }

        private void RebuildStoreLists(string thisStoreId)
        {
            int selected = _storesList.SelectedIndex;
            _storesList.BeginUpdate();
            _storesList.Items.Clear();
            foreach (var store in _draft.Stores)
            {
                _storesList.Items.Add(store.Name);
            }
            _storesList.EndUpdate();

            _thisStore.BeginUpdate();
            _thisStore.Items.Clear();
            int thisIndex = 0;
            for (int i = 0; i < _draft.Stores.Count; i++)
            {
                _thisStore.Items.Add(_draft.Stores[i].Name);
                if (string.Equals(_draft.Stores[i].Id, thisStoreId, StringComparison.OrdinalIgnoreCase))
                {
                    thisIndex = i;
                }
            }
            _thisStore.EndUpdate();
            if (_thisStore.Items.Count > 0)
            {
                _thisStore.SelectedIndex = thisIndex;
            }

            if (_storesList.Items.Count > 0)
            {
                if (selected < 0 || selected >= _storesList.Items.Count)
                {
                    selected = 0;
                }
                _storesList.SelectedIndex = selected;
            }
        }

        private StoreSettings SelectedStore
        {
            get
            {
                int index = _storesList == null ? -1 : _storesList.SelectedIndex;
                if (index < 0 || index >= _draft.Stores.Count)
                {
                    return null;
                }

                return _draft.Stores[index];
            }
        }

        private void StoresListOnSelectedIndexChanged(object sender, EventArgs e)
        {
            if (_loading)
            {
                return;
            }

            FillQueue(0);
            UpdateQueueTitle();
        }

        private void FillQueue(int selectIndex)
        {
            bool previousLoading = _loading;
            _loading = true;
            try
            {
                _queueList.BeginUpdate();
                _queueList.Items.Clear();
                var store = SelectedStore;
                if (store != null && store.Sellers != null)
                {
                    foreach (var seller in store.Sellers)
                    {
                        _queueList.Items.Add(seller);
                    }
                }
                _queueList.EndUpdate();

                if (_queueList.Items.Count > 0)
                {
                    _queueList.SelectedIndex = Math.Max(0, Math.Min(selectIndex, _queueList.Items.Count - 1));
                }
            }
            finally
            {
                _loading = previousLoading;
            }

            UpdateQueueButtons();
            UpdateQueueTitle();
        }

        private void UpdateQueueTitle()
        {
            var store = SelectedStore;
            _queueGroup.Text = store == null
                ? "Продавцы в точке — по порядку"
                : "Продавцы в точке «" + store.Name + "» — по порядку";
        }

        private void UpdateQueueButtons()
        {
            int index = _queueList.SelectedIndex;
            bool has = index >= 0;
            _renameSellerButton.Enabled = has;
            _removeSellerButton.Enabled = has;
            _moveUpButton.Enabled = has && index > 0;
            _moveDownButton.Enabled = has && index < _queueList.Items.Count - 1;
            _addSellerButton.Enabled = SelectedStore != null;

            bool hasStore = SelectedStore != null;
            _renameStoreButton.Enabled = hasStore;
            _removeStoreButton.Enabled = hasStore && _draft.Stores.Count > 1;
            _addStoreButton.Enabled = true;
        }

        private void AddStore()
        {
            string name = InputDialog.Ask(this, "Новая точка",
                "Название точки (например, «Точка К»):", "Точка " + (_draft.Stores.Count + 1), 60);
            if (name == null)
            {
                return;
            }

            if (_draft.Stores.Any(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                SetStatus("Точка с таким названием уже есть.", true);
                return;
            }

            var store = new StoreSettings
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = name,
                Sellers = new List<string>()
            };
            _draft.Stores.Add(store);
            RebuildStoreLists(_draft.ThisStoreId);
            _storesList.SelectedIndex = _draft.Stores.Count - 1;
            FillQueue(0);
            _sellerInput.Focus();
            SetStatus("Точка добавлена. Теперь добавьте в неё продавцов.", false);
        }

        private void RenameStore()
        {
            var store = SelectedStore;
            if (store == null)
            {
                return;
            }

            string name = InputDialog.Ask(this, "Переименовать точку", "Название точки:", store.Name, 60);
            if (name == null || name == store.Name)
            {
                return;
            }

            if (_draft.Stores.Any(s => s != store && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                SetStatus("Точка с таким названием уже есть.", true);
                return;
            }

            store.Name = name;
            int index = _storesList.SelectedIndex;
            RebuildStoreLists(_draft.ThisStoreId);
            _storesList.SelectedIndex = index;
            UpdateQueueTitle();
            UpdateStatus();
        }

        private void RemoveStore()
        {
            var store = SelectedStore;
            if (store == null || _draft.Stores.Count <= 1)
            {
                SetStatus("Должна остаться хотя бы одна точка.", true);
                return;
            }

            var answer = MessageBox.Show(this,
                "Удалить точку «" + store.Name + "»? Её список продавцов тоже будет удалён.",
                "Удаление точки", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes)
            {
                return;
            }

            int index = _storesList.SelectedIndex;
            _draft.Stores.Remove(store);
            if (string.Equals(_draft.ThisStoreId, store.Id, StringComparison.OrdinalIgnoreCase))
            {
                _draft.ThisStoreId = _draft.Stores[0].Id;
            }

            RebuildStoreLists(_draft.ThisStoreId);
            _storesList.SelectedIndex = Math.Min(index, _draft.Stores.Count - 1);
            FillQueue(0);
            UpdateStatus();
        }

        private void AddSellersFromInput()
        {
            var store = SelectedStore;
            if (store == null)
            {
                SetStatus("Сначала выберите точку.", true);
                return;
            }

            string raw = _sellerInput.Text ?? string.Empty;
            var parts = raw.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => p.Length > 0)
                .ToList();
            if (parts.Count == 0)
            {
                SetStatus("Введите фамилию продавца.", true);
                _sellerInput.Focus();
                return;
            }

            var added = new List<string>();
            var skipped = new List<string>();
            foreach (var name in parts)
            {
                if (name.Length > 40)
                {
                    skipped.Add(name);
                    continue;
                }

                if (store.Sellers.Any(s => string.Equals(s, name, StringComparison.OrdinalIgnoreCase)))
                {
                    skipped.Add(name);
                    continue;
                }

                store.Sellers.Add(name);
                added.Add(name);
            }

            if (added.Count > 0)
            {
                _sellerInput.Clear();
                FillQueue(store.Sellers.Count - 1);
            }

            if (skipped.Count > 0)
            {
                SetStatus("Не добавлены (уже есть или слишком длинные): " + string.Join(", ", skipped.ToArray()), true);
            }
            else if (added.Count > 0)
            {
                SetStatus("Добавлено: " + string.Join(", ", added.ToArray()), false);
            }

            _sellerInput.Focus();
            if (_tabs.SelectedTab == _previewTab)
            {
                UpdatePreview();
            }
            UpdateStatus();
        }

        private void RemoveSeller()
        {
            var store = SelectedStore;
            int index = _queueList.SelectedIndex;
            if (store == null || index < 0 || index >= store.Sellers.Count)
            {
                return;
            }

            store.Sellers.RemoveAt(index);
            FillQueue(Math.Min(index, store.Sellers.Count - 1));
            SetStatus("Продавец удалён.", false);
            if (_tabs.SelectedTab == _previewTab)
            {
                UpdatePreview();
            }
            UpdateStatus();
        }

        private void RenameSeller()
        {
            var store = SelectedStore;
            int index = _queueList.SelectedIndex;
            if (store == null || index < 0 || index >= store.Sellers.Count)
            {
                return;
            }

            string oldName = store.Sellers[index];
            string newName = InputDialog.Ask(this, "Переименовать продавца",
                "Новое имя. Оно изменится во всех точках, где встречается:", oldName, 40);
            if (newName == null || newName == oldName)
            {
                return;
            }

            foreach (var item in _draft.Stores)
            {
                if (item.Sellers != null && item.Sellers.Any(s =>
                    string.Equals(s, newName, StringComparison.OrdinalIgnoreCase)))
                {
                    SetStatus("Продавец «" + newName + "» уже есть в точке «" + item.Name + "».", true);
                    return;
                }
            }

            foreach (var item in _draft.Stores)
            {
                if (item.Sellers == null)
                {
                    continue;
                }

                for (int i = 0; i < item.Sellers.Count; i++)
                {
                    if (string.Equals(item.Sellers[i], oldName, StringComparison.OrdinalIgnoreCase))
                    {
                        item.Sellers[i] = newName;
                    }
                }
            }

            FillQueue(index);
            SetStatus("Продавец переименован во всех точках.", false);
            if (_tabs.SelectedTab == _previewTab)
            {
                UpdatePreview();
            }
            UpdateStatus();
        }

        private void MoveSeller(int direction)
        {
            var store = SelectedStore;
            int index = _queueList.SelectedIndex;
            if (store == null || index < 0)
            {
                return;
            }

            int target = index + direction;
            if (target < 0 || target >= store.Sellers.Count)
            {
                return;
            }

            string name = store.Sellers[index];
            store.Sellers[index] = store.Sellers[target];
            store.Sellers[target] = name;
            FillQueue(target);
            if (_tabs.SelectedTab == _previewTab)
            {
                UpdatePreview();
            }
            UpdateStatus();
        }

        private void UpdatePreview()
        {
            if (_preview == null)
            {
                return;
            }

            var snapshot = CollectSettings();
            var palette = ThemeManager.GetPalette(snapshot.Window.Theme);
            int scale = Math.Max(96, DeviceDpi);
            int dateWidth = (int)Math.Round(112.0 * scale / 96.0);
            int minStoreWidth = (int)Math.Round(130.0 * scale / 96.0);
            var today = DateTime.Today;
            const int days = 14;

            _preview.SuspendLayout();
            try
            {
                _preview.Rows.Clear();
                _preview.Columns.Clear();
                _preview.BackgroundColor = palette.Surface;
                _preview.GridColor = palette.GridLine;
                _preview.DefaultCellStyle.BackColor = palette.Surface;
                _preview.ColumnHeadersDefaultCellStyle.BackColor = palette.GridHeader;
                _preview.ColumnHeadersDefaultCellStyle.ForeColor = palette.Muted;
                _preview.ColumnHeadersDefaultCellStyle.SelectionBackColor = palette.GridHeader;
                _preview.ColumnHeadersDefaultCellStyle.SelectionForeColor = palette.Text;
                _preview.DefaultCellStyle.SelectionBackColor = palette.Surface;
                _preview.DefaultCellStyle.SelectionForeColor = palette.Text;
                _preview.ColumnHeadersDefaultCellStyle.Font = _gridHeaderFont;

                var dateColumn = new DataGridViewTextBoxColumn
                {
                    Name = "date",
                    HeaderText = "Дата",
                    Width = dateWidth,
                    ReadOnly = true,
                    SortMode = DataGridViewColumnSortMode.NotSortable,
                    Frozen = true,
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.None
                };
                dateColumn.HeaderCell.Style.BackColor = palette.GridHeader;
                dateColumn.HeaderCell.Style.ForeColor = palette.Muted;
                dateColumn.HeaderCell.Style.SelectionBackColor = palette.GridHeader;
                dateColumn.HeaderCell.Style.SelectionForeColor = palette.Muted;
                dateColumn.HeaderCell.Style.Font = _gridBoldFont;
                dateColumn.DefaultCellStyle.BackColor = palette.GridHeader;
                dateColumn.DefaultCellStyle.ForeColor = palette.Muted;
                dateColumn.DefaultCellStyle.Font = _gridBoldFont;
                _preview.Columns.Add(dateColumn);

                foreach (var store in snapshot.Stores)
                {
                    var column = new DataGridViewTextBoxColumn
                    {
                        Name = "store_" + store.Id,
                        HeaderText = store.Name,
                        ReadOnly = true,
                        SortMode = DataGridViewColumnSortMode.NotSortable,
                        AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                        MinimumWidth = minStoreWidth,
                        FillWeight = 1
                    };
                    column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    column.HeaderCell.Style.Font = _gridBoldFont;
                    column.HeaderCell.Style.BackColor = palette.GridHeader;
                    column.HeaderCell.Style.ForeColor = palette.Text;
                    column.HeaderCell.Style.SelectionBackColor = palette.GridHeader;
                    column.HeaderCell.Style.SelectionForeColor = palette.Text;
                    _preview.Columns.Add(column);
                }

                for (int day = 0; day < days; day++)
                {
                    var date = today.AddDays(day);
                    int rowIndex = _preview.Rows.Add();
                    var row = _preview.Rows[rowIndex];
                    bool isToday = day == 0;
                    int block = ScheduleEngine.BlockIndex(snapshot, date);
                    Color rowBack = (block & 1) != 0 ? palette.BlockAlt : palette.Surface;

                    var dateCell = row.Cells[0];
                    dateCell.Value = date.ToString("dd.MM") + " · " + RussianDate.WeekdayShort(date.DayOfWeek);
                    dateCell.Style.BackColor = isToday
                        ? Blend(palette.TodayCell, palette.Surface, 0.25)
                        : palette.GridHeader;
                    dateCell.Style.ForeColor = isToday ? palette.Text : palette.Muted;
                    dateCell.Style.SelectionBackColor = dateCell.Style.BackColor;
                    dateCell.Style.SelectionForeColor = dateCell.Style.ForeColor;

                    for (int i = 0; i < snapshot.Stores.Count; i++)
                    {
                        var store = snapshot.Stores[i];
                        var shift = ScheduleEngine.ShiftFor(snapshot, store, date);
                        var cell = row.Cells[i + 1];
                        cell.Value = shift.HasSeller ? shift.Seller : "—";
                        cell.Style.ForeColor = shift.HasSeller ? palette.Text : palette.Caption;
                        cell.Style.BackColor = isToday ? palette.TodayCell : rowBack;
                        cell.Style.SelectionBackColor = cell.Style.BackColor;
                        cell.Style.SelectionForeColor = cell.Style.ForeColor;
                    }
                }

                _preview.ClearSelection();
                _preview.CurrentCell = null;
            }
            finally
            {
                _preview.ResumeLayout();
            }

            var workload = ScheduleEngine.Workload(snapshot, DateTime.Today, 14);
            if (workload.Count == 0)
            {
                _previewSummary.Text = "Добавьте точки и продавцов, чтобы увидеть график.";
            }
            else
            {
                var parts = workload
                    .OrderByDescending(pair => pair.Value)
                    .ThenBy(pair => pair.Key, StringComparer.CurrentCulture)
                    .Select(pair => pair.Key + " — " + pair.Value)
                    .ToList();
                _previewSummary.Text = "За 14 дней (по всем точкам): " + string.Join(", ", parts.ToArray()) +
                                       ". Один продавец может работать в нескольких точках.";
            }

            _previewSummary.MaximumSize = new Size(Math.Max(300, _preview.ClientSize.Width), 0);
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

        private AppSettings CollectSettings()
        {
            var settings = _draft.Clone();
            settings.BlockDays = (int)_blockDays.Value;
            settings.CycleStart = _cycleStart.Value.Date;

            int thisIndex = _thisStore.SelectedIndex;
            if (thisIndex >= 0 && thisIndex < settings.Stores.Count)
            {
                settings.ThisStoreId = settings.Stores[thisIndex].Id;
            }

            settings.Window.Compact = _compact.Checked;
            settings.Window.TopMost = _topMost.Checked;
            settings.Window.Theme = _theme.SelectedIndex == 1 ? "light" : _theme.SelectedIndex == 2 ? "dark" : "system";
            return settings;
        }

        private void UpdateStatus()
        {
            if (_status == null)
            {
                return;
            }

            var settings = CollectSettings();
            var store = settings.ThisStore;
            if (store == null)
            {
                SetStatus("Добавьте точку и продавцов.", false);
                return;
            }

            var shift = ScheduleEngine.ShiftFor(settings, store, DateTime.Today);
            if (shift.HasSeller)
            {
                SetStatus("Сейчас: " + store.Name + " — " + shift.Seller + " (" +
                          RussianDate.FormatRange(shift.Start, shift.End) + ")", false);
            }
            else
            {
                SetStatus("В точке «" + store.Name + "» нет продавцов.", true);
            }
        }

        private void SetStatus(string text, bool error)
        {
            if (_status == null)
            {
                return;
            }

            _status.Text = text;
            _status.ForeColor = error ? ErrorColor : MutedColor;
        }

        private void SaveAndClose()
        {
            var settings = CollectSettings();
            settings.Normalize();
            var validation = SettingsValidator.Validate(settings);
            if (!validation.IsValid)
            {
                MessageBox.Show(this,
                    string.Join(Environment.NewLine, validation.Errors.ToArray()),
                    "Проверьте настройки", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _tabs.SelectedTab = _scheduleTab;
                return;
            }

            string error;
            if (!_store.Save(settings, out error))
            {
                MessageBox.Show(this, "Не удалось сохранить настройки:" + Environment.NewLine + error,
                    "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            AutoStartEnabled = _autoStart.Checked;
            Result = settings;

            var handler = SettingsSaved;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }

            Close();
        }

        private void ExportSettings()
        {
            var settings = CollectSettings();
            settings.Normalize();
            var validation = SettingsValidator.Validate(settings);
            if (!validation.IsValid)
            {
                MessageBox.Show(this,
                    string.Join(Environment.NewLine, validation.Errors.ToArray()),
                    "Сначала исправьте настройки", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (var dialog = new SaveFileDialog
            {
                Title = "Сохранить настройки",
                Filter = "Настройки «Смены» (*.xml)|*.xml|Все файлы (*.*)|*.*",
                FileName = "smeny-settings.xml",
                AddExtension = true,
                DefaultExt = "xml"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                string error;
                if (_store.Export(settings, dialog.FileName, out error))
                {
                    SetStatus("Настройки сохранены в файл: " + dialog.FileName, false);
                }
                else
                {
                    MessageBox.Show(this, "Не удалось сохранить файл:" + Environment.NewLine + error,
                        "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void ImportSettings()
        {
            using (var dialog = new OpenFileDialog
            {
                Title = "Загрузить настройки",
                Filter = "Настройки «Смены» (*.xml)|*.xml|Все файлы (*.*)|*.*",
                CheckFileExists = true
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                string error;
                var imported = _store.Import(dialog.FileName, out error);
                if (imported == null)
                {
                    MessageBox.Show(this, "Не удалось загрузить настройки:" + Environment.NewLine + error,
                        "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                _draft = imported;
                PopulateFromDraft();
                UpdatePreview();
                SetStatus("Настройки загружены. Проверьте точку, на которой стоит этот компьютер.", false);
            }
        }

        private void OpenSettingsFolder()
        {
            try
            {
                Directory.CreateDirectory(AppPaths.DataDirectory);
                Process.Start("explorer.exe", "\"" + AppPaths.DataDirectory + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Не удалось открыть папку:" + Environment.NewLine + ex.Message,
                    "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static TableLayoutPanel BuildField(string label, Control control)
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0, 0, 14, 0)
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.Controls.Add(new Label
            {
                Text = label,
                AutoSize = true,
                ForeColor = MutedColor,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 0, 0, 4)
            }, 0, 0);
            control.Dock = DockStyle.Top;
            control.Margin = new Padding(0);
            panel.Controls.Add(control, 0, 1);
            return panel;
        }

        private static FlowLayoutPanel MakeButtonRow(params Button[] buttons)
        {
            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Padding(0, 8, 0, 0)
            };
            panel.Controls.AddRange(buttons);
            return panel;
        }

        private static Button MakeButton(string text, EventHandler onClick)
        {
            var button = new Button
            {
                Text = text,
                AutoSize = true,
                MinimumSize = new Size(88, 28),
                Margin = new Padding(0, 0, 6, 4)
            };
            button.Click += onClick;
            return button;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _gridFont.Dispose();
                _gridBoldFont.Dispose();
                _gridHeaderFont.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
