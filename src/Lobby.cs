using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace GameMusicOverlay
{
    /// Tells whether the panel behind the profile picture is open in the Fortnite lobby, by looking at a narrow strip of
    /// the screen, the way a screenshot does. The picture isn't kept, and the game isn't touched.
    static class Lobby
    {
        // The panel's straight left edge, in shares of the height of the game's picture: its distance from the right,
        // how far the strip reaches to each side of it, and the part of it that nothing else covers.
        const double Edge = 0.6251, Reach = 0.0037, Top = 0.19, Bottom = 0.925;
        const int Rows = 250;

        public static bool PanelOpen(Native.RECT game)
        {
            var tall = game.Bottom - game.Top;
            if (tall < 400) return false;
            try
            {
                using (var strip = new Bitmap(Math.Max(5, (int)Math.Round(2 * Reach * tall)), (int)((Bottom - Top) * tall), PixelFormat.Format24bppRgb))
                {
                    using (var g = Graphics.FromImage(strip))
                        g.CopyFromScreen((int)Math.Round(game.Right - (Edge + Reach) * tall), game.Top + (int)(Top * tall), 0, 0, strip.Size);
                    return HasEdge(strip);
                }
            }
            // Windows refuses while the screen is locked or asks for permission.
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is ArgumentException) { return false; }
        }

        /// The colours change from left to right all the way down, and the panel's own side is calm from row to row.
        /// That holds on every tab and however bright the lobby is, unlike the colours themselves.
        public static bool HasEdge(Bitmap strip)
        {
            int edge = 0, calm = 0, right = (strip.Width - 1) * 3;
            var data = strip.LockBits(new Rectangle(Point.Empty, strip.Size), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            byte[] row = new byte[strip.Width * 3], above = new byte[row.Length];
            for (var i = 0; i < Rows; i++)
            {
                Marshal.Copy(data.Scan0 + i * strip.Height / Rows * data.Stride, row, 0, row.Length);
                if (Differ(row, 0, row, right) > 10) edge++;
                if (i == 0 || Differ(row, right, above, right) < 6) calm++;
                var last = above; above = row; row = last;
            }
            strip.UnlockBits(data);
            return edge >= 0.9 * Rows && calm >= 0.9 * Rows;
        }

        static int Differ(byte[] a, int i, byte[] b, int j) =>
            Math.Max(Math.Abs(a[i] - b[j]), Math.Max(Math.Abs(a[i + 1] - b[j + 1]), Math.Abs(a[i + 2] - b[j + 2])));
    }
}
