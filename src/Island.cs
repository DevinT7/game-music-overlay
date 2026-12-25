using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace GameMusicOverlay
{
    /// A black shape whose corners stay round at every size on the way from one to another.
    class Blob : FrameworkElement
    {
        static readonly Brush Fill = Look.B("#FF000000");
        static readonly Pen Edge = new Pen(Look.Line, 1);   // black on a dark window needs one to be seen
        readonly double radius;
        public Blob(double radius) { this.radius = radius; Edge.Freeze(); }

        protected override void OnRender(DrawingContext d)
        {
            if (ActualWidth < 2 || ActualHeight < 2) return;
            var r = Math.Min(radius, Math.Min(ActualWidth, ActualHeight) / 2) - 0.5;
            d.DrawRoundedRectangle(Fill, Edge, new Rect(0.5, 0.5, ActualWidth - 1, ActualHeight - 1), r, r);
        }
        protected override void OnRenderSizeChanged(SizeChangedInfo i) { base.OnRenderSizeChanged(i); InvalidateVisual(); }
    }

    /// Four small bars that dance while music plays, and rest as dots while it's paused.
    class Waves : StackPanel
    {
        const double Tall = 12, Low = 0.25;
        static readonly double[] Highest = { 0.65, 1, 0.8, 0.55 }, Seconds = { 0.42, 0.35, 0.5, 0.38 };
        bool playing;

        public Waves()
        {
            Orientation = Orientation.Horizontal; Height = Tall; VerticalAlignment = VerticalAlignment.Center;
            foreach (var _ in Highest)
                Children.Add(new Border
                {
                    Width = 2.5, Height = Tall * Low, CornerRadius = new CornerRadius(1.25), Margin = new Thickness(1, 0, 1, 0), VerticalAlignment = VerticalAlignment.Center,
                });
            // Never left running while hidden.
            IsVisibleChanged += (s, e) => Dance();
        }

        public void Set(Brush color, bool on)
        {
            foreach (Border b in Children) b.Background = color;
            if (on == playing) return;
            playing = on;
            Dance();
        }

        void Dance()
        {
            for (var i = 0; i < Children.Count; i++)
            {
                DoubleAnimation a = null;
                if (playing && IsVisible)
                {
                    a = new DoubleAnimation(Tall * Low, Tall * Highest[i], TimeSpan.FromSeconds(Seconds[i]))
                        { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
                    Timeline.SetDesiredFrameRate(a, 20);
                }
                ((Border)Children[i]).BeginAnimation(HeightProperty, a);
            }
        }
    }

    /// Outside games: a small pill at the top center. It opens under the mouse to show all the controls, and gets
    /// wider for a moment to name a new song. Hidden while a game or another full-screen app is in front.
    class Island : Window
    {
        enum Size { Rest, Tell, Open }

        // The pill is low enough to stay inside a browser's row of tabs.
        const double Gap = 4, Low = 24, RestWidth = 80, TellWidth = 236, OpenWidth = 280, OpenHeight = 164, Side = 16, Above = 14, Art = 44, SmallArt = 16;
        const double OpenAfter = 0.09, CloseAfter = 0.3, Untouched = 15;

        readonly Settings cfg;
        readonly Media media;
        readonly Func<bool> panelUp;
        readonly Grid body = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Width = RestWidth, Height = Low + Gap };
        readonly ScaleTransform zoom = new ScaleTransform(1, 1), artSize = new ScaleTransform(SmallArt / Art, SmallArt / Art);
        readonly TranslateTransform artPlace = new TranslateTransform(5, Gap + 4);
        readonly FrameworkElement pill, card;
        readonly ArtView art = new ArtView(Art, 10, true);
        readonly TextBlock told = Look.Label(12, Look.Text, true), sub = Look.Label(12, Look.Dim),
            now = Look.Label(10.5, Look.Dim), length = Look.Label(10.5, Look.Dim), percent = Look.Label(10.5, Look.Dim);
        readonly Marquee title = new Marquee(Look.Label(14, Look.Text, true));
        readonly Waves waves = new Waves { Margin = new Thickness(8, 0, 0, 0) };
        readonly Bar loud = new Bar(4, 4, 2, Look.Track) { Width = 90, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly Bar seek = new Bar(4, 18, 2, Look.Track), volume = new Bar(3, 18, 1.5, Look.Track);
        readonly System.Windows.Shapes.Path playIcon = Look.Icon(Look.Play, 12, Look.Dark),
            shuffleIcon = Look.Icon(Look.Shuffle, 13), repeatIcon = Look.Icon(Look.Repeat, 13), speakerIcon = Look.Icon(Look.Speaker, 12, Look.Dim);
        Border shuffle, repeat;
        readonly DispatcherTimer watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.4) },
            hover = new DispatcherTimer(), done = new DispatcherTimer(), second = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.5) };
        Size size = Size.Rest;
        bool leaving, showsVolume;

        /// No game or other full-screen app is in front, so the pill is used instead of the popup.
        public bool Outside { get; private set; }
        public event Action FrontChanged;

        public Island(Settings cfg, Media media, Action<Act> run, Action openSettings, Func<bool> panelUp)
        {
            this.cfg = cfg; this.media = media; this.panelUp = panelUp;
            Title = "Game Music Overlay pill";
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            SizeToContent = SizeToContent.WidthAndHeight; FontFamily = Look.Font; Opacity = 0;

            pill = Pill(); card = Card(run, () => { Close(); openSettings(); }); told.Opacity = 0;
            // On a canvas, or it would be cut off at the height of the pill before it is made smaller.
            var free = new Canvas { IsHitTestVisible = false };
            free.Children.Add(art);
            art.RenderTransform = new TransformGroup { Children = { artSize, artPlace } };
            // Nearly invisible, but it lets the mouse find the pill at the very edge of the screen too.
            body.Background = Look.B("#01000000");
            body.Children.Add(new Blob(24) { Margin = new Thickness(0, Gap, 0, 0) });
            foreach (var x in new[] { pill, card, free }) body.Children.Add(x);
            // Wider than the card, because it swings a little when it opens.
            var room = new Grid { Width = OpenWidth + 40, Height = Gap + OpenHeight + 12, LayoutTransform = zoom };
            room.Children.Add(body);
            Content = room;

            body.MouseEnter += (s, e) => Soon(OpenAfter);
            body.MouseLeave += (s, e) => Soon(CloseAfter);
            hover.Tick += (s, e) =>
            {
                hover.Stop();
                if (body.IsMouseOver || seek.Dragging || volume.Dragging) Become(Size.Open);
                else if (size == Size.Open) Become(Size.Rest);
            };
            PreviewMouseWheel += (s, e) => { e.Handled = true; run(e.Delta > 0 ? Act.VolumeUp : Act.VolumeDown); };
            done.Tick += (s, e) => { done.Stop(); showsVolume = false; Fill(); if (size == Size.Tell) Become(Size.Rest); };
            second.Tick += (s, e) => Progress();
            watch.Tick += (s, e) => Check();
        }

        public void Start() { Outside = Theme.Outside(cfg); watch.Start(); Check(); }

        public bool Opened => size == Size.Open;

        /// Opens it without the mouse. It closes by itself unless the mouse comes, and then when the mouse leaves.
        public void Open() { Become(Size.Open); Check(); Soon(Untouched); }
        public new void Close() { hover.Stop(); Become(Size.Rest); }

        void Soon(double seconds) { hover.Stop(); hover.Interval = TimeSpan.FromSeconds(seconds); hover.Start(); }

        /// The small layer: moving bars, and for a moment the song or the volume.
        FrameworkElement Pill()
        {
            var right = new Grid();
            right.Children.Add(waves); right.Children.Add(loud);
            DockPanel.SetDock(right, Dock.Right);
            var d = new DockPanel { Margin = new Thickness(28, Gap, 10, 0), IsHitTestVisible = false };
            d.Children.Add(right); d.Children.Add(told);
            return d;
        }

        /// The opened layer: the song and all the controls.
        FrameworkElement Card(Action<Act> run, Action openSettings)
        {
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
            sub.Margin = new Thickness(0, 2, 0, 0);
            text.Children.Add(title); text.Children.Add(sub);
            var gear = Look.Button(Look.Icon(Look.Sliders, 12, Look.Dim), 28, 28, 14, "Settings", openSettings);
            gear.VerticalAlignment = VerticalAlignment.Top; gear.Margin = new Thickness(0, -3, -7, 0);
            DockPanel.SetDock(gear, Dock.Right);
            var head = new DockPanel { Height = Art, Margin = new Thickness(Art + 12, 0, 0, 0) };
            head.Children.Add(gear); head.Children.Add(text);

            length.HorizontalAlignment = percent.HorizontalAlignment = HorizontalAlignment.Right;
            seek.Moving += v => now.Text = Panel.Time(TimeSpan.FromTicks((long)(media.Length.Ticks * v)));
            seek.Picked += v => { Soon(CloseAfter); Panel.Try("Seek", media.Seek(TimeSpan.FromTicks((long)(media.Length.Ticks * v)))); };
            var line = Row(new Border { Width = 34, Child = now }, new Border { Width = 34, Child = length }, seek);
            line.Margin = new Thickness(0, 9, 0, 5);

            shuffle = Look.Button(shuffleIcon, 30, 30, 15, "Shuffle", () => Panel.Try("Shuffle", media.ToggleShuffle()));
            repeat = Look.Button(repeatIcon, 30, 30, 15, "Repeat", () => Panel.Try("Repeat", media.ToggleRepeat()));
            var play = Look.Button(playIcon, 36, 36, 18, "Play or pause", () => run(Act.PlayPause));
            play.Background = Look.Text;
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var b in new[] {
                shuffle, Look.Button(Look.Icon(Look.Prev, 12), 32, 32, 16, "Previous", () => run(Act.Previous)),
                play, Look.Button(Look.Icon(Look.Next, 12), 32, 32, 16, "Next", () => run(Act.Next)), repeat })
            {
                b.Margin = new Thickness(5, 0, 5, 0);
                buttons.Children.Add(b);
            }

            var speaker = Look.Button(speakerIcon, 28, 28, 14, "Mute the music", () => SetVolume(AppVolume.Mute(media.ProcessName)));
            speaker.Margin = new Thickness(-6, 0, 12, 0);
            volume.Moving += v => ShowLevel(AppVolume.Change(media.ProcessName, _ => (float)v));
            volume.Picked += v => Soon(CloseAfter);
            var foot = Row(speaker, new Border { Width = 34, Child = percent }, volume);
            foot.Margin = new Thickness(0, 4, 0, 0);

            var all = new StackPanel();
            foreach (var x in new UIElement[] { head, line, buttons, foot }) all.Children.Add(x);
            return new Border
            {
                Width = OpenWidth, Height = OpenHeight, Padding = new Thickness(Side, Above, Side, 0), Margin = new Thickness(0, Gap, 0, 0), Child = all,
                VerticalAlignment = VerticalAlignment.Top, Opacity = 0, Visibility = Visibility.Collapsed,
            };
        }

        /// A bar with something at each end.
        static DockPanel Row(UIElement left, UIElement right, UIElement bar)
        {
            DockPanel.SetDock(right, Dock.Right);
            var d = new DockPanel();
            foreach (var x in new[] { left, right, bar }) d.Children.Add(x);
            return d;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            OverlayWindow.NeverFocus(this, false);
        }

        /// Fills in the song.
        public void Update()
        {
            art.Set(media); waves.Set(media.Colors.Accent, media.Playing);
            seek.Fill = media.Colors.Accent; seek.IsHitTestVisible = media.CanSeek;
            title.Text = media.HasTrack ? media.Title : "No music playing";
            playIcon.Data = Geometry.Parse(media.Playing ? Look.Pause : Look.Play);
            playIcon.Margin = new Thickness(media.Playing ? 0 : 2, 0, 0, 0);
            Look.Switch(shuffle, shuffleIcon, media.Shuffle, media.CanShuffle, Look.Text, Look.Dark);
            Look.Switch(repeat, repeatIcon, media.Repeat, media.CanRepeat, Look.Text, Look.Dark);
            Fill(); Progress(); Check();
        }

        void Fill()
        {
            loud.Visibility = showsVolume ? Visibility.Visible : Visibility.Collapsed;
            waves.Visibility = showsVolume ? Visibility.Collapsed : Visibility.Visible;
            if (showsVolume) return;
            told.Inlines.Clear();
            told.Inlines.Add(new Run(media.HasTrack ? media.Title : "No music playing"));
            if (media.HasTrack && media.Artist != "") told.Inlines.Add(new Run("  " + media.Artist) { Foreground = Look.Dim, FontWeight = FontWeights.Normal });
            sub.Text = media.HasTrack ? media.Artist : "Start a song in Spotify first";
        }

        void Progress()
        {
            if (seek.Dragging) return;
            now.Text = Panel.Time(media.Position); length.Text = Panel.Time(media.Length);
            seek.Set(media.Length.Ticks > 0 ? (double)media.Position.Ticks / media.Length.Ticks : 0);
        }

        public void SetVolume(float? level) { volume.Set(level ?? 0); ShowLevel(level); }

        void ShowLevel(float? level)
        {
            percent.Text = level == null ? "" : $"{Math.Round(level.Value * 100)}%";
            speakerIcon.Data = Geometry.Parse(level == 0 ? Look.Muted : Look.Speaker);
        }

        /// Asked in the background, because Windows can take a moment and the pill is opening meanwhile.
        async void FindVolume()
        {
            var app = media.ProcessName;
            SetVolume(await System.Threading.Tasks.Task.Run(() => AppVolume.Get(app)));
        }

        /// Names the song for a moment.
        public void ShowTrack() { showsVolume = false; Update(); Tell(cfg.Seconds); }

        public void ShowVolume(float? level)
        {
            Update();
            SetVolume(level);
            if (Opened) return;
            showsVolume = true;
            Fill();
            told.Text = level == null ? "Play a song first" : $"Volume {Math.Round(level.Value * 100)}%";
            loud.Fill = media.Colors.Accent; loud.Set(level ?? 0);
            Tell(1.5);
        }

        void Tell(double seconds)
        {
            done.Stop(); done.Interval = TimeSpan.FromSeconds(seconds); done.Start();
            if (size == Size.Rest) Become(Size.Tell);
            Check();
        }

        static void Run(IAnimatable what, DependencyProperty p, double to, double seconds, IEasingFunction ease = null, double wait = 0) =>
            what.BeginAnimation(p, new DoubleAnimation(to, TimeSpan.FromSeconds(seconds)) { EasingFunction = ease, BeginTime = TimeSpan.FromSeconds(wait) });

        void Become(Size to)
        {
            if (to == size) return;
            var closing = to == Size.Rest;
            size = to;
            var open = to == Size.Open;
            var time = closing ? 0.28 : 0.38;
            IEasingFunction ease = closing ? (IEasingFunction)new CubicEase { EasingMode = EasingMode.EaseInOut } : new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 };
            Run(body, WidthProperty, open ? OpenWidth : to == Size.Tell ? TellWidth : RestWidth, time, ease);
            Run(body, HeightProperty, Gap + (open ? OpenHeight : Low), time, ease);
            var part = open ? 1 : SmallArt / Art;
            Run(artSize, ScaleTransform.ScaleXProperty, part, time, ease); Run(artSize, ScaleTransform.ScaleYProperty, part, time, ease);
            Run(artPlace, TranslateTransform.XProperty, open ? Side : 5, time, ease); Run(artPlace, TranslateTransform.YProperty, Gap + (open ? Above : 4), time, ease);
            Run(pill, OpacityProperty, open ? 0 : 1, open ? 0.08 : 0.16, null, open ? 0 : 0.1);
            Run(told, OpacityProperty, to == Size.Tell ? 1 : 0, 0.12, null, to == Size.Tell ? 0.12 : 0);
            second.IsEnabled = open;
            if (open) { Progress(); FindVolume(); card.Visibility = Visibility.Visible; Run(card, OpacityProperty, 1, 0.18, null, 0.12); return; }
            title.Restart();
            var gone = new DoubleAnimation(0, TimeSpan.FromSeconds(0.09));
            gone.Completed += (s, e) => { if (size != Size.Open) card.Visibility = Visibility.Collapsed; };
            card.BeginAnimation(OpacityProperty, gone);
        }

        /// Shows or hides the pill for what is in front, and keeps it in its place.
        public void Check()
        {
            var outside = Theme.Outside(cfg);
            if (outside != Outside) { Outside = outside; FrontChanged?.Invoke(); }
            if (!watch.IsEnabled) return;
            var want = outside && !panelUp() && (media.HasTrack || size != Size.Rest);
            if (want && (!IsVisible || leaving)) Appear();
            else if (!want && IsVisible && !leaving) Leave();
            if (want) Place();
        }

        void Appear()
        {
            leaving = false;
            if (!IsVisible) Show();
            Run(this, OpacityProperty, 1, 0.12);
        }

        void Leave()
        {
            leaving = true;
            var a = new DoubleAnimation(0, TimeSpan.FromSeconds(0.1));
            a.Completed += (s, e) => { if (!leaving) return; leaving = false; Hide(); if (size != Size.Rest) Become(Size.Rest); };
            BeginAnimation(OpacityProperty, a);
        }

        /// For good, before the app is replaced by a new version. Start brings it back.
        public void Stop() { watch.Stop(); if (IsVisible) Leave(); }

        void Place()
        {
            var m = Native.ActiveMonitor();
            zoom.ScaleX = zoom.ScaleY = cfg.Size / 100.0;
            UpdateLayout();
            var wide = (int)(ActualWidth * PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11);
            Native.PlaceOnTop(new WindowInteropHelper(this).Handle, m.Left + (m.Right - m.Left - wide) / 2, m.Top);
        }
    }
}
