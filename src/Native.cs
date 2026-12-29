using System;
using System.Runtime.InteropServices;

namespace GameMusicOverlay
{
    static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        public const int WM_HOTKEY = 0x0312, WM_MOUSEACTIVATE = 0x0021, MA_NOACTIVATE = 3;
        public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000;
        const uint SWP_NOACTIVATE = 0x10, SWP_NOSIZE = 1;
        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder name, int max);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);

        [StructLayout(LayoutKind.Sequential)]
        struct CURSORINFO { public int cbSize, flags; public IntPtr hCursor; public POINT ptScreenPos; }
        const int CURSOR_SHOWING = 1;
        [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURSORINFO c);

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

        public static void DarkTitleBar(IntPtr h)
        {
            var on = 1;
            try { DwmSetWindowAttribute(h, 20, ref on, 4); } catch (Exception e) { Log.Write("Title bar", e); }
        }

        public static void AddExStyle(IntPtr h, int style) =>
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | style);

        public static void RemoveExStyle(IntPtr h, int style) =>
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) & ~style);

        public static POINT Cursor() { GetCursorPos(out var p); return p; }
        public static RECT WindowRect(IntPtr h) { GetWindowRect(h, out var r); return r; }

        /// Screen area of whichever monitor holds the window in front (the game).
        public static RECT ActiveMonitor()
        {
            var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
            GetMonitorInfo(MonitorFromWindow(GetForegroundWindow(), 1), ref mi);
            return mi.rcMonitor;
        }

        /// Whether the window in front covers its whole screen, as games do. A maximized window doesn't count,
        /// and neither do the desktop, the task switcher and the Start menu.
        public static bool FullScreen()
        {
            var h = GetForegroundWindow();
            if (!GetWindowRect(h, out var w) || IsZoomed(h)) return false;
            var m = ActiveMonitor();
            if (w.Left > m.Left || w.Top > m.Top || w.Right < m.Right || w.Bottom < m.Bottom) return false;
            var name = new System.Text.StringBuilder(64);
            GetClassName(h, name, name.Capacity);
            return Array.IndexOf(new[] { "Progman", "WorkerW", "#32769", "XamlExplorerHostIslandWindow", "MultitaskingViewFrame", "ForegroundStaging", "Windows.UI.Core.CoreWindow" }, name.ToString()) < 0;
        }

        /// The part of the screen the window in front draws in, without its frame. The whole screen when the window is small.
        public static RECT FrontPicture()
        {
            var m = ActiveMonitor();
            var h = GetForegroundWindow();
            var at = new POINT();
            if (!GetClientRect(h, out var c) || !ClientToScreen(h, ref at) || c.Bottom < (m.Bottom - m.Top) / 2) return m;
            return new RECT { Left = at.X, Top = at.Y, Right = at.X + c.Right, Bottom = at.Y + c.Bottom };
        }

        /// Games show the mouse pointer in menus and hide it during play. This asks Windows, not the game.
        public static bool PointerShown()
        {
            var c = new CURSORINFO { cbSize = Marshal.SizeOf(typeof(CURSORINFO)) };
            return GetCursorInfo(ref c) && c.flags == CURSOR_SHOWING && c.hCursor != IntPtr.Zero;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder text, int max);

        public static string FrontTitle()
        {
            var text = new System.Text.StringBuilder(64);
            GetWindowText(GetForegroundWindow(), text, text.Capacity);
            return text.ToString();
        }

        public static int FrontProcessId()
        {
            GetWindowThreadProcessId(GetForegroundWindow(), out var pid);
            return pid;
        }

        /// Moves the window and puts it back above everything, without taking focus.
        public static void PlaceOnTop(IntPtr h, int x, int y) =>
            SetWindowPos(h, HWND_TOPMOST, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
    }
}
