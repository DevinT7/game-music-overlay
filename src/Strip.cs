using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace GameMusicOverlay
{
    /// A picture of a line of text that runs round and round in a small window of its own, on top of the overlay.
    ///
    /// Moving the text inside the overlay makes WPF redraw it on the graphics card and copy it back for every step, which
    /// stutters when a game keeps the card busy. Here the picture is drawn once, and each step only copies a slice of it.
    /// One background thread moves all strips in time with the screen's refresh.
    class Strip
    {
        readonly IntPtr owner;
        readonly byte[] picture;           // one round, text and gap, 4 bytes a pixel
        readonly int round, width, height, fade;
        readonly double speed;             // pixels a second
        readonly Action shown;
        volatile int x, y, alpha = 255;
        volatile bool stopped;
        IntPtr window, dc, bitmap, bits, before;
        byte[] slice;
        int[] here, next, source;          // for each column: how much of its pixel and the next one, and where they are
        long started;

        public Strip(IntPtr owner, byte[] picture, int round, int x, int y, int width, int height, int fade, double speed, Action shown)
        {
            this.owner = owner; this.picture = picture; this.round = round; this.x = x; this.y = y;
            this.width = width; this.height = height; this.fade = fade; this.speed = speed; this.shown = shown;
        }

        public void Start() { arriving.Enqueue(this); EnsureThread(); wake.Set(); }
        public void Stop() => stopped = true;
        public void Move(int left, int top) { x = left; y = top; }
        public double Opacity { set => alpha = (int)Math.Round(255 * Math.Max(0, Math.Min(1, value))); }

        // Everything below runs on the background thread.

        static readonly ConcurrentQueue<Strip> arriving = new ConcurrentQueue<Strip>();
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static Thread thread;

        static void EnsureThread()
        {
            if (thread != null) return;
            thread = new Thread(Loop) { IsBackground = true, Name = "Strips", Priority = ThreadPriority.AboveNormal };
            thread.Start();
        }

        static void Loop()
        {
            var strips = new List<Strip>();
            while (true)
            {
                // Sleeps until there is something to move.
                if (strips.Count == 0 && arriving.IsEmpty) wake.WaitOne();
                try
                {
                    while (arriving.TryDequeue(out var s)) { strips.Add(s); s.Open(); }
                    var now = NextRefresh();
                    for (int i = strips.Count - 1; i >= 0; i--)
                        if (strips[i].stopped) { strips[i].Close(); strips.RemoveAt(i); }
                        else strips[i].Draw(now);
                    while (PeekMessage(out var m, IntPtr.Zero, 0, 0, 1)) DispatchMessage(ref m);
                }
                catch (Exception e)
                {
                    Log.Write("Sliding text", e);
                    foreach (var s in strips) s.Close();
                    strips.Clear();
                }
            }
        }

        static double clock;          // time of the current step
        static bool noCompositorClock;

        /// Waits for the screen's next refresh and returns the time to draw for.
        ///
        /// The thread never wakes exactly on time, and drawing for the moment it woke would show as jitter. So time goes on in
        /// whole refreshes, and is only nudged towards the real clock.
        static long NextRefresh()
        {
            var info = new TimingInfo { cbSize = (uint)Marshal.SizeOf(typeof(TimingInfo)) };
            var known = DwmGetCompositionTimingInfo(IntPtr.Zero, ref info) == 0 && info.qpcRefreshPeriod != 0;
            var period = known ? info.qpcRefreshPeriod : Stopwatch.Frequency / 60.0;
            while (true)
            {
                if (!known) Thread.Sleep(8); else WaitForRefresh();
                double now = Stopwatch.GetTimestamp(), late = now - clock;
                if (late < period / 2) { Thread.Sleep(0); continue; }     // still the same refresh
                if (late > period * 8) clock = now;
                else
                {
                    clock += Math.Round(late / period) * period;
                    clock += (now - clock) * 0.03;
                }
                return (long)clock;
            }
        }

        static void WaitForRefresh()
        {
            if (!noCompositorClock)
                try { if (DCompositionWaitForCompositorClock(0, IntPtr.Zero, 100) == 0) return; }
                catch (Exception e) when (e is EntryPointNotFoundException || e is DllNotFoundException) { noCompositorClock = true; }   // before Windows 11
            DwmFlush();
        }

        void Open()
        {
            const uint popup = 0x80000000;
            const int layered = 0x80000;
            window = CreateWindowEx(layered | Native.WS_EX_TRANSPARENT | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW,
                "Static", "", popup, x, y, width, height, owner, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            dc = CreateCompatibleDC(IntPtr.Zero);
            var head = new BitmapInfo { biSize = 40, biWidth = width, biHeight = -height, biPlanes = 1, biBitCount = 32 };
            bitmap = CreateDIBSection(dc, ref head, 0, out bits, IntPtr.Zero, 0);
            if (window == IntPtr.Zero || bitmap == IntPtr.Zero) { stopped = true; return; }
            before = SelectObject(dc, bitmap);
            slice = new byte[width * height * 4];
            here = new int[width]; next = new int[width]; source = new int[width + 1];
        }

        void Draw(long now)
        {
            var first = started == 0;
            if (first) started = now;
            var moved = Math.Max(0, (now - started) / (double)Stopwatch.Frequency * speed);
            Slice(moved);
            Marshal.Copy(slice, 0, bits, slice.Length);
            var at = new Native.POINT { X = x, Y = y };
            var size = new Native.POINT { X = width, Y = height };
            var from = new Native.POINT();
            var blend = new Blend { SourceConstantAlpha = (byte)alpha, AlphaFormat = 1 };
            UpdateLayeredWindow(window, IntPtr.Zero, ref at, ref size, dc, ref from, 0, ref blend, 2);
            if (!first) return;
            ShowWindow(window, 8);   // without activating it
            shown();
        }

        /// Copies the part in view. In-between positions are blended, so it moves by fractions of a pixel.
        void Slice(double moved)
        {
            var offset = moved % round;
            int whole = (int)offset, part = (int)((offset - whole) * 256);
            // The left edge softens as the text starts to leave, the right edge is always soft.
            var leaving = Math.Min(1, moved / fade);
            for (int c = 0; c < width; c++)
            {
                var show = Math.Min(1, (width - c - 0.5) / fade);
                if (c < fade) show *= 1 - leaving * (1 - (c + 0.5) / fade);
                here[c] = (int)(show * (256 - part)); next[c] = (int)(show * part);
                source[c] = (whole + c) % round * 4;
            }
            source[width] = (whole + width) % round * 4;
            for (int r = 0, to = 0, row = 0; r < height; r++, row += round * 4)
                for (int c = 0; c < width; c++, to += 4)
                {
                    int a = row + source[c], b = row + source[c + 1], h = here[c], n = next[c];
                    slice[to] = (byte)((picture[a] * h + picture[b] * n) >> 8);
                    slice[to + 1] = (byte)((picture[a + 1] * h + picture[b + 1] * n) >> 8);
                    slice[to + 2] = (byte)((picture[a + 2] * h + picture[b + 2] * n) >> 8);
                    slice[to + 3] = (byte)((picture[a + 3] * h + picture[b + 3] * n) >> 8);
                }
        }

        void Close()
        {
            if (window != IntPtr.Zero) DestroyWindow(window);
            if (before != IntPtr.Zero) SelectObject(dc, before);
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            if (dc != IntPtr.Zero) DeleteDC(dc);
            window = before = bitmap = dc = IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct BitmapInfo { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPels, biYPels, biClrUsed, biClrImportant, color; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct Blend { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
        [StructLayout(LayoutKind.Sequential)]
        struct Message { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public Native.POINT pt; }
        /// The start of DWM_TIMING_INFO. Only the time between refreshes is used, the rest is room for Windows to fill in.
        [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 292)]
        struct TimingInfo { public uint cbSize; public uint refreshNum, refreshDen; public ulong qpcRefreshPeriod; }

        [DllImport("dcomp.dll")] static extern int DCompositionWaitForCompositorClock(uint count, IntPtr handles, uint timeout);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [DllImport("dwmapi.dll")] static extern int DwmGetCompositionTimingInfo(IntPtr h, ref TimingInfo info);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr screen, ref Native.POINT at, ref Native.POINT size, IntPtr src, ref Native.POINT from, int key, ref Blend blend, int flags);
        [DllImport("user32.dll")] static extern bool PeekMessage(out Message m, IntPtr h, uint min, uint max, uint remove);
        [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref Message m);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    }
}
