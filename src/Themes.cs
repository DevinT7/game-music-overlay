using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;

namespace GameMusicOverlay
{
    enum LookChoice { Automatic, Forza, Fortnite, Standard }

    /// Everything that differs between the looks. Sizes are for a screen 810 units high; game looks grow with the screen.
    class Theme
    {
        public string Name;
        public FontFamily TitleFont = Look.Font, TextFont = Look.Font;
        public bool OwnBold;                 // the title font file is already bold
        public double PopWidth, PopArt, PopTitle, PopText, PanWidth, PanArt, PanTitle, PanText;
        public double Radius, ArtRadius, ButtonRadius, PlayWidth, PlayHeight, PlayRadius, PanPad;
        public double Slant;                 // degrees the card leans
        public Brush Card;
        public bool TintFromArt, AccentLine;
        public bool TopCenter;               // grows out of a small pill there instead of sliding in from the side
        public Brush Play = Look.Text, PlayInk = Look.Dark, Volume = Look.Text;   // null = the song's colour
        public Brush Track = Look.Track;
        public int Segments = 1, Redline;
        public double PopBar, PanBar, BarRadius;
        public const double PopPad = 12;
        public double PopHeight => PopArt + 2 * PopPad;   // of a card that doesn't lean
        // Where it sits, as a share of the screen. Standard uses the corner from Settings instead,
        // and Island the top center.
        public bool Fixed, OnRight;
        public double Side, PopTop, PanTop;
        // The popup's place in the game's menus, as shares of the height of the game's picture. No width = same place as in play.
        public double PopMenuTop, PopMenuLeft, PopMenuWidth, PopMenuHeight;
        // Its place on the lobby tabs other than Play, and there while the panel on the right is open:
        // the top, and the distance from the right edge.
        public double PopTabTop, PopTabRight, PopPanelTop, PopPanelRight;

        public static readonly Theme Standard = new Theme
        {
            Name = "Standard", PopWidth = 320, PopArt = 56, PopTitle = 15, PopText = 13, PanWidth = 390, PanArt = 96, PanTitle = 19, PanText = 14,
            Radius = 16, ArtRadius = 10, ButtonRadius = 22, PlayWidth = 54, PlayHeight = 54, PlayRadius = 27, PanPad = 18,
            Card = Look.Card, TintFromArt = true, PopBar = 3, PanBar = 5, BarRadius = 2.5,
        };

        /// For everything outside a game: a black pill at the top center that grows out of the edge of the screen.
        public static readonly Theme Island = new Theme
        {
            Name = "Island", TopCenter = true, PopWidth = 336, PopArt = 46, PopTitle = 14, PopText = 12.5, PanWidth = 400, PanArt = 92, PanTitle = 18, PanText = 14,
            Radius = 35, ArtRadius = 12, ButtonRadius = 22, PlayWidth = 54, PlayHeight = 54, PlayRadius = 27, PanPad = 26,
            Card = Look.B("#FF000000"), PopBar = 3, PanBar = 5, BarRadius = 2.5,
        };

        /// Slanted and see-through like the lap times, with a rev counter for a progress bar.
        /// Sits on the right, below the race position and above the speedometer.
        public static readonly Theme Forza = new Theme
        {
            Name = "Forza", TitleFont = Fonts.Get("GMO Race Title"), TextFont = Fonts.Get("GMO Race Text"), OwnBold = true,
            PopWidth = 372, PopArt = 68, PopTitle = 29, PopText = 19, PanWidth = 520, PanArt = 128, PanTitle = 44, PanText = 20,
            Radius = 2, ArtRadius = 2, ButtonRadius = 4, PlayWidth = 96, PlayHeight = 76, PlayRadius = 4, PanPad = 30, Slant = -7,
            Card = Look.B("#D61E2024"), AccentLine = true, Play = null, Volume = null,
            Track = Look.B("#38FFFFFF"), Segments = 26, Redline = 3, PopBar = 8, PanBar = 16,
            Fixed = true, OnRight = true, Side = 0.028, PopTop = 0.128, PanTop = 0.128,
        };

        /// Dark purple like the level bar, with a yellow button like Play.
        /// In a match the popup fits between the top edge and the level bar. The lobby has its tabs there, so in
        /// menus it goes between the news and the game mode, as wide as they are
        /// and low enough to stay off the "Next map" label on top of the game mode.
        /// On the other tabs it goes next to the profile picture, the one strip that is free on all of them,
        /// or left of the panel that opens there. The panel leaves the menu on the right free.
        public static readonly Theme Fortnite = new Theme
        {
            Name = "Fortnite", TitleFont = Fonts.Get("GMO Royale Title"), TextFont = Fonts.Get("GMO Royale Text"), OwnBold = true,
            PopWidth = 392, PopArt = 72, PopTitle = 21, PopText = 16, PanWidth = 520, PanArt = 128, PanTitle = 30, PanText = 19,
            Radius = 14, ArtRadius = 10, ButtonRadius = 12, PlayWidth = 104, PlayHeight = 76, PlayRadius = 12, PanPad = 26,
            Card = Look.B("#FF171340"), Play = Look.B("#F3F52F"), PlayInk = Look.B("#15132E"), Volume = Look.B("#F3F52F"),
            Track = Look.B("#618264FF"), Segments = 10, PopBar = 9, PanBar = 14, BarRadius = 1,
            Fixed = true, Side = 0.028, PopTop = 0.054, PopMenuTop = 0.3205, PopMenuLeft = 0.075, PopMenuWidth = 0.334, PopMenuHeight = 0.0667, PopTabTop = 0.0312, PopTabRight = 0.138, PopPanelTop = 0.101, PopPanelRight = 0.631, PanTop = 0.089,
        };

        /// Goes only by the name of the app in front. The game itself is never opened or read.
        public static Theme Pick(Settings cfg)
        {
            if (cfg.Look == LookChoice.Forza) return Forza;
            if (cfg.Look == LookChoice.Fortnite) return Fortnite;
            if (cfg.Look == LookChoice.Standard) return Standard;
            var app = FrontApp();
            if (app.StartsWith("ForzaHorizon", StringComparison.OrdinalIgnoreCase)) return Forza;
            if (IsFortnite(app)) return Fortnite;
            return Native.FullScreen() || DateTime.UtcNow < CornerUntil ? Standard : Island;
        }

        /// Shows the popup in its corner until then, to see the choice in Settings.
        public static DateTime CornerUntil;

        public static bool IsFortnite(string app) => app.StartsWith("FortniteClient", StringComparison.OrdinalIgnoreCase);

        public static string FrontApp()
        {
            try { using (var p = Process.GetProcessById(Native.FrontProcessId())) return p.ProcessName; }
            catch (Exception) { return ""; }   // closed in the meantime
        }
    }

    /// Fonts carried inside the app. WPF reads them from files, so they are unpacked next to the settings.
    static class Fonts
    {
        static readonly string Dir = Path.Combine(Settings.Folder, "fonts");
        static bool ready;

        public static FontFamily Get(string family)
        {
            Unpack();
            // Letters missing from the game-style font come from the next one in the list.
            return new FontFamily(new Uri(Dir + Path.DirectorySeparatorChar), $"./#{family}, ./#{family} Ext, Segoe UI");
        }

        static void Unpack()
        {
            if (ready) return;
            ready = true;
            try
            {
                Directory.CreateDirectory(Dir);
                var asm = typeof(Fonts).Assembly;
                foreach (var name in asm.GetManifestResourceNames())
                {
                    if (!name.StartsWith("font/")) continue;
                    var file = Path.Combine(Dir, name.Substring(5));
                    using (var from = asm.GetManifestResourceStream(name))
                    {
                        if (File.Exists(file) && new FileInfo(file).Length == from.Length) continue;
                        using (var to = File.Create(file)) from.CopyTo(to);
                    }
                }
            }
            catch (Exception e) { Log.Write("Fonts", e); }
        }
    }
}
