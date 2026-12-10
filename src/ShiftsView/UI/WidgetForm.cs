using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using ShiftsView.Infrastructure;
using ShiftsView.Model;

namespace ShiftsView.UI
{
    /// <summary>
    /// Маленькое окно-виджет, которое висит на панели задач и показывает,
    /// под каким продавцом открывать смену сегодня.
    /// </summary>
    public sealed class WidgetForm : Form
    {
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        private AppSettings _settings;
        private Palette _palette;
        private DaySchedule _day;
        private StoreShift _shift;
        private DateTime _lastDate = DateTime.MinValue;

        private readonly Timer _refreshTimer = new Timer();
        private readonly Timer _topMostTimer = new Timer();
        private IntPtr _foregroundHook;
        private NativeMethods.WinEventDelegate _foregroundHookDelegate;

        private readonly Font _badgeFont = new Font("Segoe UI", 11.5f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _storeFont = new Font("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _dateFont = new Font("Segoe UI", 8f, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font _captionFont = new Font("Segoe UI", 7.5f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _nameFont = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _nextFont = new Font("Segoe UI", 7.5f, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font _shortStoreFont = new Font("Segoe UI", 8.5f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _shortDateFont = new Font("Segoe UI", 7.5f, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font _shortNameFont = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _shortNextFont = new Font("Segoe UI", 7f, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font _errorFont = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);

        private bool _dragging;
        private bool _moved;
        private Point _cursorStart;
        private Point _formStart;
        private bool _hover;
        private int _dpi = 96;
        private bool _shortLayout;

        public WidgetForm(AppSettings settings)
        {
            _settings = settings ?? AppSettings.CreateDefault();
            _palette = ThemeManager.GetPalette(_settings.Window.Theme);

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = _settings.Window.TopMost;
            MinimizeBox = false;
            MaximizeBox = false;
            ControlBox = false;
            Text = "Смены";
            AccessibleName = "Смены — под кем открывать смену";
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = _palette.Surface;

            _refreshTimer.Interval = 30000;
            _refreshTimer.Tick += RefreshTimerOnTick;

            _topMostTimer.Interval = 200;
            _topMostTimer.Tick += TopMostTimerOnTick;
        }

        public event EventHandler ShowSettingsRequested;

        public event EventHandler ShowScheduleRequested;

        public event EventHandler PositionChanged;

        public event EventHandler ScheduleChanged;

        public bool AllowClose { get; set; }

        public StoreShift CurrentShift
        {
            get { return _shift; }
        }

        public DaySchedule CurrentDay
        {
            get { return _day; }
        }

        public AppSettings Settings
        {
            get { return _settings; }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= WS_EX_TOOLWINDOW;
                return parameters;
            }
        }

        public void ApplySettings(AppSettings settings)
        {
            if (settings == null)
            {
                return;
            }

            _settings = settings;
            _palette = ThemeManager.GetPalette(settings.Window.Theme);
            TopMost = settings.Window.TopMost;
            BackColor = _palette.Surface;

            RefreshSchedule();
            Relayout();
            Invalidate();

            if (TopMost && IsHandleCreated)
            {
                NativeMethods.KeepOnTop(Handle);
            }
        }

        public void RefreshSchedule()
        {
            _lastDate = DateTime.Today;
            _day = ScheduleEngine.ForDay(_settings, DateTime.Today);
            _shift = _day.ForStore(_settings.ThisStoreId) ?? _day.Shifts.FirstOrDefault();
            Invalidate();

            var handler = ScheduleChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        public void CloseForExit()
        {
            AllowClose = true;
            Close();
        }

        public void Relayout()
        {
            if (!IsHandleCreated || IsDisposed)
            {
                return;
            }

            _dpi = DeviceDpi;
            var bounds = ComputeBounds();
            SetBoundsSafely(bounds);
            Invalidate();
        }

        private Rectangle ComputeBounds()
        {
            bool compact = _settings.Window.Compact;
            int width = Scale(compact ? 272 : 448);
            int height = Scale(46);

            var window = _settings.Window;
            if (window.CustomPosition)
            {
                _shortLayout = !compact && ContentHeight(false) > height;
                return ClampToVirtualScreen(new Rectangle(window.X, window.Y, width, height));
            }

            var taskbar = NativeMethods.GetTaskbar();
            if (taskbar.IsVisible && taskbar.IsHorizontal && !TopMost)
            {
                // Без режима «поверх всех» окно ставим над панелью задач.
                _shortLayout = true;
                height = Scale(38);

                int y = taskbar.Edge == TaskbarEdge.Bottom
                    ? taskbar.Bounds.Top - height - Scale(5)
                    : taskbar.Bounds.Bottom + Scale(5);
                int x = taskbar.Bounds.Right - width - Scale(12);
                return ClampToVirtualScreen(new Rectangle(x, y, width, height));
            }

            if (taskbar.IsVisible && taskbar.IsHorizontal)
            {
                int taskbarHeight = taskbar.Bounds.Height;
                height = Math.Max(Scale(30), taskbarHeight - Scale(2));
                _shortLayout = height < Scale(46) || (!compact && ContentHeight(false) > height);

                int y = taskbar.Edge == TaskbarEdge.Bottom
                    ? taskbar.Bounds.Bottom - height - Scale(1)
                    : taskbar.Bounds.Top + Scale(1);

                int rightEdge = taskbar.TrayBounds.HasValue
                    ? taskbar.TrayBounds.Value.Left
                    : taskbar.Bounds.Right - Scale(215);

                int x = rightEdge - width - Scale(7);
                x = Math.Max(taskbar.Bounds.Left + Scale(4), x);
                x = Math.Min(x, taskbar.Bounds.Right - width - Scale(4));

                return new Rectangle(x, y, width, height);
            }

            _shortLayout = !compact && ContentHeight(false) > height;

            var work = Screen.PrimaryScreen.WorkingArea;
            return new Rectangle(
                work.Right - width - Scale(12),
                work.Bottom - height - Scale(12),
                width,
                height);
        }

        /// <summary>
        /// Высота, которая реально нужна тексту в полном или компактном варианте.
        /// Используется только для выбора варианта: сам виджет никогда не становится
        /// выше панели задач.
        /// </summary>
        private int ContentHeight(bool shortLayout)
        {
            int padding = Scale(4);
            Font storeFont = shortLayout ? _shortStoreFont : _storeFont;
            Font dateFont = shortLayout ? _shortDateFont : _dateFont;
            Font nameFont = shortLayout ? _shortNameFont : _nameFont;
            Font nextFont = shortLayout ? _shortNextFont : _nextFont;

            int storeH = TextHeight(storeFont, shortLayout ? 10 : 14);
            int dateH = TextHeight(dateFont, shortLayout ? 9 : 13);
            int nameH = TextHeight(nameFont, shortLayout ? 16 : 21);
            int nextH = TextHeight(nextFont, shortLayout ? 9 : 14);

            int storeTop = Scale(shortLayout ? 1 : 6);
            int dateTop = storeTop + storeH + Scale(shortLayout ? 1 : 2);
            int leftBottom = Math.Max(storeTop + storeH, dateTop + dateH);

            int rightBottom;
            if (shortLayout)
            {
                int nameTop = 0;
                int nextTop = nameTop + nameH;
                rightBottom = Math.Max(nameTop + nameH, nextTop + nextH);
            }
            else
            {
                int captionH = TextHeight(_captionFont, 12);
                int nameTop = Math.Max(0, captionH - Scale(3));
                int nextTop = nameTop + nameH - Scale(2);
                rightBottom = Math.Max(captionH, Math.Max(nameTop + nameH, nextTop + nextH));
            }

            return Math.Max(leftBottom, rightBottom) + padding;
        }

        private int TextHeight(Font font, int designHeight)
        {
            return Math.Max(Scale(designHeight), (int)Math.Ceiling(font.Height * 0.84f));
        }

        private static Rectangle ClampToVirtualScreen(Rectangle bounds)
        {
            var screen = SystemInformation.VirtualScreen;
            int minX = screen.Left;
            int maxX = Math.Max(minX, screen.Right - bounds.Width);
            int minY = screen.Top;
            int maxY = Math.Max(minY, screen.Bottom - bounds.Height);

            int x = Math.Max(minX, Math.Min(maxX, bounds.X));
            int y = Math.Max(minY, Math.Min(maxY, bounds.Y));
            return new Rectangle(x, y, bounds.Width, bounds.Height);
        }

        private void SetBoundsSafely(Rectangle bounds)
        {
            if (Bounds == bounds)
            {
                return;
            }

            // Небольшие отличия на дробном DPI не должны дёргать окно.
            if (Math.Abs(Left - bounds.X) <= 1 && Math.Abs(Top - bounds.Y) <= 1 &&
                Math.Abs(Width - bounds.Width) <= 1 && Math.Abs(Height - bounds.Height) <= 1)
            {
                return;
            }

            Bounds = bounds;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            _dpi = DeviceDpi;
            RefreshSchedule();
            Relayout();
            _refreshTimer.Start();
            _topMostTimer.Start();

            _foregroundHookDelegate = ForegroundChanged;
            _foregroundHook = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero,
                _foregroundHookDelegate,
                0,
                0,
                NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS);
            if (_foregroundHook == IntPtr.Zero)
            {
                Logger.Info("Не удалось установить перехват смены активного окна.");
            }

            Logger.Info("Виджет запущен: " + DescribeShift());
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!AllowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }

            _refreshTimer.Stop();
            _topMostTimer.Stop();
            UnhookForeground();
            base.OnFormClosing(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Фон рисуется целиком в OnPaint, чтобы не было мерцания.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var palette = _palette;
            Color surface = _hover && _shift != null && _shift.HasSeller
                ? palette.SurfaceHover
                : palette.Surface;

            using (var background = new SolidBrush(surface))
            {
                graphics.FillRectangle(background, ClientRectangle);
            }

            using (var border = new Pen(palette.Border))
            {
                graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            }

            var store = _settings.ThisStore;
            var shift = _shift;
            if (shift == null || !shift.HasSeller)
            {
                DrawError(graphics, store);
                return;
            }

            int accentIndex = ThemeManager.StoreIndex(_settings, store);
            Color accent = ThemeManager.AccentFor(accentIndex);
            string badge = ThemeManager.BadgeText(store);

            int badgeSize = Scale(30);
            var badgeRect = new Rectangle(Scale(8), (Height - badgeSize) / 2, badgeSize, badgeSize);
            using (var path = RoundedRect(badgeRect, Scale(7)))
            using (var badgeBrush = new SolidBrush(accent))
            {
                graphics.FillPath(badgeBrush, path);
            }

            var badgeFlags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                             TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(graphics, badge, _badgeFont, badgeRect, palette.AccentText, badgeFlags);

            int textLeft = badgeRect.Right + Scale(9);
            int rightEdge = Width - Scale(8);

            if (_settings.Window.Compact)
            {
                DrawCompact(graphics, palette, shift, textLeft, rightEdge);
            }
            else
            {
                DrawFull(graphics, palette, shift, textLeft, rightEdge);
            }
        }

        private void DrawFull(Graphics graphics, Palette palette, StoreShift shift, int textLeft, int rightEdge)
        {
            bool shortLayout = _shortLayout;
            int leftWidth = Scale(142);

            Font storeFont = shortLayout ? _shortStoreFont : _storeFont;
            Font dateFont = shortLayout ? _shortDateFont : _dateFont;
            Font nameFont = shortLayout ? _shortNameFont : _nameFont;
            Font nextFont = shortLayout ? _shortNextFont : _nextFont;

            int storeH = TextHeight(storeFont, shortLayout ? 10 : 14);
            int dateH = TextHeight(dateFont, shortLayout ? 9 : 13);
            int nameH = TextHeight(nameFont, shortLayout ? 16 : 21);
            int nextH = TextHeight(nextFont, shortLayout ? 9 : 14);

            int storeTop = Scale(shortLayout ? 1 : 6);
            int dateTop = storeTop + storeH + Scale(shortLayout ? 1 : 2);
            int nameTop = shortLayout ? 0 : Math.Max(0, TextHeight(_captionFont, 12) - Scale(3));
            int nextTop = nameTop + nameH - (shortLayout ? 0 : Scale(2));

            if (shortLayout)
            {
                int bottom = Math.Max(storeTop + storeH,
                    Math.Max(dateTop + dateH, nextTop + nextH));
                int offset = Math.Max(0, (Height - bottom) / 2);
                storeTop += offset;
                dateTop += offset;
                nameTop += offset;
                nextTop += offset;
            }

            var storeRect = new Rectangle(textLeft, storeTop, leftWidth, storeH);
            var dateRect = new Rectangle(textLeft, dateTop, leftWidth, dateH);

            int captionH = TextHeight(_captionFont, 12);
            int captionLeft = textLeft + leftWidth + Scale(10);
            var captionRect = new Rectangle(captionLeft, 0,
                rightEdge - captionLeft, captionH);
            var nameRect = new Rectangle(captionLeft, nameTop, captionRect.Width, nameH);
            var nextRect = new Rectangle(captionLeft, nextTop, captionRect.Width, nextH);

            var storeFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                             TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(graphics, shift.StoreName, storeFont, storeRect, palette.Text, storeFlags);
            TextRenderer.DrawText(graphics, RussianDate.FormatRange(shift.Start, shift.End), dateFont,
                dateRect, palette.Muted, storeFlags);

            var captionFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                               TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            if (!shortLayout)
            {
                TextRenderer.DrawText(graphics, "открывать смену под", _captionFont, captionRect,
                    palette.Muted, captionFlags);
            }

            var nameFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                            TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(graphics, shift.Seller, nameFont, nameRect, palette.Text, nameFlags);

            TextRenderer.DrawText(graphics, BuildNextText(shift), nextFont, nextRect,
                palette.Muted, storeFlags);
        }

        private void DrawCompact(Graphics graphics, Palette palette, StoreShift shift, int textLeft, int rightEdge)
        {
            bool shortLayout = Height < Scale(44);
            int width = rightEdge - textLeft;
            var nameRect = new Rectangle(textLeft, Scale(shortLayout ? 1 : 5), width, Scale(25));
            var infoRect = new Rectangle(textLeft, Scale(shortLayout ? 21 : 28), width, Scale(15));

            var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                        TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(graphics, shift.Seller, _nameFont, nameRect, palette.Text, flags);
            TextRenderer.DrawText(graphics,
                shift.StoreName + " · до " + RussianDate.FormatShort(shift.NextStart, DateTime.Today),
                _nextFont, infoRect, palette.Muted, flags);
        }

        private void DrawError(Graphics graphics, StoreSettings store)
        {
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            var titleRect = new Rectangle(Scale(12), Scale(6), Width - Scale(24), Scale(17));
            var hintRect = new Rectangle(Scale(12), Scale(24), Width - Scale(24), Scale(15));
            string title = store == null ? "Нет настроек" : "Нет продавца в точке «" + store.Name + "»";
            TextRenderer.DrawText(graphics, title, _errorFont, titleRect, ColorTranslator.FromHtml("#B91C1C"), flags);
            TextRenderer.DrawText(graphics, "Правый щелчок — меню и настройки", _dateFont,
                hintRect, _palette.Muted, flags);
        }

        private string BuildNextText(StoreShift shift)
        {
            if (!shift.HasSeller)
            {
                return string.Empty;
            }

            if (string.IsNullOrEmpty(shift.NextSeller) ||
                string.Equals(shift.NextSeller, shift.Seller, StringComparison.OrdinalIgnoreCase))
            {
                return "далее: без изменений";
            }

            return "далее: " + shift.NextSeller + " · " + RussianDate.FormatShort(shift.NextStart, DateTime.Today);
        }

        private string DescribeShift()
        {
            if (_shift == null)
            {
                return "нет данных";
            }

            return _shift.StoreName + ", " + RussianDate.FormatRange(_shift.Start, _shift.End) + ": " +
                   (_shift.HasSeller ? _shift.Seller : "нет продавца");
        }

        private void RefreshTimerOnTick(object sender, EventArgs e)
        {
            if (DateTime.Today != _lastDate)
            {
                RefreshSchedule();
                Relayout();
                return;
            }

            if (!_settings.Window.CustomPosition)
            {
                Relayout();
            }
        }

        private void TopMostTimerOnTick(object sender, EventArgs e)
        {
            if (!TopMost || !Visible || IsDisposed || !IsHandleCreated)
            {
                return;
            }

            if (ContextMenuStrip != null && ContextMenuStrip.Visible)
            {
                return;
            }

            KeepAboveTaskbar();
        }

        private void ForegroundChanged(
            IntPtr hook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint thread,
            uint time)
        {
            if (IsDisposed || !IsHandleCreated || hwnd == Handle)
            {
                return;
            }

            if (InvokeRequired)
            {
                BeginInvokeSafe(KeepAboveTaskbar);
                return;
            }

            KeepAboveTaskbar();
        }

        private void KeepAboveTaskbar()
        {
            if (!TopMost || !Visible || IsDisposed || !IsHandleCreated)
            {
                return;
            }

            var center = new Point(Left + Width / 2, Top + Height / 2);
            if (NativeMethods.WindowFromPoint(center) != Handle)
            {
                NativeMethods.KeepOnTop(Handle);
            }
        }

        private void UnhookForeground()
        {
            if (_foregroundHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_foregroundHook);
                _foregroundHook = IntPtr.Zero;
            }

            _foregroundHookDelegate = null;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _moved = false;
                _cursorStart = Cursor.Position;
                _formStart = Location;
                Capture = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging)
            {
                return;
            }

            var position = Cursor.Position;
            int dx = position.X - _cursorStart.X;
            int dy = position.Y - _cursorStart.Y;
            if (!_moved && (Math.Abs(dx) > 5 || Math.Abs(dy) > 5))
            {
                _moved = true;
            }

            if (_moved)
            {
                Location = new Point(_formStart.X + dx, _formStart.Y + dy);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_dragging)
            {
                return;
            }

            _dragging = false;
            Capture = false;
            if (!_moved)
            {
                var scheduleHandler = ShowScheduleRequested;
                if (scheduleHandler != null)
                {
                    scheduleHandler(this, EventArgs.Empty);
                }
                return;
            }

            _settings.Window.CustomPosition = true;
            _settings.Window.X = Left;
            _settings.Window.Y = Top;

            // Если панель задач ушла в системную Z-полосу, не даём утащить
            // виджет под неё.
            Relayout();
            _settings.Window.X = Left;
            _settings.Window.Y = Top;

            var handler = PositionChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            // Левый щелчок открывает график, правый — меню. Двойной щелчок
            // не должен открывать настройки.
            base.OnMouseDoubleClick(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            Invalidate();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.TaskbarCreatedMessage)
            {
                BeginInvokeSafe(() =>
                {
                    Relayout();
                    if (TopMost)
                    {
                        NativeMethods.KeepOnTop(Handle);
                    }
                });
            }
            else if (m.Msg == NativeMethods.ShowSettingsMessage)
            {
                BeginInvokeSafe(() =>
                {
                    var handler = ShowSettingsRequested;
                    if (handler != null)
                    {
                        handler(this, EventArgs.Empty);
                    }
                });
            }
            else if (m.Msg == NativeMethods.WM_DISPLAYCHANGE)
            {
                BeginInvokeSafe(Relayout);
            }
            else if (m.Msg == NativeMethods.WM_DPICHANGED)
            {
                BeginInvokeSafe(() =>
                {
                    _dpi = DeviceDpi;
                    Relayout();
                    Invalidate();
                });
            }
            else if (m.Msg == NativeMethods.WM_SETTINGCHANGE)
            {
                _palette = ThemeManager.GetPalette(_settings.Window.Theme);
                BackColor = _palette.Surface;
                Invalidate();
            }

            base.WndProc(ref m);
        }

        private void BeginInvokeSafe(Action action)
        {
            if (!IsHandleCreated || IsDisposed)
            {
                return;
            }

            try
            {
                BeginInvoke(action);
            }
            catch (Exception)
            {
            }
        }

        private int Scale(int pixels)
        {
            return (int)Math.Round(pixels * _dpi / 96.0);
        }

        private static GraphicsPath RoundedRect(Rectangle rectangle, int radius)
        {
            var path = new GraphicsPath();
            int diameter = Math.Max(1, radius * 2);
            var arc = new Rectangle(rectangle.Location, new Size(diameter, diameter));

            path.AddArc(arc, 180, 90);
            arc.X = rectangle.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = rectangle.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = rectangle.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                UnhookForeground();
                _refreshTimer.Dispose();
                _topMostTimer.Dispose();
                _badgeFont.Dispose();
                _storeFont.Dispose();
                _dateFont.Dispose();
                _captionFont.Dispose();
                _nameFont.Dispose();
                _nextFont.Dispose();
                _shortStoreFont.Dispose();
                _shortDateFont.Dispose();
                _shortNameFont.Dispose();
                _shortNextFont.Dispose();
                _errorFont.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
