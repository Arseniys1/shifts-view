using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ShiftsView.Infrastructure
{
    public enum TaskbarEdge
    {
        None,
        Bottom,
        Top,
        Left,
        Right
    }

    public sealed class TaskbarInfo
    {
        public Rectangle Bounds { get; set; }

        public Rectangle? TrayBounds { get; set; }

        public Rectangle ScreenBounds { get; set; }

        public TaskbarEdge Edge { get; set; }

        public bool IsVisible { get; set; }

        public bool IsHorizontal
        {
            get { return Edge == TaskbarEdge.Bottom || Edge == TaskbarEdge.Top; }
        }
    }

    internal static class NativeMethods
    {
        public const int WM_SETTINGCHANGE = 0x001A;
        public const int WM_DISPLAYCHANGE = 0x007E;
        public const int WM_DPICHANGED = 0x02E0;

        public const int SWP_NOSIZE = 0x0001;
        public const int SWP_NOMOVE = 0x0002;
        public const int SWP_NOACTIVATE = 0x0010;
        public const int SWP_SHOWWINDOW = 0x0040;

        private static readonly IntPtr HwndTopMost = new IntPtr(-1);

        public static readonly int ShowSettingsMessage =
            RegisterWindowMessage("ShiftsView.ShowSettings.v1");

        public static readonly int TaskbarCreatedMessage =
            RegisterWindowMessage("TaskbarCreated");

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string className, string windowName);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        public static extern IntPtr WindowFromPoint(Point point);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int RegisterWindowMessage(string message);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public static void KeepOnTop(IntPtr handle)
        {
            SetWindowPos(handle, HwndTopMost, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        public static void NotifyRunningInstance()
        {
            if (ShowSettingsMessage == 0)
            {
                return;
            }

            // HWND_BROADCAST не доставляет WM_USER-сообщения в чужие процессы,
            // поэтому находим уже запущенный виджет по заголовку окна.
            IntPtr target = FindWindow(null, "Смены");
            if (target == IntPtr.Zero)
            {
                return;
            }

            PostMessage(target, ShowSettingsMessage, IntPtr.Zero, IntPtr.Zero);
        }

        public static TaskbarInfo GetTaskbar()
        {
            var info = new TaskbarInfo
            {
                Edge = TaskbarEdge.None,
                ScreenBounds = Screen.PrimaryScreen.Bounds
            };

            IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
            if (taskbar == IntPtr.Zero)
            {
                return info;
            }

            Rect rect;
            if (!GetWindowRect(taskbar, out rect))
            {
                return info;
            }

            var bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            info.Bounds = bounds;

            var screen = Screen.FromRectangle(bounds);
            info.ScreenBounds = screen.Bounds;

            // Автоскрытие: рабочая область совпадает с экраном.
            info.IsVisible = screen.WorkingArea != screen.Bounds &&
                             bounds.Width >= 40 && bounds.Height >= 24;

            if (bounds.Width >= bounds.Height)
            {
                info.Edge = bounds.Top >= screen.Bounds.Bottom - bounds.Height / 2
                    ? TaskbarEdge.Bottom
                    : TaskbarEdge.Top;
            }
            else
            {
                info.Edge = bounds.Left >= screen.Bounds.Right - bounds.Width / 2
                    ? TaskbarEdge.Right
                    : TaskbarEdge.Left;
            }

            IntPtr tray = FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
            if (tray != IntPtr.Zero)
            {
                Rect trayRect;
                if (GetWindowRect(tray, out trayRect))
                {
                    var trayBounds = Rectangle.FromLTRB(trayRect.Left, trayRect.Top, trayRect.Right, trayRect.Bottom);
                    if (trayBounds.Width > 0 && trayBounds.Height > 0)
                    {
                        info.TrayBounds = trayBounds;
                    }
                }
            }

            return info;
        }
    }
}
