using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using Microsoft.Win32;
using System.Globalization;

namespace GameMusicOverlay
{
    enum Act { PlayPause, Next, Previous, VolumeDown, VolumeUp, Panel }
    enum Corner { TopLeft, TopRight, BottomLeft, BottomRight }

    /// Where a window was dragged to: snapped into a corner, or else anywhere, as shares from 0 to 1 across and down the
    /// free space. So 1 is always the far edge, whatever the size of the window or screen.
    class Spot
    {
        public Corner? Corner;
        public double X, Y;

        public static Spot Read(string text)
        {
            if (Enum.TryParse(text, out Corner c) && Enum.IsDefined(typeof(Corner), c)) return new Spot { Corner = c };
            var p = text.Split(',');
            return p.Length == 2 && Share(p[0], out var x) && Share(p[1], out var y) ? new Spot { X = x, Y = y } : null;
        }

        static bool Share(string s, out double v) =>
            double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 0 && v <= 1;

        public override string ToString() => Corner?.ToString() ?? FormattableString.Invariant($"{X:0.####},{Y:0.####}");
    }

    struct Combo
    {
        public uint Mods, Vk;
        public Combo(uint mods, uint vk) { Mods = mods; Vk = vk; }

        public override string ToString()
        {
            if (Vk == 0) return "Not set";
            var s = "";
            if ((Mods & Native.MOD_CONTROL) != 0) s += "Ctrl + ";
            if ((Mods & Native.MOD_ALT) != 0) s += "Alt + ";
            if ((Mods & Native.MOD_SHIFT) != 0) s += "Shift + ";
            return s + KeyName(Vk);
        }

        static string KeyName(uint vk)
        {
            switch (vk)
            {
                case 0xDB: return "[";
                case 0xDD: return "]";
                case 0xDC: return "\\";
                case 0xBA: return ";";
                case 0xDE: return "'";
                case 0xBF: return "/";
                case 0xBC: return ",";
                case 0xBE: return ".";
                case 0xBD: return "-";
                case 0xBB: return "=";
                case 0xC0: return "`";
                case 0x21: return "Page Up";
                case 0x22: return "Page Down";
                case 0xB0: return "Next track key";
                case 0xB1: return "Previous track key";
                case 0xB3: return "Play/pause key";
            }
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
            return KeyInterop.KeyFromVirtualKey((int)vk).ToString();
        }

        /// Keys that type text must be combined with Ctrl or Alt, or they would stop working everywhere.
        public static bool Allowed(uint mods, uint vk)
        {
            if ((mods & (Native.MOD_ALT | Native.MOD_CONTROL)) != 0) return true;
            return (vk >= 0x70 && vk <= 0x87) || (vk >= 0xAD && vk <= 0xB3) || (vk >= 0x60 && vk <= 0x6F)
                || (vk >= 0x21 && vk <= 0x24) || vk == 0x2D || vk == 0x13 || vk == 0x91;
        }
    }

    class Settings
    {
        public static readonly string Folder =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GameMusicOverlay");
        static string FilePath => Path.Combine(Folder, "settings.txt");
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "GameMusicOverlay";

        public Dictionary<Act, Combo> Keys = new Dictionary<Act, Combo>
        {
            [Act.Previous] = new Combo(Native.MOD_ALT, 0xDB),
            [Act.Next] = new Combo(Native.MOD_ALT, 0xDD),
            [Act.PlayPause] = new Combo(Native.MOD_ALT, 0xDC),
            [Act.VolumeDown] = new Combo(Native.MOD_ALT, 0xBA),
            [Act.VolumeUp] = new Combo(Native.MOD_ALT, 0xDE),
            [Act.Panel] = new Combo(Native.MOD_ALT, 0xBF),
        };
        public const string Desktop = "Desktop";
        /// Where windows were dragged to, by "Popup.<game>" or "Panel.<game>".
        public Dictionary<string, Spot> Spots = new Dictionary<string, Spot>();
        public Corner Corner = Corner.TopLeft;
        public int Seconds = 3, Size = 100;
        public LookChoice Look = LookChoice.Automatic;
        public bool PopupOnChange = true, Pill = true, Pinned, CheckUpdates = true;
        public PadUse Pad = PadUse.Forza;

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var i = line.IndexOf('=');
                    if (i < 1) continue;
                    string k = line.Substring(0, i), v = line.Substring(i + 1);
                    if (k == "Corner" && Enum.TryParse(v, out Corner c) && Enum.IsDefined(typeof(Corner), c)) s.Corner = c;
                    else if (k == "Look" && Enum.TryParse(v, out LookChoice l) && Enum.IsDefined(typeof(LookChoice), l)) s.Look = l;
                    else if (k == "Controller" && Enum.TryParse(v, out PadUse u) && Enum.IsDefined(typeof(PadUse), u)) s.Pad = u;
                    else if (k == "Size" && int.TryParse(v, out var z)) s.Size = Math.Max(70, Math.Min(130, z));
                    else if (k == "Seconds" && int.TryParse(v, out var n)) s.Seconds = Math.Max(1, Math.Min(10, n));
                    else if (k == "PopupOnChange") s.PopupOnChange = v == "True";
                    else if (k == "Pill") s.Pill = v == "True";
                    else if (k == "Pinned") s.Pinned = v == "True";
                    else if (k == "CheckUpdates") s.CheckUpdates = v == "True";
                    else if (k.StartsWith("Spot."))
                    {
                        var spot = Spot.Read(v);
                        if (spot != null) s.Spots[k.Substring(5)] = spot;
                    }
                    else if (k.StartsWith("Key.") && Enum.TryParse(k.Substring(4), out Act a))
                    {
                        var p = v.Split(',');
                        if (p.Length == 2 && uint.TryParse(p[0], out var m) && uint.TryParse(p[1], out var vk))
                            s.Keys[a] = new Combo(m, vk);
                    }
                }
            }
            catch (Exception e) { Log.Write("Could not read settings", e); }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var lines = new List<string> { "Corner=" + Corner, "Seconds=" + Seconds, "Look=" + Look, "Size=" + Size, "PopupOnChange=" + PopupOnChange, "Pill=" + Pill, "Pinned=" + Pinned, "Controller=" + Pad };
                lines.Add("CheckUpdates=" + CheckUpdates);
                lines.AddRange(Keys.Select(k => $"Key.{k.Key}={k.Value.Mods},{k.Value.Vk}"));
                lines.AddRange(Spots.Select(p => $"Spot.{p.Key}={p.Value}"));
                File.WriteAllLines(FilePath, lines);
            }
            catch (Exception e) { Log.Write("Could not save settings", e); }
        }

        public static bool StartWithWindows
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue(RunName) != null; }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) k.SetValue(RunName, "\"" + typeof(Settings).Assembly.Location + "\" --quiet");
                    else k.DeleteValue(RunName, false);
            }
        }
    }

    static class Log
    {
        public static void Write(string what, Exception e = null)
        {
            try
            {
                Directory.CreateDirectory(Settings.Folder);
                var f = Path.Combine(Settings.Folder, "log.txt");
                if (File.Exists(f) && new FileInfo(f).Length > 200000) File.Delete(f);
                File.AppendAllText(f, $"{DateTime.Now:s} {what} {e}\r\n");
            }
            catch { }
        }
    }
}
