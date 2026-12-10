using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ShiftsView.Infrastructure;
using ShiftsView.Model;
using ShiftsView.UI;

namespace ShiftsView
{
    /// <summary>Связывает виджет, значок в трее, настройки и сохранение позиции.</summary>
    public sealed class AppController : IDisposable
    {
        private readonly SettingsStore _store;
        private AppSettings _settings;
        private readonly WidgetForm _widget;
        private readonly NotifyIcon _tray;
        private readonly ContextMenuStrip _menu;
        private SettingsForm _settingsForm;
        private bool _exiting;

        public AppController(SettingsStore store, AppSettings settings)
        {
            _store = store;
            _settings = settings ?? AppSettings.CreateDefault();

            _widget = new WidgetForm(_settings);
            _widget.ShowSettingsRequested += (sender, args) => ShowSettings();
            _widget.PositionChanged += WidgetOnPositionChanged;
            _widget.ScheduleChanged += (sender, args) => UpdateTrayText();

            _menu = BuildMenu();
            _widget.ContextMenuStrip = _menu;

            _tray = new NotifyIcon
            {
                Icon = AppIcon.Value ?? SystemIcons.Application,
                Visible = true,
                Text = "Смены",
                ContextMenuStrip = _menu
            };
            _tray.DoubleClick += (sender, args) => ShowSettings();
        }

        public WidgetForm Widget
        {
            get { return _widget; }
        }

        public void Run(bool openSettings)
        {
            if (openSettings)
            {
                EventHandler handler = null;
                handler = (sender, args) =>
                {
                    _widget.Shown -= handler;
                    _widget.BeginInvoke(new Action(ShowSettings));
                };
                _widget.Shown += handler;
            }

            Application.Run(_widget);
        }

        private ContextMenuStrip BuildMenu()
        {
            var menu = new ContextMenuStrip();
            var settingsItem = new ToolStripMenuItem("Открыть настройки…");
            settingsItem.Font = new Font(menu.Font, FontStyle.Bold);
            settingsItem.Click += (sender, args) => ShowSettings();
            menu.Items.Add(settingsItem);

            menu.Items.Add(new ToolStripMenuItem("Обновить", null, (sender, args) => RefreshNow()));
            menu.Items.Add(new ToolStripSeparator());

            var thisStoreItem = new ToolStripMenuItem("Точка этого компьютера");
            menu.Items.Add(thisStoreItem);

            var storesItem = new ToolStripMenuItem("Все точки сегодня");
            menu.Items.Add(storesItem);

            menu.Items.Add(new ToolStripSeparator());
            var visibilityItem = new ToolStripMenuItem("Скрыть окно", null, (sender, args) => ToggleWidget());
            menu.Items.Add(visibilityItem);

            var autoStartItem = new ToolStripMenuItem("Запускать при входе в Windows");
            autoStartItem.Click += (sender, args) => ToggleAutoStart(autoStartItem);
            menu.Items.Add(autoStartItem);

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Выход", null, (sender, args) => ExitApplication()));

            menu.Opening += (sender, args) =>
            {
                RebuildThisStoreMenu(thisStoreItem);
                RebuildStoresMenu(storesItem);
                autoStartItem.Checked = AutoStart.IsEnabled();
                visibilityItem.Text = _widget.Visible ? "Скрыть окно" : "Показать окно";
            };

            return menu;
        }

        private void RebuildThisStoreMenu(ToolStripMenuItem parent)
        {
            parent.DropDownItems.Clear();
            if (_settings.Stores == null || _settings.Stores.Count == 0)
            {
                parent.DropDownItems.Add(new ToolStripMenuItem("Нет точек") { Enabled = false });
                return;
            }

            foreach (var store in _settings.Stores)
            {
                var item = new ToolStripMenuItem(store.Name)
                {
                    Checked = string.Equals(store.Id, _settings.ThisStoreId, StringComparison.OrdinalIgnoreCase),
                    CheckOnClick = false
                };
                var selected = store;
                item.Click += (sender, args) => SelectThisStore(selected);
                parent.DropDownItems.Add(item);
            }
        }

        private void SelectThisStore(StoreSettings store)
        {
            if (store == null ||
                string.Equals(store.Id, _settings.ThisStoreId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _settings.ThisStoreId = store.Id;
            string error;
            if (!_store.Save(_settings, out error))
            {
                Logger.Error("Не удалось сохранить точку этого компьютера: " + error, null);
                MessageBox.Show("Не удалось сохранить настройки:" + Environment.NewLine + error,
                    "Смены", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            _widget.ApplySettings(_settings);
            UpdateTrayText();
            Logger.Info("Точка этого компьютера: " + store.Name);
        }

        private void RebuildStoresMenu(ToolStripMenuItem parent)
        {
            parent.DropDownItems.Clear();
            var day = _widget.CurrentDay;
            if (day == null || day.Shifts.Count == 0)
            {
                parent.DropDownItems.Add(new ToolStripMenuItem("Нет данных") { Enabled = false });
                return;
            }

            var today = day.Date;
            foreach (var shift in day.Shifts)
            {
                var text = shift.StoreName + " — " +
                           (shift.HasSeller ? shift.Seller : "нет продавца") +
                           "  (" + RussianDate.FormatRange(shift.Start, shift.End) + ")";
                parent.DropDownItems.Add(new ToolStripMenuItem(text) { Enabled = false });
            }

            if (day.Shifts.Count > 0)
            {
                parent.DropDownItems.Add(new ToolStripSeparator());
                parent.DropDownItems.Add(new ToolStripMenuItem("Сегодня " + today.ToString("dd.MM.yyyy")) { Enabled = false });
            }
        }

        private void ShowSettings()
        {
            if (_exiting)
            {
                return;
            }

            if (_settingsForm != null && _settingsForm.IsDisposed)
            {
                _settingsForm = null;
            }

            if (_settingsForm != null)
            {
                if (_settingsForm.WindowState == FormWindowState.Minimized)
                {
                    _settingsForm.WindowState = FormWindowState.Normal;
                }
                if (!_settingsForm.Visible)
                {
                    _settingsForm.Show();
                }
                _settingsForm.Activate();
                _settingsForm.BringToFront();
                return;
            }

            try
            {
                if (!_widget.Visible)
                {
                    _widget.Show();
                    _widget.Relayout();
                }

                var form = new SettingsForm(_settings, _store, AutoStart.IsEnabled());
                form.SettingsSaved += SettingsFormOnSaved;
                form.FormClosed += SettingsFormOnClosed;
                form.Resize += SettingsFormOnResize;
                _settingsForm = form;

                form.Show();
                form.Activate();
                form.BringToFront();
            }
            catch (Exception ex)
            {
                _settingsForm = null;
                Logger.Error("Ошибка в окне настроек.", ex);
                MessageBox.Show("Не удалось открыть настройки:" + Environment.NewLine + ex.Message,
                    "Смены", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SettingsFormOnSaved(object sender, EventArgs e)
        {
            var form = sender as SettingsForm;
            if (form == null || form.Result == null)
            {
                return;
            }

            _settings = form.Result;
            ApplyAutoStart(form.AutoStartEnabled);
            _widget.ApplySettings(_settings);
            UpdateTrayText();
            Logger.Info("Настройки сохранены.");
        }

        private void SettingsFormOnClosed(object sender, EventArgs e)
        {
            var form = sender as SettingsForm;
            if (form != null)
            {
                form.SettingsSaved -= SettingsFormOnSaved;
                form.FormClosed -= SettingsFormOnClosed;
                form.Resize -= SettingsFormOnResize;
            }

            _settingsForm = null;
            if (_widget.Visible && _widget.TopMost && _widget.IsHandleCreated)
            {
                NativeMethods.KeepOnTop(_widget.Handle);
            }
        }

        private void SettingsFormOnResize(object sender, EventArgs e)
        {
            var form = sender as SettingsForm;
            if (form == null || form.WindowState != FormWindowState.Minimized)
            {
                return;
            }

            // Свёрнутое окно настроек не должно прятать виджет за панелью задач.
            if (_widget.Visible && _widget.TopMost && _widget.IsHandleCreated)
            {
                NativeMethods.KeepOnTop(_widget.Handle);
            }
        }

        private void ApplyAutoStart(bool enabled)
        {
            try
            {
                if (AutoStart.IsEnabled() != enabled)
                {
                    AutoStart.SetEnabled(enabled);
                    Logger.Info("Автозапуск: " + (enabled ? "включён" : "выключен"));
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Не удалось изменить автозапуск.", ex);
                MessageBox.Show("Не удалось изменить автозапуск:" + Environment.NewLine + ex.Message,
                    "Смены", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ToggleAutoStart(ToolStripMenuItem item)
        {
            try
            {
                bool enabled = !AutoStart.IsEnabled();
                AutoStart.SetEnabled(enabled);
                item.Checked = enabled;
                Logger.Info("Автозапуск: " + (enabled ? "включён" : "выключен"));
            }
            catch (Exception ex)
            {
                Logger.Error("Не удалось изменить автозапуск.", ex);
                MessageBox.Show("Не удалось изменить автозапуск:" + Environment.NewLine + ex.Message,
                    "Смены", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void WidgetOnPositionChanged(object sender, EventArgs e)
        {
            string error;
            if (!_store.Save(_settings, out error))
            {
                Logger.Error("Не удалось сохранить позицию окна: " + error, null);
            }
        }

        private void UpdateTrayText()
        {
            if (_tray == null)
            {
                return;
            }

            var shift = _widget.CurrentShift;
            string text;
            if (shift == null)
            {
                text = "Смены";
            }
            else
            {
                text = "Смены: " + shift.StoreName + " — " +
                       (shift.HasSeller ? shift.Seller : "нет продавца");
            }

            if (text.Length > 63)
            {
                text = text.Substring(0, 60) + "…";
            }

            _tray.Text = text;
        }

        private void RefreshNow()
        {
            _widget.RefreshSchedule();
            _widget.Relayout();
            UpdateTrayText();
        }

        private void ToggleWidget()
        {
            if (_widget.Visible)
            {
                _widget.Hide();
                return;
            }

            _widget.Show();
            _widget.Relayout();
            if (_widget.TopMost && _widget.IsHandleCreated)
            {
                NativeMethods.KeepOnTop(_widget.Handle);
            }
        }

        private void ExitApplication()
        {
            if (_exiting)
            {
                return;
            }

            _exiting = true;

            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.Close();
            }

            string error;
            _store.Save(_settings, out error);
            Logger.Info("Выход.");
            _widget.CloseForExit();
        }

        public void Dispose()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.SettingsSaved -= SettingsFormOnSaved;
                _settingsForm.FormClosed -= SettingsFormOnClosed;
                _settingsForm.Dispose();
                _settingsForm = null;
            }

            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
            }

            if (_menu != null)
            {
                _menu.Dispose();
            }

            if (_widget != null)
            {
                _widget.Dispose();
            }
        }
    }
}
