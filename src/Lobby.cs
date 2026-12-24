using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace GameMusicOverlay
{
    /// Tells whether the panel behind the profile picture is open in the Fortnite lobby, by looking at a small patch of
    /// the screen, the way a screenshot does. The picture isn't kept, and the game isn't touched.
    static class Lobby
    {
        // The Play button, in pixels of the 2560 x 1379 lobby this was measured on. It grows with the height of the game's picture.
        const double Size = 1379;
        static readonly Rectangle Button = new Rectangle(262, 62, 123, 54), Word = new Rectangle(23, 16, 77, 22);

        /// Null when it isn't clear, for example while a tab opens.
        public static bool? PanelOpen(Native.RECT game)
        {
            var scale = (game.Bottom - game.Top) / Size;
            if (scale < 0.3) return null;
            try
            {
                using (var b = Grab(game.Left + Button.X * scale, game.Top + Button.Y * scale, Button.Width * scale, Button.Height * scale))
                    return Dimmed(b, new Rectangle((int)(Word.X * scale), (int)(Word.Y * scale), (int)(Word.Width * scale), (int)(Word.Height * scale)));
            }
            // Windows refuses while the screen is locked or asks for permission.
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is ArgumentException) { return null; }
        }

        static Bitmap Grab(double x, double y, double width, double height)
        {
            var b = new Bitmap((int)width, (int)height, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(b)) g.CopyFromScreen((int)x, (int)y, 0, 0, b.Size);
            return b;
        }

        /// The open panel dims the rest of the lobby. That gives other colours to the word PLAY and its button.
        /// The word is dark on a white button while its tab is open, and white on the background otherwise.
        public static bool? Dimmed(Bitmap button, Rectangle word)
        {
            var all = new Rectangle(Point.Empty, button.Size);
            bool Dark(Color c) => c.R < 200 && c.G < 200 && c.B < 200;
            bool White(Color c) => c.R > 241 && c.G > 241 && c.B > 241;
            bool DimButton(Color c) => Near(c, Color.FromArgb(211, 211, 235), 10);
            bool DimWord(Color c) => Near(c, Color.FromArgb(235, 247, 255), 9);
            if (Share(button, word, Dark) > 0.3)
            {
                if (Share(button, all, White) > 0.6) return false;
                if (Share(button, all, DimButton) > 0.6) return true;
            }
            if (Share(button, word, White) > 0.25) return false;
            if (Share(button, all, DimWord) < 0.3 && Share(button, word, DimWord) > 0.25) return true;
            return null;
        }

        static bool Near(Color a, Color b, int by) => Math.Abs(a.R - b.R) <= by && Math.Abs(a.G - b.G) <= by && Math.Abs(a.B - b.B) <= by;

        static double Share(Bitmap b, Rectangle area, Func<Color, bool> wanted)
        {
            var n = 0;
            var data = b.LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            var row = new byte[area.Width * 3];
            for (var y = 0; y < area.Height; y++)
            {
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                for (var i = 0; i < row.Length; i += 3) if (wanted(Color.FromArgb(row[i + 2], row[i + 1], row[i]))) n++;
            }
            b.UnlockBits(data);
            return (double)n / (area.Width * area.Height);
        }
    }
}
