using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;

namespace GameMusicOverlay
{
    enum LookChoice { Automatic, Forza, Fortnite, Swing, Standard }

    /// Everything that differs between the looks. Sizes are for a screen 810 units high; game looks grow with the screen.
    class Theme
    {
        public string Name;
        public FontFamily TitleFont = Look.Font, TextFont = Look.Font;
        public bool OwnBold;                 // the title font file is already bold
        public double PopFull = 810;   // height of the screen at which the popup has its drawn size
        public double PopWidth, PopArt, PopTitle, PopText, PanWidth, PanArt, PanTitle, PanText;
        public double Radius, ArtRadius, ButtonRadius, PlayWidth, PlayHeight, PlayRadius, PanPad;
        public double Slant;                 // degrees the card leans
        public Brush Card;
        public bool TintFromArt, AccentLine;
        public Brush Play = Look.Text, PlayInk = Look.Dark, Volume = Look.Text;   // null = the song's colour
        public Brush Track = Look.Track;
        public int Segments = 1, Redline;
        public double PopBar, PanBar, BarRadius;
        public double Cut;                   // size of the corners cut off at the top right and bottom left, with a thin outline
        public Brush Edge, Stripe;           // that outline, and the stripe down the left side
        public bool Blocks, Capitals;        // the progress bar is made of slanted blocks; titles are in capitals
        public Brush Progress;               // null = the song's colour
        public const double PopPad = 12;
        public double PopHeight => PopArt + 2 * PopPad;   // of a card that doesn't lean
        // Where it sits, as a share of the screen. Standard uses the corner from Settings instead.
        public bool Fixed, OnRight;
        public double Side, PopTop, PanTop;
        // The popup's place in the game's menus, and there while a panel is open on the right: the size, the top, and the
        // distance from the right edge, as shares of the height of the game's picture. No width = same place as in play.
        public double PopMenuWidth, PopMenuHeight, PopMenuTop, PopMenuRight, PopPanelTop, PopPanelRight;

        public static readonly Theme Standard = new Theme
        {
            Name = "Standard", PopWidth = 320, PopArt = 56, PopTitle = 15, PopText = 13, PanWidth = 390, PanArt = 96, PanTitle = 19, PanText = 14,
            Radius = 16, ArtRadius = 10, ButtonRadius = 22, PlayWidth = 54, PlayHeight = 54, PlayRadius = 27, PanPad = 18,
            Card = Look.Card, TintFromArt = true, PopBar = 3, PanBar = 5, BarRadius = 2.5,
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
        /// menus it is smaller and goes next to the profile picture, the one strip that is free on every tab,
        /// or left of the panel that the picture opens. The big panel leaves the menu on the right free.
        public static readonly Theme Fortnite = new Theme
        {
            Name = "Fortnite", TitleFont = Fonts.Get("GMO Royale Title"), TextFont = Fonts.Get("GMO Royale Text"), OwnBold = true,
            PopFull = 1080, PopWidth = 392, PopArt = 72, PopTitle = 21, PopText = 16, PanWidth = 520, PanArt = 128, PanTitle = 30, PanText = 19,
            Radius = 14, ArtRadius = 10, ButtonRadius = 12, PlayWidth = 104, PlayHeight = 76, PlayRadius = 12, PanPad = 26,
            Card = Look.B("#FF171340"), Play = Look.B("#F3F52F"), PlayInk = Look.B("#15132E"), Volume = Look.B("#F3F52F"),
            Track = Look.B("#618264FF"), Segments = 10, PopBar = 9, PanBar = 14, BarRadius = 1,
            Fixed = true, Side = 0.028, PopTop = 0.054, PopMenuWidth = 0.334, PopMenuHeight = 0.0667, PopMenuTop = 0.0312, PopMenuRight = 0.138, PopPanelTop = 0.101, PopPanelRight = 0.631, PanTop = 0.089,
        };

        /// For Marvel's Spider-Man Remastered: dark see-through glass with thin bright lines, in the high-tech style of its
        /// display but with a layout of its own. The progress bar is a row of slanted blocks, with the current
        /// one in red. Sits at the bottom left, away from the health bar and objectives above, the gadgets at the
        /// top right, the map at the bottom right and the subtitles in the middle.
        public static readonly Theme Swing = new Theme
        {
            Name = "Swing", TitleFont = Fonts.Get("GMO City Title"), TextFont = Fonts.Get("GMO City Text"), OwnBold = true, Capitals = true,
            PopFull = 1080, PopWidth = 410, PopArt = 84, PopTitle = 27, PopText = 19, PanWidth = 500, PanArt = 124, PanTitle = 38, PanText = 21,
            Radius = 0, ArtRadius = 0, ButtonRadius = 0, PlayWidth = 100, PlayHeight = 60, PlayRadius = 0, PanPad = 28,
            Card = Look.Down("#EB0B1424", "#E30E3444"), Cut = 20, Edge = Look.B("#8C63D3E6"), Stripe = Look.B("#E02945"),
            Play = Look.B("#D9233F"), PlayInk = Look.Text, Volume = Look.B("#63D3E6"), Progress = Look.B("#63D3E6"),
            Track = Look.B("#4D8FC4D6"), Blocks = true, Segments = 20, PopBar = 9, PanBar = 14,
            Fixed = true, Side = 0.028, PopTop = 0.82, PanTop = 0.34,
        };

        /// Goes only by the name of the app in front. The game itself is never opened or read.
        public static Theme Pick(Settings cfg)
        {
            if (cfg.Look == LookChoice.Forza) return Forza;
            if (cfg.Look == LookChoice.Fortnite) return Fortnite;
            if (cfg.Look == LookChoice.Swing) return Swing;
            if (cfg.Look == LookChoice.Standard) return Standard;
            var app = FrontApp();
            if (app.StartsWith("ForzaHorizon", StringComparison.OrdinalIgnoreCase)) return Forza;
            if (IsFortnite(app)) return Fortnite;
            if (app.Equals("Spider-Man", StringComparison.OrdinalIgnoreCase)) return Swing;
            return Standard;
        }

        /// No game or other full-screen app is in front, so the pill is used instead of the popup and the panel.
        public static bool Outside(Settings cfg) =>
            cfg.Pill && cfg.Look == LookChoice.Automatic && Pick(cfg) == Standard && !Native.FullScreen() && DateTime.UtcNow >= CornerUntil;

        /// Shows the popup in its corner until then, to see the choice in Settings.
        public static DateTime CornerUntil;

        public static bool IsFortnite(string app) => app.StartsWith("FortniteClient", StringComparison.OrdinalIgnoreCase);

        /// Name that positions are remembered under: the game in front, or "Desktop" for everything else.
        public static string FrontGame()
        {
            var app = FrontApp();
            var game = app.StartsWith("ForzaHorizon", StringComparison.OrdinalIgnoreCase) || IsFortnite(app) || (app != "" && Native.FullScreen());
            return game ? app : Settings.Desktop;
        }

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
