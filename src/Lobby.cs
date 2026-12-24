using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace GameMusicOverlay
{
    /// Where the popup has room in the Fortnite lobby.
    enum LobbySpot { PlayTab, OtherTab, BesidePanel }

    /// Tells what is open in the Fortnite lobby by looking at a few small patches of the screen, the way a screenshot does.
    /// The pictures aren't kept, and the game isn't touched.
    static class Lobby
    {
        // In pixels of the 2560 x 1379 lobby this was measured on. It grows with the height of the game's picture.
        const double Size = 1379;
        static readonly Rectangle Button = new Rectangle(262, 62, 123, 54), Word = new Rectangle(23, 16, 77, 22);
        // Plain parts of the panel behind the profile picture, as distances from the right edge, and their colours.
        static readonly Point[] Panel = { new Point(85, 200), new Point(848, 130), new Point(848, 200) };
        static readonly Color[] PanelColors = { Color.FromArgb(60, 63, 99), Color.FromArgb(77, 80, 116), Color.FromArgb(75, 78, 115) };

        /// Null when it isn't clear, for example between two tabs.
        public static LobbySpot? Find(Native.RECT game)
        {
            var scale = (game.Bottom - game.Top) / Size;
            if (scale < 0.3) return null;
            try
            {
                bool? play; bool panel;
                using (var b = Grab(game.Left + Button.X * scale, game.Top + Button.Y * scale, Button.Width * scale, Button.Height * scale))
                    play = OnPlayTab(b, new Rectangle((int)(Word.X * scale), (int)(Word.Y * scale), (int)(Word.Width * scale), (int)(Word.Height * scale)), out panel);
                if (play == true) return LobbySpot.PlayTab;
                if (!panel) panel = PanelOpen(game, scale);
                if (panel) return LobbySpot.BesidePanel;
                return play == false ? LobbySpot.OtherTab : (LobbySpot?)null;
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

        /// The word PLAY is dark on a white button while its tab is open, and white on the background otherwise.
        /// An open panel dims both, which gives them other colours.
        public static bool? OnPlayTab(Bitmap button, Rectangle word, out bool dimmed)
        {
            var all = new Rectangle(Point.Empty, button.Size);
            bool Dark(Color c) => c.R < 80 && c.G < 80 && c.B < 100;
            bool White(Color c) => c.R > 241 && c.G > 241 && c.B > 241;
            bool DimButton(Color c) => Near(c, Color.FromArgb(211, 211, 235), 10);
            bool DimText(Color c) => Near(c, Color.FromArgb(235, 247, 255), 6);
            dimmed = false;
            if (Share(button, word, Dark) > 0.3)
            {
                if (Share(button, all, White) > 0.6) return true;
                if (Share(button, all, DimButton) > 0.6) return dimmed = true;
            }
            if (Share(button, all, White) < 0.3 && Share(button, word, White) > 0.25) return false;
            if (Share(button, all, DimText) < 0.3 && Share(button, word, DimText) > 0.25) { dimmed = true; return false; }
            return null;
        }

        static bool PanelOpen(Native.RECT game, double scale)
        {
            for (var i = 0; i < Panel.Length; i++)
                using (var b = Grab(game.Right - Panel[i].X * scale, game.Top + Panel[i].Y * scale, 4, 4))
                    if (!Near(b.GetPixel(1, 1), PanelColors[i], 10)) return false;
            return true;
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
