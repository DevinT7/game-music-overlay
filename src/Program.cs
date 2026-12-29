using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace GameMusicOverlay
{
    /// System-wide shortcuts through RegisterHotKey: no keyboard hook, nothing touches the game's process.
    class Hotkeys
    {
        readonly HwndSource window = new HwndSource(new HwndSourceParameters("GameMusicOverlayKeys") { WindowStyle = 0, ParentWindow = new IntPtr(-3) });
        public readonly List<Act> Failed = new List<Act>();
        public event Action<Act> Pressed;

        public Hotkeys()
        {
            window.AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (m == Native.WM_HOTKEY) { handled = true; Pressed?.Invoke((Act)w.ToInt32()); }
                return IntPtr.Zero;
            });
        }

        public void Clear()
        {
            foreach (Act a in Enum.GetValues(typeof(Act))) Native.UnregisterHotKey(window.Handle, (int)a);
        }

        public void Apply(Settings s)
        {
            Clear(); Failed.Clear();
            foreach (var k in s.Keys)
            {
                // Holding a volume key keeps changing the volume; the others fire once per press.
                var repeat = k.Key == Act.VolumeDown || k.Key == Act.VolumeUp ? 0 : Native.MOD_NOREPEAT;
                if (k.Value.Vk != 0 && !Native.RegisterHotKey(window.Handle, (int)k.Key, k.Value.Mods | repeat, k.Value.Vk)) Failed.Add(k.Key);
            }
        }
    }

    class App : Application
    {
        readonly Settings cfg = Settings.Load();
        readonly Media media = new Media();
        Hotkeys keys; Toast toast; Island island; Panel panel; SettingsWindow settings; Forms.NotifyIcon tray;
        readonly Updater updater = new Updater();
        static Mutex running;
        Action balloonClick;
        Version announced;
        int skips;

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--preview") { new App().Preview(args[1]); return; }
            if (args.Length == 2 && args[0] == "--check") { new App().RunCheck(args[1]); return; }
            var first = ClaimRunning();
            using (running)
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "GameMusicOverlay.Show"))
            {
                // Opening the app a second time just shows the panel of the one already running.
                if (!first) { show.Set(); return; }
                var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.DispatcherUnhandledException += (s, e) => { Log.Write("Unexpected", e.Exception); e.Handled = true; };
                app.Startup += async (s, e) => await app.Begin(args);
                ThreadPool.RegisterWaitForSingleObject(show, (o, t) => app.Dispatcher.BeginInvoke(new Action(app.OpenPanel)), null, -1, false);
                app.Run();
            }
        }

        /// False when the app is already running.
        static bool ClaimRunning()
        {
            running = new Mutex(true, "GameMusicOverlay.Running", out var first);
            return first;
        }

        async Task Begin(string[] args)
        {
            var quiet = args.Contains("--quiet");
            Build();
            keys.Apply(cfg);
            var pad = new Pad(cfg);
            pad.Pressed += a => Dispatcher.BeginInvoke(new Action(() => Run(a)));
            pad.Start();
            MakeTray();
            if (args.Contains("--updated")) { Updater.SayStarted(); Tell("Updated to version " + Updater.Current + "."); }
            WatchForUpdates(args.Contains("--update-now"));
            media.Changed += OnMedia;
            try { await media.Start(); }
            catch (Exception e)
            {
                Log.Write("Windows media controls", e);
                Tell("Windows' media controls aren't available, so music can't be controlled.", Forms.ToolTipIcon.Warning);
                return;
            }
            if (keys.Failed.Count > 0)
                Tell("Another app already uses " + string.Join(", ", keys.Failed.Select(a => cfg.Keys[a].ToString())) + ". Change it in Settings.", Forms.ToolTipIcon.Warning);
            island.Update(); island.Start();
            if (!quiet) OpenPanel(); else if (cfg.Pinned && !island.Outside) toast.ShowTrack(media);
        }

        /// Shows a Windows notification. Clicking it runs the action, if there is one.
        void Tell(string text, Forms.ToolTipIcon icon = Forms.ToolTipIcon.None, Action click = null)
        {
            balloonClick = click;
            tray.ShowBalloonTip(8000, "Game Music Overlay", text, icon);
        }

        /// Checks shortly after starting and then every few hours. It only offers a new version; nothing is installed without a click.
        /// "--update-now" installs it straight away, which the update test uses.
        async void WatchForUpdates(bool now)
        {
            try
            {
                if (!now) await Task.Delay(TimeSpan.FromSeconds(15));
                Updater.CleanUp();
                if (now && await updater.Check() && updater.Available != null) { await Update(); return; }
                while (true)
                {
                    if (cfg.CheckUpdates) await updater.Check();
                    if (cfg.CheckUpdates && updater.Available != null && updater.Available != announced)
                    {
                        announced = updater.Available;
                        Tell("Version " + announced + " is available. Click here to update.", Forms.ToolTipIcon.Info, RunUpdate);
                    }
                    await Task.Delay(TimeSpan.FromHours(4));
                }
            }
            catch (Exception e) { Log.Write("Updates", e); }
        }

        /// The update button in Settings and in the menu by the clock: installs what was found, or looks again.
        async void RunUpdate()
        {
            try
            {
                if (updater.Busy) return;
                if (updater.Available != null) { await Update(); return; }
                var ok = await updater.Check();
                if (settings != null) return;   // its button already shows the answer
                if (!ok) Tell("Couldn't check for updates. Try again later.", Forms.ToolTipIcon.Warning);
                else if (updater.Available == null) Tell("Version " + Updater.Current + " is up to date.");
                else Tell("Version " + updater.Available + " is available. Click here to update.", Forms.ToolTipIcon.Info, RunUpdate);
            }
            catch (Exception e) { Log.Write("Updates", e); }
        }

        async Task Update()
        {
            announced = updater.Available;
            if (await updater.Install())
            {
                // Step aside for the new version, and carry on as before if it doesn't start.
                keys.Clear(); tray.Visible = false; panel.FadeOut(); toast.FadeOut(); island.Stop();
                running.Dispose();
                if (await updater.StartNew()) { Shutdown(); return; }
                updater.Undo();
                ClaimRunning();
                keys.Apply(cfg); tray.Visible = true; island.Start();
            }
            Tell("The update didn't work, so you still have version " + Updater.Current + ". Click here to download it yourself.",
                Forms.ToolTipIcon.Warning, () => System.Diagnostics.Process.Start(Updater.Page));
        }

        void Build()
        {
            keys = new Hotkeys();
            keys.Pressed += Run;
            toast = new Toast(cfg);
            panel = new Panel(cfg, media, Run, OpenSettings, () => toast.StartMove(media));
            island = new Island(cfg, media, Run, OpenSettings, () => panel.Up);
            panel.PutAway += () => { if (cfg.Pinned && !island.Outside) toast.ShowTrack(media); island.Check(); };
            island.FrontChanged += () =>
            {
                if (island.Outside) toast.FadeOut();
                else if (cfg.Pinned && !panel.Up) toast.ShowTrack(media);
            };
        }

        /// All the controls: the opened pill or the big panel, whichever fits what is in front.
        void OpenPanel()
        {
            if (panel == null) return;
            toast.FadeOut();
            island.Check();
            if (island.Outside) { panel.FadeOut(); island.Open(); } else { panel.Open(); island.Check(); }
        }

        /// The song in the pill or the popup, whichever fits what is in front.
        void ShowTrack(bool afterPanel = false)
        {
            island.Check();
            if (island.Outside) island.ShowTrack(); else toast.ShowTrack(media, afterPanel);
        }

        void OpenSettings()
        {
            if (settings == null)
            {
                settings = new SettingsWindow(cfg, keys, updater, RunUpdate, () => { panel.FadeOut(); ShowTrack(); }, OpenPanel, Quit);
                settings.Closed += (s, e) => settings = null;
                settings.Show();
            }
            settings.Activate();
        }

        /// Closes everything, including the icon by the clock and the shortcuts.
        void Quit()
        {
            if (tray != null) tray.Visible = false;
            keys.Clear();
            Shutdown();
        }

        void OnMedia(bool newSong)
        {
            island.Update();
            if (panel.Shown) { panel.Update(); return; }
            if (newSong && (cfg.PopupOnChange || skips > 0)) { skips = 0; ShowTrack(); }
            else if (toast.Shown && skips == 0 && !toast.ShowingVolume) toast.Update(media);
        }

        async void Run(Act a)
        {
            try
            {
                if (a == Act.Panel)
                {
                    // Big panel first, the small popup on a second press, and a third puts it away.
                    // A pinned popup stays, so there the key just switches between the two.
                    // Outside a game it opens and closes the pill.
                    if (island.Opened) island.Close();
                    else if (panel.Up) { panel.FadeOut(); if (!island.Outside) toast.ShowTrack(media, true); }
                    else if (toast.Up && toast.AfterPanel && !cfg.Pinned) toast.FadeOut();
                    else OpenPanel();
                    return;
                }
                if (a == Act.VolumeDown || a == Act.VolumeUp)
                {
                    var level = AppVolume.Change(media.ProcessName, v => (float)Math.Round(v + (a == Act.VolumeUp ? 0.05f : -0.05f), 2));
                    if (panel.Shown) panel.SetVolume(level);
                    else if (island.Outside) island.ShowVolume(level);
                    else toast.ShowVolume(media, level);
                    return;
                }
                if (!media.HasTrack) await media.Refresh();
                if (a == Act.PlayPause)
                {
                    await media.Toggle();
                    await Task.Delay(150);
                    await media.Refresh();
                    if (!panel.Shown) ShowTrack();
                    return;
                }
                // The popup appears when the new song arrives. If it never does
                // (for example "previous" restarted the same song), show what is playing.
                skips++;
                if (a == Act.Next) await media.Next(); else await media.Previous();
                await Task.Delay(1200);
                if (skips == 0) return;
                skips = 0;
                if (!panel.Shown) ShowTrack();
            }
            catch (Exception e) { skips = 0; Log.Write(a.ToString(), e); }
        }

        void MakeTray()
        {
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Open panel", null, (s, e) => OpenPanel());
            menu.Items.Add("Settings", null, (s, e) => OpenSettings());
            var update = menu.Items.Add("Check for updates", null, (s, e) => RunUpdate());
            menu.Opening += (s, e) => { update.Text = updater.Available == null ? "Check for updates" : "Update to " + updater.Available; update.Enabled = !updater.Busy; };
            menu.Items.Add("Exit", null, (s, e) => Quit());
            tray = new Forms.NotifyIcon
            {
                Icon = System.Drawing.Icon.ExtractAssociatedIcon(typeof(App).Assembly.Location),
                Text = "Game Music Overlay", ContextMenuStrip = menu, Visible = true,
            };
            tray.BalloonTipClicked += (s, e) => balloonClick?.Invoke();
            tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) OpenPanel(); };
        }

        /// Draws the windows with a sample song and saves pictures of them.
        void Preview(string folder)
        {
            Build();
            var art = new DrawingVisual();
            using (var d = art.RenderOpen())
                d.DrawRectangle(new LinearGradientBrush(Colors.OrangeRed, Colors.MediumPurple, 45), null, new Rect(0, 0, 160, 160));
            var bmp = new RenderTargetBitmap(160, 160, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(art);
            Startup += async (s, e) =>
            {
                try
                {
                    foreach (var look in new[] { LookChoice.Standard, LookChoice.Forza, LookChoice.Fortnite, LookChoice.Swing, LookChoice.Minecraft, LookChoice.F1 })
                    {
                        cfg.Look = look;
                        var n = look.ToString().ToLowerInvariant() + "-";
                        media.Fake("A sample song with quite a long title that is cut", "Sample Artist", bmp, true);
                        toast.ShowTrack(media); await Save(toast, folder, n + "popup");
                        toast.ShowVolume(media, 0.65f); await Save(toast, folder, n + "volume");
                        toast.StartMove(media); await Save(toast, folder, n + "move"); toast.FadeOut();
                        panel.Open(); panel.SetVolume(0.65f); await Save(panel, folder, n + "panel");
                        media.Fake("Paused song", "Sample Artist", bmp, false); toast.ShowTrack(media); await Save(toast, folder, n + "paused");
                    }
                    panel.Update(); panel.SetVolume(0); await Save(panel, folder, "paused-panel");
                    media.Fake("", "", null, false); toast.ShowTrack(media); await Save(toast, folder, "nothing");
                    cfg.Look = LookChoice.Automatic;
                    OpenSettings();
                    foreach (var tab in settings.Tabs) { settings.Turn(tab); await Save(settings, folder, "settings-" + tab.ToLowerInvariant()); }
                }
                catch (Exception x) { File.WriteAllText(System.IO.Path.Combine(folder, "error.txt"), x.ToString()); }
                Shutdown();
            };
            Run();
        }

        static async Task Save(Window w, string folder, string name)
        {
            await Task.Delay(700);
            var v = (FrameworkElement)w.Content;
            var r = new RenderTargetBitmap((int)(w.ActualWidth * 2), (int)(w.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
            r.Render(v);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(r));
            using (var f = File.Create(System.IO.Path.Combine(folder, name + ".png"))) enc.Save(f);
        }

        /// Read-only check of this PC: writes what the app can see and does not touch playback.
        void RunCheck(string file)
        {
            var o = new List<string>();
            Startup += async (s, e) =>
            {
                try
                {
                    keys = new Hotkeys(); keys.Apply(cfg);
                    o.Add("Shortcuts free: " + (keys.Failed.Count == 0 ? "all" : "taken: " + string.Join(", ", keys.Failed)));
                    keys.Clear();
                    try { o.Add("Controllers: " + Pad.Count()); } catch (Exception x) { o.Add("Controllers: can't read them, " + x.Message); }
                    await media.Start();
                    o.Add("Media controls: ok");
                    o.Add($"App: {media.AppId}; has song: {media.HasTrack}; art: {media.Art != null}; playing: {media.Playing}; can seek: {media.CanSeek}; shuffle: {media.CanShuffle}; repeat: {media.CanRepeat}; length: {media.Length}");
                    o.Add("Volume of " + media.ProcessName + ": " + (AppVolume.Get(media.ProcessName)?.ToString() ?? "no sound session"));
                }
                catch (Exception x) { o.Add("FAILED " + x); }
                File.WriteAllLines(file, o);
                Shutdown();
            };
            Run();
        }
    }
}
