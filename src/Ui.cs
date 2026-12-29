using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace GameMusicOverlay
{
    /// A blurred copy of the album art and its strongest colour, worked out once per song.
    class ArtColors
    {
        public static readonly ArtColors None = new ArtColors();
        public BitmapSource Blurred;
        public Brush Accent = Look.Text;

        public static ArtColors From(BitmapSource art)
        {
            if (art == null) return None;
            try
            {
                const int N = 24;
                var small = new FormatConvertedBitmap(
                    new TransformedBitmap(art, new ScaleTransform((double)N / art.PixelWidth, (double)N / art.PixelHeight)), PixelFormats.Bgr32, null, 0);
                int w = small.PixelWidth, h = small.PixelHeight;
                var px = new byte[w * h * 4];
                small.CopyPixels(px, w * 4, 0);

                double r = 0, g = 0, b = 0, total = 0;
                for (int i = 0; i < px.Length; i += 4)
                {
                    double max = Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])), min = Math.Min(px[i], Math.Min(px[i + 1], px[i + 2]));
                    var weight = max == 0 ? 0 : Math.Pow((max - min) / max, 2) * max / 255;
                    b += px[i] * weight; g += px[i + 1] * weight; r += px[i + 2] * weight; total += weight;
                }
                var c = new ArtColors();
                // Greyscale covers keep the white accent.
                if (total > w * h * 0.02)
                {
                    r /= total; g /= total; b /= total;
                    // Lighten dark colours until they stand out on the dark card.
                    var light = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                    var mix = light < 150 ? (150 - light) / (255 - light) : 0;
                    byte Up(double v) => (byte)(v + (255 - v) * mix);
                    c.Accent = new SolidColorBrush(Color.FromRgb(Up(r), Up(g), Up(b)));
                    c.Accent.Freeze();
                }
                for (int pass = 0; pass < 3; pass++) px = Blur(Blur(px, w, h, 1, 0), w, h, 0, 1);
                c.Blurred = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, w * 4);
                c.Blurred.Freeze();
                return c;
            }
            catch (Exception e) { Log.Write("Art colours", e); return None; }
        }

        static byte[] Blur(byte[] src, int w, int h, int dx, int dy)
        {
            var dst = new byte[src.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    for (int ch = 0; ch < 3; ch++)
                    {
                        int sum = 0;
                        for (int k = -3; k <= 3; k++)
                        {
                            int sx = Math.Max(0, Math.Min(w - 1, x + k * dx)), sy = Math.Max(0, Math.Min(h - 1, y + k * dy));
                            sum += src[(sy * w + sx) * 4 + ch];
                        }
                        dst[(y * w + x) * 4 + ch] = (byte)(sum / 7);
                    }
            return dst;
        }
    }

    static class Look
    {
        public static Brush B(string hex) { var b = (Brush)new BrushConverter().ConvertFromString(hex); b.Freeze(); return b; }
        /// Fades from one colour at the top to another at the bottom.
        public static Brush Down(string top, string bottom)
        {
            var b = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(top), (Color)ColorConverter.ConvertFromString(bottom), 90);
            b.Freeze();
            return b;
        }
        public static readonly Brush Card = B("#FF15161A"), Shade = B("#78101114"), Line = B("#24FFFFFF"), Text = B("#FFFFFF"),
            Dim = B("#C4C7CE"), Track = B("#40FFFFFF"), Hover = B("#24FFFFFF"), Art = B("#2A2C33"), Dark = B("#15161A"), Veil = B("#99000000");
        public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI");

        public const string Play = "M0,0.8 Q0,-0.4 1.1,0.2 L12.2,6.3 Q13.3,7 12.2,7.7 L1.1,13.8 Q0,14.4 0,13.2 Z",
            Pause = "M1,0 H3 Q4,0 4,1 V13 Q4,14 3,14 H1 Q0,14 0,13 V1 Q0,0 1,0 Z M9,0 H11 Q12,0 12,1 V13 Q12,14 11,14 H9 Q8,14 8,13 V1 Q8,0 9,0 Z",
            Next = "M0,0.8 Q0,-0.4 1,0.3 L9,6.3 Q9.8,7 9,7.7 L1,13.7 Q0,14.4 0,13.2 Z M10.6,0 H12.4 V14 H10.6 Z",
            Prev = "M12.4,0.8 Q12.4,-0.4 11.4,0.3 L3.4,6.3 Q2.6,7 3.4,7.7 L11.4,13.7 Q12.4,14.4 12.4,13.2 Z M0,0 H1.8 V14 H0 Z",
            Speaker = "M0,4 H3 L7,0 V14 L3,10 H0 Z M9,4 L10.4,3 A6,6 0 0 1 10.4,11 L9,10 A4.4,4.4 0 0 0 9,4 Z",
            Muted = "M0,4 H3 L7,0 V14 L3,10 H0 Z M9.4,4.8 L10.4,3.8 L12.4,5.8 L14.4,3.8 L15.4,4.8 L13.4,6.8 L15.4,8.8 L14.4,9.8 L12.4,7.8 L10.4,9.8 L9.4,8.8 L11.4,6.8 Z",
            Shuffle = "M0,3 H3.4 C6.8,3 7.4,9.6 10.6,9.6 H12 V7.6 L15.6,10.4 L12,13.2 V11.2 H10.6 C6.4,11.2 6,4.6 3.4,4.6 H0 Z M0,9.6 H3.4 C4.4,9.6 5,8.9 5.6,7.9 L6.5,9.3 C5.7,10.4 4.8,11.2 3.4,11.2 H0 Z M7.4,4.9 C8.2,3.8 9.2,3 10.6,3 H12 V1 L15.6,3.8 L12,6.6 V4.6 H10.6 C9.6,4.6 8.9,5.4 8.3,6.3 Z",
            Repeat = "M0,7 V5.6 A3.2,3.2 0 0 1 3.2,2.4 H11.4 V0.2 L15,3.2 L11.4,6.2 V4 H3.2 A1.6,1.6 0 0 0 1.6,5.6 V7 Z M15.6,7 V8.4 A3.2,3.2 0 0 1 12.4,11.6 H4.2 V13.8 L0.6,10.8 L4.2,7.8 V10 H12.4 A1.6,1.6 0 0 0 14,8.4 V7 Z",
            Move = "M7,0 L9.6,2.8 H7.7 V6.3 H11.2 V4.4 L14,7 L11.2,9.6 V7.7 H7.7 V11.2 H9.6 L7,14 L4.4,11.2 H6.3 V7.7 H2.8 V9.6 L0,7 L2.8,4.4 V6.3 H6.3 V2.8 H4.4 Z",
            Close = "M0,1 L1,0 L5,4 L9,0 L10,1 L6,5 L10,9 L9,10 L5,6 L1,10 L0,9 L4,5 Z",
            Sliders = "M0,2.4 H7 V3.8 H0 Z M11,2.4 H14 V3.8 H11 Z M9,1 A2.1,2.1 0 1 1 8.99,1 Z M0,9.4 H3 V10.8 H0 Z M7,9.4 H14 V10.8 H7 Z M5,8 A2.1,2.1 0 1 1 4.99,8 Z",
            Note = "M4,0 L14,-2 V10 A3,2.4 0 1 1 12,8 V2.6 L6,3.8 V12 A3,2.4 0 1 1 4,10 Z";

        public static Path Icon(string data, double width = double.NaN, Brush fill = null) => new Path
        {
            Data = Geometry.Parse(data), Fill = fill ?? Text, Stretch = double.IsNaN(width) ? Stretch.None : Stretch.Uniform, Width = width,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
        };

        public static TextBlock Label(double size, Brush color, bool bold = false) => new TextBlock
        {
            FontSize = size, Foreground = color, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
        };

        /// A button for something that is on or off, like shuffle. Dim when the player doesn't offer it.
        public static void Switch(Border button, Path icon, bool on, bool can, Brush main, Brush ink, Brush off = null)
        {
            button.Background = on ? main : Brushes.Transparent; icon.Fill = on ? ink : off ?? Text;
            button.IsEnabled = can; button.Opacity = can ? 1 : 0.35;
        }

        /// Button that lights up under the mouse and dips when pressed.
        public static Border Button(UIElement content, double width, double height, double radius, string tip, Action click)
        {
            var scale = new ScaleTransform(1, 1);
            void To(double v)
            {
                var a = new DoubleAnimation(v, TimeSpan.FromMilliseconds(90));
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, a); scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            }
            var light = new Border { CornerRadius = new CornerRadius(radius), Background = Hover, Opacity = 0, IsHitTestVisible = false };
            var g = new Grid();
            g.Children.Add(light); g.Children.Add(content);
            var b = new Border
            {
                Width = width, Height = height, CornerRadius = new CornerRadius(radius), Background = Brushes.Transparent,
                Child = g, Cursor = Cursors.Hand, ToolTip = tip, RenderTransform = scale, RenderTransformOrigin = new Point(0.5, 0.5),
            };
            b.MouseEnter += (s, e) => light.Opacity = 1;
            b.MouseLeave += (s, e) => { light.Opacity = 0; To(1); };
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; To(0.9); };
            b.MouseLeftButtonUp += (s, e) => { To(1); click(); };
            return b;
        }
    }

    /// Album art with rounded corners, or a music note when there is none. Dims with a pause sign while paused.
    class ArtView : Border
    {
        readonly UIElement note;
        readonly Border veil;
        public ArtView(double size, double radius, bool showsPause)
        {
            Width = Height = size; CornerRadius = new CornerRadius(radius); Background = Look.Art;
            VerticalAlignment = VerticalAlignment.Center;
            note = Look.Icon(Look.Note, size * 0.3, Look.Dim);
            veil = new Border { CornerRadius = CornerRadius, Background = Look.Veil, Child = Look.Icon(Look.Pause), Visibility = Visibility.Collapsed };
            var g = new Grid(); g.Children.Add(note);
            if (showsPause) g.Children.Add(veil);
            Child = g;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        }
        public void Set(Media m)
        {
            Background = m.Art == null ? Look.Art : new ImageBrush(m.Art) { Stretch = Stretch.UniformToFill };
            note.Visibility = m.Art == null && (m.Playing || !m.HasTrack) ? Visibility.Visible : Visibility.Collapsed;
            veil.Visibility = m.HasTrack && !m.Playing ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// A flat block with an outline, light along the top and left and dark along the bottom and right, like the buttons
    /// and slots in Minecraft. Turned round it looks pressed in, and without a fill it frames what is under it.
    class BevelBox : FrameworkElement
    {
        static readonly Brush Light = Look.B("#FFFFFF"), Soft = Look.B("#AAAAAA"), Dark = Look.B("#555555"), Black = Look.B("#000000");
        readonly Brush fill, first, second;
        readonly double edge, outline;
        public BevelBox(Brush fill, double edge = 4, double outline = 0, bool soft = false, bool pressed = false)
        {
            this.fill = fill; this.edge = edge; this.outline = outline; IsHitTestVisible = false;
            var light = soft ? Soft : Light;
            first = pressed ? Dark : light; second = pressed ? light : Dark;
        }

        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight, e = edge, o = outline;
            if (w <= 2 * (e + o) || h <= 2 * (e + o)) return;
            if (o > 0) d.DrawRectangle(Black, null, new Rect(0, 0, w, h));
            double r = w - o, b = h - o;
            if (fill != null) d.DrawRectangle(fill, null, new Rect(o, o, r - o, b - o));
            Shape(d, first, new Point(o, o), new Point(r, o), new Point(r - e, o + e), new Point(o + e, o + e), new Point(o + e, b - e), new Point(o, b));
            Shape(d, second, new Point(r, o), new Point(r, b), new Point(o, b), new Point(o + e, b - e), new Point(r - e, b - e), new Point(r - e, o + e));
        }

        static void Shape(DrawingContext d, Brush fill, params Point[] points)
        {
            var g = new StreamGeometry();
            using (var s = g.Open())
            {
                s.BeginFigure(points[0], true, true);
                s.PolyLineTo(points.Skip(1).ToList(), false, false);
            }
            g.Freeze();
            d.DrawGeometry(fill, null, g);
        }
    }

    /// A card with the top right and bottom left corners cut off, a thin outline and a stripe down the left side.
    class CutCard : FrameworkElement
    {
        readonly Theme theme;
        readonly bool outline;   // only a bright line around it
        public CutCard(Theme theme, bool outline = false) { this.theme = theme; this.outline = outline; }

        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight, c = theme.Cut;
            if (w < c * 3 || h < c * 3) return;
            var g = new StreamGeometry();
            using (var s = g.Open())
            {
                s.BeginFigure(new Point(0.5, 0.5), true, true);
                s.PolyLineTo(new[] { new Point(w - c, 0.5), new Point(w - 0.5, c), new Point(w - 0.5, h - 0.5), new Point(c, h - 0.5), new Point(0.5, h - c) }, true, false);
            }
            g.Freeze();
            if (outline) { d.DrawGeometry(null, new Pen(Look.Text, 2), g); return; }
            d.DrawGeometry(theme.Card, new Pen(theme.Edge, 1), g);
            d.DrawRectangle(theme.Stripe, null, new Rect(0, 0, 4, h - c));
        }
    }

    /// A dark card in a thick frame that is open on the left, like the lap timer in F1 25. The frame goes round the bottom
    /// too when closed. Otherwise the card ends in a glowing line.
    class FrameCard : FrameworkElement
    {
        public const double Edge = 6;
        readonly Theme theme;
        readonly bool closed;
        Brush line, glow;
        public FrameCard(Theme theme, bool closed) { this.theme = theme; this.closed = closed; }

        public Brush Glow
        {
            set
            {
                line = value;
                var c = ((SolidColorBrush)value).Color;
                glow = new LinearGradientBrush(Color.FromArgb(0, c.R, c.G, c.B), Color.FromArgb(150, c.R, c.G, c.B), 90);
                glow.Freeze();
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight, r = theme.Radius, e = Edge;
            if (w < 2 * r || h < 2 * r) return;
            d.DrawGeometry(theme.Edge, null, Shape(w, 0, h, r, closed));
            d.DrawGeometry(theme.Card, null, Shape(w - e, e, closed ? h - e : h, r - e, closed));
            if (closed || line == null) return;
            d.DrawRectangle(glow, null, new Rect(0, h - 16, w - e, 13));
            d.DrawRectangle(line, null, new Rect(0, h - 3, w - e, 3));
        }

        /// From the left edge to the given right edge, with the top right corner rounded, and the bottom right one if asked.
        public static Geometry Shape(double right, double top, double bottom, double radius, bool both)
        {
            var g = new StreamGeometry();
            using (var s = g.Open())
            {
                var round = new Size(radius, radius);
                s.BeginFigure(new Point(0, top), true, true);
                s.LineTo(new Point(right - radius, top), false, false);
                s.ArcTo(new Point(right, top + radius), round, 0, false, SweepDirection.Clockwise, false, false);
                if (both)
                {
                    s.LineTo(new Point(right, bottom - radius), false, false);
                    s.ArcTo(new Point(right - radius, bottom), round, 0, false, SweepDirection.Clockwise, false, false);
                }
                else s.LineTo(new Point(right, bottom), false, false);
                s.LineTo(new Point(0, bottom), false, false);
            }
            g.Freeze();
            return g;
        }
    }

    /// Ring of small ticks, open at the bottom, that fills from yellow to green, like the battery gauge in F1 25.
    class Gauge : FrameworkElement
    {
        public static readonly Brush Full = Look.B("#5EE04A");
        const int Ticks = 58;
        const double Start = 215, Step = 5;   // degrees, clockwise from the top
        static readonly Pen Off = Line(Color.FromRgb(0x3A, 0x3F, 0x4D));
        static readonly Pen[] On = Enumerable.Range(0, Ticks).Select(i => Line(Blend((double)i / (Ticks - 1)))).ToArray();
        int lit;
        public Gauge() { IsHitTestVisible = false; }

        static Color Blend(double v)
        {
            byte Mix(int a, int b) => (byte)(a + (b - a) * v);
            return Color.FromRgb(Mix(0xD8, 0x5E), Mix(0xF2, 0xE0), Mix(0x3A, 0x4A));
        }
        static Pen Line(Color c) { var p = new Pen(new SolidColorBrush(c), 2.6); p.Freeze(); return p; }

        public void Set(double v)
        {
            var now = (int)Math.Round(Math.Max(0, Math.Min(1, v)) * Ticks);
            if (now == lit) return;
            lit = now; InvalidateVisual();
        }

        protected override void OnRender(DrawingContext d)
        {
            double r = Math.Min(ActualWidth, ActualHeight) / 2 - 1, inner = r * 0.85;
            if (r <= 0) return;
            for (int i = 0; i < Ticks; i++)
            {
                var a = (Start + (i + 0.5) * Step) * Math.PI / 180;
                Point At(double far) => new Point(ActualWidth / 2 + Math.Sin(a) * far, ActualHeight / 2 - Math.Cos(a) * far);
                d.DrawLine(i < lit ? On[i] : Off, At(inner), At(r));
            }
        }
    }

    /// Bar showing a 0 to 1 value, in one piece or in segments. Give it Picked and it can be dragged.
    class Bar : FrameworkElement
    {
        readonly double thickness, radius;
        readonly int redline;
        int segments;
        public int Segments { set { segments = value; InvalidateVisual(); } }
        readonly Brush track;
        static readonly Brush Red = Look.B("#FF1478");
        double value;
        Brush fill = Look.Text;
        public bool Dragging { get; private set; }
        /// Drawn as slanted blocks, with the current one in this colour. Not when null.
        public Brush Marker;
        /// Dark bed drawn behind the bar. Not when null.
        public Brush Well;
        /// How far its top right corner is rounded when it runs along the top edge of a card. Not when 0.
        public double Corner;
        public Brush Fill { set { fill = value; InvalidateVisual(); } }
        public event Action<double> Moving, Picked;

        public Bar(double thickness, double height, double radius, Brush track, int segments = 1, int redline = 0)
        {
            Height = height; this.thickness = thickness; this.radius = radius; this.track = track; this.segments = segments; this.redline = redline;
            MouseEnter += (s, e) => InvalidateVisual();
            MouseLeave += (s, e) => InvalidateVisual();
            MouseLeftButtonDown += (s, e) => { if (Picked == null) return; e.Handled = true; Dragging = CaptureMouse(); Drag(e); };
            MouseMove += (s, e) => { if (Dragging) Drag(e); };
            MouseLeftButtonUp += (s, e) => { if (!Dragging) return; Drag(e); ReleaseMouseCapture(); Picked?.Invoke(value); };
            LostMouseCapture += (s, e) => { Dragging = false; InvalidateVisual(); };
        }

        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, top = (ActualHeight - thickness) / 2, gap = 3;
            if (w <= 0) return;
            d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, ActualHeight));   // so the whole height can be clicked
            if (Marker != null) { Blocks(d, w); return; }
            if (Corner > 0) d.PushClip(FrameCard.Shape(w, 0, ActualHeight, Corner, false));
            double inset = 0;
            if (Well != null)
            {
                inset = 2; gap = 2;
                d.DrawRectangle(Well, null, new Rect(0, top - inset, w, thickness + 2 * inset));
            }
            var one = (w - 2 * inset - gap * (segments - 1)) / segments;
            for (int i = 0; i < segments; i++)
            {
                var r = new Rect(inset + i * (one + gap), top, one, thickness);
                d.DrawRoundedRectangle(i >= segments - redline ? Red : track, null, r, radius, radius);
                var part = Clamp(value * segments - i) * one;
                if (part >= 0.5) d.DrawRoundedRectangle(fill, null, new Rect(r.X, top, part, thickness), radius, radius);
            }
            if (Picked != null && (IsMouseOver || Dragging))
            {
                // A round handle would stick out of the card there.
                if (Corner > 0) { d.DrawRectangle(Look.Text, null, new Rect(Math.Max(0, Math.Min(w - 4, value * w - 2)), top, 4, thickness)); return; }
                var size = Math.Max(7, thickness * 0.75);
                d.DrawEllipse(Look.Text, null, new Point(Math.Max(size, Math.Min(w - size, value * w)), ActualHeight / 2), size, size);
            }
        }

        /// Fills one whole block at a time. The one the song is in has the marker's colour, and grows under the mouse.
        void Blocks(DrawingContext d, double w)
        {
            const double gap = 4;
            double lean = thickness / 2, step = (w - lean + gap) / segments, wide = step - gap, middle = ActualHeight / 2;
            var current = Math.Min(segments - 1, (int)(value * segments));
            for (int i = 0; i < segments; i++)
            {
                var tall = i == current && Picked != null && (IsMouseOver || Dragging) ? thickness + 6 : thickness;
                double x = i * step, top = middle - tall / 2, bottom = middle + tall / 2;
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(x + lean, top), true, true);
                    c.PolyLineTo(new[] { new Point(x + lean + wide, top), new Point(x + wide, bottom), new Point(x, bottom) }, false, false);
                }
                g.Freeze();
                d.DrawGeometry(i < current ? fill : i == current ? Marker : track, null, g);
            }
        }

        void Drag(MouseEventArgs e)
        {
            value = Clamp(e.GetPosition(this).X / Math.Max(1, ActualWidth));
            InvalidateVisual(); Moving?.Invoke(value);
        }
        static double Clamp(double v) => double.IsNaN(v) ? 0 : Math.Max(0, Math.Min(1, v));
        public void Set(double v) { if (Dragging) return; value = Clamp(v); InvalidateVisual(); }
    }

    /// Text that runs round in a loop when it is too long to fit, so all of it can be read. Text that fits stays still.
    class Marquee : FrameworkElement
    {
        const double Fade = 24, Gap = 56;        // soft edges, and the space before the text comes round again
        const double Before = 1, Longest = 9;    // seconds it rests first, and that a popup waits for it at most
        readonly TextBlock label;
        readonly int lines;
        readonly DispatcherTimer rest = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Before) };
        double full, overflow;
        Strip strip;
        Window window;

        /// With more than one line it wraps first, and moves only when that isn't enough.
        public Marquee(TextBlock label, int lines = 1)
        {
            this.label = label; this.lines = lines;
            AddVisualChild(label); AddLogicalChild(label);
            rest.Tick += (s, e) => { rest.Stop(); Run(); };
            // Never left running while hidden, so it costs the game nothing.
            IsVisibleChanged += (s, e) => Restart();
            Unloaded += (s, e) => Stop();
        }

        protected override int VisualChildrenCount => 1;
        protected override Visual GetVisualChild(int index) => label;

        public string Text
        {
            get => label.Text;
            set { if (label.Text == value) return; label.Text = value; InvalidateMeasure(); Restart(); }
        }

        /// Text units a second.
        double Speed => label.FontSize * 2;
        /// Seconds until the end of the text has come into view, or 0 when it all fits.
        public double ReadingTime => overflow > 0 ? Math.Min(Longest, Before + overflow / Speed + 0.8) : 0;

        /// Goes back to the start of the text and rests there for a moment.
        public void Restart()
        {
            Stop();
            if (IsVisible) rest.Start();
        }

        void Stop()
        {
            rest.Stop();
            if (strip == null) return;
            strip.Stop(); strip = null;
            label.Opacity = 1;
            window.LocationChanged -= Follow;
            OpacityChange.RemoveValueChanged(window, Dim);
        }

        protected override Size MeasureOverride(Size room)
        {
            Wrap(false);
            label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            full = label.DesiredSize.Width;
            overflow = 0;
            if (full <= room.Width) return label.DesiredSize;
            if (lines > 1)
            {
                Wrap(true);
                label.Measure(new Size(room.Width, double.PositiveInfinity));
                if (label.DesiredSize.Height <= label.LineHeight * lines + 2) return label.DesiredSize;
                Wrap(false);
                label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            }
            overflow = full - room.Width + Fade;
            return new Size(room.Width, label.DesiredSize.Height);
        }

        void Wrap(bool on)
        {
            var want = on ? TextWrapping.Wrap : TextWrapping.NoWrap;
            if (label.TextWrapping != want) label.TextWrapping = want;
        }

        protected override Size ArrangeOverride(Size size)
        {
            label.Arrange(new Rect(0, 0, Math.Max(size.Width, label.DesiredSize.Width), size.Height));
            ClipToBounds = overflow > 0;
            OpacityMask = overflow > 0 ? new LinearGradientBrush(Colors.Black, Colors.Transparent, new Point(size.Width - Fade, 0), new Point(size.Width, 0))
                { MappingMode = BrushMappingMode.Absolute } : null;
            return size;
        }

        static readonly System.ComponentModel.DependencyPropertyDescriptor OpacityChange =
            System.ComponentModel.DependencyPropertyDescriptor.FromProperty(OpacityProperty, typeof(Window));

        /// Hands the text over to a strip that moves it.
        void Run()
        {
            if (overflow <= 0 || !IsVisible || strip != null) return;
            window = Window.GetWindow(this);
            Point at = PointToScreen(new Point()), end = PointToScreen(new Point(ActualWidth, ActualHeight));
            var scale = (end.X - at.X) / ActualWidth;
            int x = (int)Math.Floor(at.X), y = (int)Math.Floor(at.Y), width = (int)Math.Ceiling(end.X) - x, height = (int)Math.Ceiling(end.Y) - y;
            var round = (int)Math.Round((full + Gap) * scale);
            Strip mine = null;
            mine = new Strip(new WindowInteropHelper(window).Handle, Picture(round, height, scale, at.X - x, at.Y - y), round, x, y, width, height,
                (int)(Fade * scale), Speed * scale, () => Dispatcher.BeginInvoke(new Action(() => { if (strip == mine) label.Opacity = 0; })))
                { Opacity = window.Opacity };
            strip = mine;
            window.LocationChanged += Follow;
            OpacityChange.AddValueChanged(window, Dim);
            strip.Start();
        }

        /// The text as it looks on screen, followed by the gap.
        byte[] Picture(int width, int height, double scale, double left, double top)
        {
            var copy = new TextBlock
            {
                Text = label.Text, FontFamily = label.FontFamily, FontSize = label.FontSize, FontWeight = label.FontWeight, Foreground = label.Foreground,
                LineStackingStrategy = label.LineStackingStrategy, LineHeight = label.LineHeight,
            };
            // The strip starts on a whole pixel, so the text keeps the fraction it had.
            copy.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            copy.Arrange(new Rect(new Point(left / scale, top / scale + (ActualHeight - copy.DesiredSize.Height) / 2), copy.DesiredSize));
            var bitmap = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(copy);
            var pixels = new byte[width * height * 4];
            bitmap.CopyPixels(pixels, width * 4, 0);
            return pixels;
        }

        void Follow(object s, EventArgs e)
        {
            var at = PointToScreen(new Point());
            strip?.Move((int)Math.Floor(at.X), (int)Math.Floor(at.Y));
        }

        void Dim(object s, EventArgs e) { if (strip != null) strip.Opacity = window.Opacity; }
    }

    /// Always-on-top window that never takes focus away from the game. Redrawn when the look changes.
    abstract class OverlayWindow : Window
    {
        protected readonly Settings Cfg;
        protected Theme Theme { get; private set; }
        readonly bool clickThrough;
        readonly DispatcherTimer hideTimer = new DispatcherTimer();
        readonly TranslateTransform slide = new TranslateTransform();
        readonly ScaleTransform zoom = new ScaleTransform(1, 1);
        Border backdrop;
        Border accentLine;
        FrameCard frame;
        FrameworkElement card;
        double cardWidth;
        bool fading;
        protected FrameworkElement Outline { get; private set; }
        Native.POINT grabbed;
        Native.RECT before;
        const double Shadow = 22;
        double Sides => Theme.Slant == 0 ? Shadow : 48;   // a leaning card sticks out sideways
        public bool Shown { get; private set; }
        /// On screen and not already on its way out.
        public bool Up => Shown && !fading;

        protected OverlayWindow(Settings cfg, bool clickThrough)
        {
            Cfg = cfg; this.clickThrough = clickThrough;
            Title = "Game Music Overlay";
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            SizeToContent = SizeToContent.WidthAndHeight; FontFamily = Look.Font; Opacity = 0;
            hideTimer.Tick += (s, e) => { if (Held) return; hideTimer.Stop(); TimeUp(); };
            // Buttons and bars keep their own clicks. Anywhere else on the card moves the window.
            MouseLeftButtonDown += (s, e) =>
            {
                grabbed = Native.Cursor(); before = Native.WindowRect(Handle);
                Held = CaptureMouse(); Moved = false;
            };
            MouseMove += (s, e) => { if (Held) Drag(); };
            MouseLeftButtonUp += (s, e) => { if (Held) ReleaseMouseCapture(); };
            LostMouseCapture += (s, e) =>
            {
                if (!Held) return;
                Held = false;
                if (Moved) Cfg.Save();
                Dropped(Moved);
            };
        }

        IntPtr Handle => new WindowInteropHelper(this).Handle;
        /// Name this window's position is saved under.
        protected abstract string Kind { get; }
        protected bool Held { get; private set; }
        bool Moved;
        protected virtual void Dropped(bool moved) { }

        /// Follows the mouse, kept inside the screen, and remembers the spot for the game in front.
        void Drag()
        {
            var now = Native.Cursor();
            int dx = now.X - grabbed.X, dy = now.Y - grabbed.Y;
            if (!Moved && Math.Abs(dx) < 4 && Math.Abs(dy) < 4) return;   // just a click
            Moved = true;
            Free(out var area, out var sides, out var shadow);
            var at = new Point(Math.Max(area.Left, Math.Min(area.Right, before.Left + dx + sides)), Math.Max(area.Top, Math.Min(area.Bottom, before.Top + dy + shadow)));
            var corner = Near(at, area);
            var snapped = Spot(out var last) && last.Corner == corner;
            double Share(double part, double whole) => whole <= 0 ? 0 : part / whole;
            Cfg.Spots[SpotName] = corner != null ? new Spot { Corner = corner }
                : new Spot { X = Share(at.X - area.Left, area.Width), Y = Share(at.Y - area.Top, area.Height) };
            // It slips into a corner, and otherwise stays under the mouse.
            Place(corner != null);
            if (!snapped) Snapped(corner != null);
        }

        /// How close to a corner's place a window has to be dragged to snap into it, as a share of the height of the screen.
        const double Reach = 0.06;
        /// While dragging: it went into a corner, or came out of one.
        protected virtual void Snapped(bool on) { }

        /// The corner that a card dragged to this point snaps into, if any.
        Corner? Near(Point at, Rect area)
        {
            var m = Native.ActiveMonitor();
            var reach = Reach * (m.Bottom - m.Top);
            foreach (Corner c in Enum.GetValues(typeof(Corner)))
            {
                var p = InCorner(c, area);
                if (Math.Abs(at.X - p.X) <= reach && Math.Abs(at.Y - p.Y) <= reach) return c;
            }
            return null;
        }

        /// Where the card's top left corner goes when it is in that corner of the screen.
        Point InCorner(Corner c, Rect area)
        {
            double side = Side(Native.ActiveMonitor()), x = Math.Min(side, area.Width / 2), y = Math.Min(side, area.Height / 2);
            return new Point(
                IsLeft(c) ? area.Left + x : area.Right - x,
                c == Corner.TopLeft || c == Corner.TopRight ? area.Top + y : area.Bottom - y);
        }

        /// The distance the current look keeps from the edge of the screen.
        int Side(Native.RECT m) => Theme.Fixed ? (int)(Theme.Side * Math.Min(m.Right - m.Left, (m.Bottom - m.Top) * 16 / 9))
            : (int)(24 * PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11);

        /// Where the card's top left corner may go on the screen, and the size of the empty margin around the card.
        void Free(out Rect area, out int sides, out int shadow)
        {
            var m = Native.ActiveMonitor();
            var scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
            sides = (int)(Sides * scale.M11); shadow = (int)(Shadow * scale.M22);
            area = new Rect(m.Left, m.Top,
                Math.Max(0, m.Right - m.Left - (ActualWidth * scale.M11 - 2 * sides)), Math.Max(0, m.Bottom - m.Top - (ActualHeight * scale.M22 - 2 * shadow)));
        }

        /// One spot for the whole game. The mouse can only drag while the game shows its pointer, which is when a menu is
        /// open, so a separate spot for menus would leave no way to choose the one for play.
        string SpotName => Kind + "." + Theme.FrontGame();

        bool Spot(out Spot p) => Cfg.Spots.TryGetValue(SpotName, out p);

        /// Draws the window's contents in the current look.
        protected abstract UIElement Draw();
        protected abstract double CardTop { get; }
        /// The height of the screen at which a game look has its drawn size.
        protected virtual double FullSize => 810;
        /// Whether to use the look's place for menus.
        protected virtual bool InMenu => false;
        /// Whether a panel covers that place.
        protected virtual bool BesidePanel => false;
        /// The card is drawn at another size from now on.
        protected virtual void Resized() { }

        /// Switches to the look for the game in front. Call before filling in the song.
        protected void UseCurrentTheme()
        {
            var t = Theme.Pick(Cfg);
            if (t == Theme) return;
            Theme = t;
            Content = Draw();
        }

        /// The card behind the content: a shadow, the background, and what the look adds to it.
        protected UIElement Card(UIElement content, double width, Thickness padding, bool closed = false)
        {
            var t = Theme;
            var round = t.Frame ? new CornerRadius(0, t.Radius, closed ? t.Radius : 0, 0) : new CornerRadius(t.Radius);
            var g = new Grid { Width = width, Margin = new Thickness(Sides, Shadow, Sides, Shadow), RenderTransform = slide, LayoutTransform = zoom };
            var back = new Grid { RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new SkewTransform(t.Slant, 0) };
            backdrop = null; accentLine = null; frame = null; card = g; cardWidth = width;
            // A see-through card would show its own shadow, so only solid ones get one.
            if (t.Cut > 0) back.Children.Add(new CutCard(t));
            else if (t.Bevel) back.Children.Add(new BevelBox(t.Card, 4, 3));
            else if (t.Frame) back.Children.Add(frame = new FrameCard(t, closed));
            else if (t.Slant == 0)
                back.Children.Add(new Border
                {
                    Background = Look.Card, CornerRadius = round, CacheMode = new BitmapCache(),
                    Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 3, Direction = 270, Opacity = 0.5 },
                });
            if (t.Cut == 0 && !t.Bevel && !t.Frame) back.Children.Add(new Border { Background = t.Card, CornerRadius = round });
            if (t.TintFromArt)
            {
                backdrop = new Border { CornerRadius = new CornerRadius(Math.Max(0, t.Radius - 1)), Opacity = 0.55 };
                RenderOptions.SetBitmapScalingMode(backdrop, BitmapScalingMode.HighQuality);
                back.Children.Add(backdrop);
                back.Children.Add(new Border { Background = Look.Shade, CornerRadius = round, BorderBrush = Look.Line, BorderThickness = new Thickness(1) });
            }
            if (t.AccentLine)
            {
                accentLine = new Border { Height = 4, VerticalAlignment = VerticalAlignment.Bottom };
                back.Children.Add(accentLine);
            }
            Outline = t.Cut > 0 ? new CutCard(t, true) : (FrameworkElement)new Border { CornerRadius = round, BorderBrush = t.Bevel || t.Frame ? Look.B("#FFD800") : Look.Text, BorderThickness = new Thickness(2) };
            Outline.Visibility = Visibility.Collapsed;
            back.Children.Add(Outline);
            g.Children.Add(back);
            g.Children.Add(new Border { Padding = padding, Child = content });
            return g;
        }

        protected void Tint(ArtColors c)
        {
            if (backdrop != null) backdrop.Background = c.Blurred == null ? null : new ImageBrush(c.Blurred) { Stretch = Stretch.UniformToFill };
            if (accentLine != null) accentLine.Background = c.Accent;
            if (frame != null) frame.Glow = c.Accent;
        }

        /// Album art leans along with the card.
        protected ArtView Lean(ArtView a)
        {
            if (Theme.Slant != 0) { a.RenderTransformOrigin = new Point(0.5, 0.5); a.RenderTransform = new SkewTransform(Theme.Slant, 0); }
            return a;
        }

        /// Looks with blocky edges set the album art into the card like an inventory slot.
        protected FrameworkElement Framed(ArtView a)
        {
            if (!Theme.Bevel) return a;
            var g = new Grid { VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(a); g.Children.Add(new BevelBox(null, 4, 0, false, true));
            return g;
        }

        protected string Titled(string text) => Theme.Capitals ? text.ToUpper() : text;

        protected TextBlock Heading(double size)
        {
            var t = Look.Label(size, Theme.Ink ?? Look.Text, !Theme.OwnBold);
            t.FontFamily = Theme.TitleFont;
            return t;
        }
        protected TextBlock Small(double size)
        {
            var t = Look.Label(size, Theme.Dim ?? Look.Dim);
            t.FontFamily = Theme.TextFont;
            return t;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            NeverFocus(this, clickThrough);
        }

        public static void NeverFocus(Window w, bool clickThrough)
        {
            var h = new WindowInteropHelper(w).Handle;
            Native.AddExStyle(h, Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW | (clickThrough ? Native.WS_EX_TRANSPARENT : 0));
            HwndSource.FromHwnd(h).AddHook((IntPtr _, int m, IntPtr a, IntPtr b, ref bool handled) =>
            {
                if (m != Native.WM_MOUSEACTIVATE) return IntPtr.Zero;
                handled = true;
                return new IntPtr(Native.MA_NOACTIVATE);
            });
        }

        protected void PassClicks(bool on)
        {
            if (on) Native.AddExStyle(Handle, Native.WS_EX_TRANSPARENT); else Native.RemoveExStyle(Handle, Native.WS_EX_TRANSPARENT);
        }

        public void Pop(double seconds)
        {
            if (!IsVisible) Show();
            Place(Up);
            if (!Shown || fading)
            {
                BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)));
                slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(OnLeft ? -16 : 16, 0, TimeSpan.FromMilliseconds(260))
                    { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            }
            Shown = true; fading = false;
            Keep(seconds);
        }

        protected void Keep(double seconds)
        {
            hideTimer.Stop(); hideTimer.Interval = TimeSpan.FromSeconds(seconds); hideTimer.Start();
        }

        static bool IsLeft(Corner c) => c == Corner.TopLeft || c == Corner.BottomLeft;
        bool OnLeft => Spot(out var p) ? (p.Corner is Corner c ? IsLeft(c) : p.X < 0.5) : Theme.Fixed ? !Theme.OnRight : IsLeft(Cfg.Corner);

        /// Gliding, it moves to its new place instead of jumping there.
        protected void Place(bool glide = false)
        {
            var m = Native.ActiveMonitor();
            var scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
            var high = m.Bottom - m.Top;
            // Game looks grow with the screen, like the game's own display.
            var size = Cfg.Size / 100.0 * (Theme.Fixed ? Math.Max(1, high / scale.M22 / FullSize) : 1);
            // Menus belong to the game's own picture, which is smaller than the screen when the game isn't full screen.
            var game = InMenu ? Native.FrontPicture() : m;
            var tall = game.Bottom - game.Top;
            var width = cardWidth;
            if (InMenu)
            {
                size = Theme.PopMenuHeight * tall / scale.M22 / Theme.PopHeight;
                width = Theme.PopMenuWidth * tall / scale.M11 / size;
            }
            if (Math.Abs(size - zoom.ScaleX) > 0.001 || Math.Abs(width - card.Width) > 0.1) 
            {
                zoom.ScaleX = zoom.ScaleY = size; card.Width = width;
                glide = false;
                Resized();
                // The window takes its new size a moment later and goes back to its old place then.
                Dispatcher.BeginInvoke(new Action(() => { if (Shown) Place(); }), DispatcherPriority.Loaded);
            }
            UpdateLayout();
            if (Spot(out var p))
            {
                Free(out var area, out var left, out var above);
                var at = p.Corner is Corner c ? InCorner(c, area) : new Point(area.Left + p.X * area.Width, area.Top + p.Y * area.Height);
                MoveTo((int)Math.Round(at.X) - left, (int)Math.Round(at.Y) - above, glide);
                return;
            }
            int w = (int)(ActualWidth * scale.M11), h = (int)(ActualHeight * scale.M22), shadow = (int)(Shadow * scale.M22), sides = (int)(Sides * scale.M11);
            var side = Side(m);
            var x = OnLeft ? m.Left + side - sides : m.Right - side - w + sides;
            int y;
            if (InMenu)
            {
                x = game.Right - (int)((BesidePanel ? Theme.PopPanelRight : Theme.PopMenuRight) * tall) - w + sides;
                y = game.Top + (int)((BesidePanel ? Theme.PopPanelTop : Theme.PopMenuTop) * tall) - shadow;
            }
            else if (Theme.Fixed) y = m.Top + (int)(CardTop * high) - shadow;
            else if (Cfg.Corner == Corner.TopLeft || Cfg.Corner == Corner.TopRight) y = m.Top + side - shadow;
            else y = m.Bottom - side - h + shadow;
            MoveTo(x, y, glide);
        }

        const double GlideTime = 0.32;
        readonly System.Diagnostics.Stopwatch glideClock = new System.Diagnostics.Stopwatch();
        int fromX, fromY, toX, toY, atX, atY;
        protected bool Gliding => glideClock.IsRunning;

        void MoveTo(int x, int y, bool glide)
        {
            if (Gliding && x == toX && y == toY) return;
            toX = x; toY = y;
            if (!glide || (x == atX && y == atY)) { StopGlide(); Put(x, y); return; }
            fromX = atX; fromY = atY;
            if (!Gliding) CompositionTarget.Rendering += Glide;
            glideClock.Restart();
            // Text that runs would lag behind the card, so it starts again once it's there.
            Resized();
        }

        void Glide(object s, EventArgs e)
        {
            var t = Math.Min(1, glideClock.Elapsed.TotalSeconds / GlideTime);
            // Starts quickly and settles softly.
            var part = 1 - Math.Pow(1 - t, 3);
            Put((int)Math.Round(fromX + (toX - fromX) * part), (int)Math.Round(fromY + (toY - fromY) * part));
            if (t >= 1) StopGlide();
        }

        void StopGlide()
        {
            if (!Gliding) return;
            CompositionTarget.Rendering -= Glide;
            glideClock.Reset();
        }

        void Put(int x, int y)
        {
            atX = x; atY = y;
            Native.PlaceOnTop(Handle, x, y);
        }

        protected virtual void TimeUp() => FadeOut();

        public virtual void FadeOut()
        {
            hideTimer.Stop();
            if (!Shown || fading) return;
            fading = true;
            var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(260));
            // Fully hidden afterwards, so it costs the game nothing between popups.
            a.Completed += (s, e) => { if (!fading) return; fading = false; Shown = false; StopGlide(); Hide(); };
            BeginAnimation(OpacityProperty, a);
        }
    }

    /// Tells a game's menus from play by the mouse pointer: it stays visible in menus and is hidden during play.
    /// Opening the map or inventory shows it for a few seconds too, so it has to stay a while to count.
    /// Other apps hide it as well, for example while you type, so it only looks while the game is in front.
    class MenuWatch
    {
        const double Every = 0.5, OpenAfter = 4, ClosedAfter = 1;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Every) };
        double differs;
        public bool Open { get; private set; } = Native.PointerShown();
        public event Action Changed;

        public MenuWatch() { timer.Tick += (s, e) => { if (Theme.IsFortnite(Theme.FrontApp())) Look(Native.PointerShown()); }; timer.Start(); }

        public void Look(bool pointer)
        {
            differs = pointer == Open ? 0 : differs + Every;
            if (differs < (Open ? ClosedAfter : OpenAfter)) return;
            Open = pointer; differs = 0;
            Changed?.Invoke();
        }
    }

    /// The small popup. Clicks pass straight through it to the game.
    class Toast : OverlayWindow
    {
        ArtView art;
        Marquee title, sub;
        TextBlock time;   // only in looks with a frame
        Bar bar;
        Media media;
        readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        public bool ShowingVolume { get; private set; }

        readonly MenuWatch menu = new MenuWatch();
        readonly DispatcherTimer look = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };

        public Toast(Settings cfg) : base(cfg, true)
        {
            // A match can start or end while it's up.
            menu.Changed += () => { panel = false; if (Up && !Held && Theme.PopMenuWidth > 0) Place(); };
            // Often enough that it makes way while the panel opens.
            look.Tick += (s, e) => { if (Up && !Gliding && !Held && FindPanel()) Place(true); };
            tick.Tick += (s, e) =>
            {
                if (!Up || ShowingVolume || Held) return;
                // While pinned it can outlast a switch to another game, so look again which one is in front.
                if (Cfg.Pinned) { if (Theme.Pick(Cfg) != Theme) Update(media); Place(); }
                Progress();
            };
            IsVisibleChanged += (s, e) => { tick.IsEnabled = look.IsEnabled = IsVisible; };
        }

        /// Pinned, it goes back to the song after showing the volume. Otherwise it goes away.
        protected override void TimeUp()
        {
            if (!Cfg.Pinned) { FadeOut(); return; }
            EndMove(); ShowingVolume = false; Update(media);
        }

        void Progress()
        {
            if (media.Length.Ticks <= 0) return;
            bar.Set((double)media.Position.Ticks / media.Length.Ticks);
            if (time != null) time.Text = Panel.Time(media.Position);
        }

        protected override double CardTop => Theme.PopTop;
        protected override double FullSize => Theme.PopFull;
        protected override string Kind => "Popup";

        const double MoveTime = 8;
        /// While true the mouse can grab the popup. Otherwise clicks go through it.
        bool moving;

        public void StartMove(Media m)
        {
            moving = true;
            ShowTrack(m, true);
            PassClicks(false);
        }

        void EndMove()
        {
            if (!moving) return;
            moving = false;
            PassClicks(true);
            Cursor = null; Outline.Visibility = Visibility.Collapsed;
        }

        protected override void Dropped(bool moved)
        {
            if (moved) Keep(MoveTime); else TimeUp();
        }

        protected override void Snapped(bool on)
        {
            if (moving) title.Text = Titled(on ? "In the corner" : "Drag me");
        }

        public override void FadeOut() { EndMove(); base.FadeOut(); }

        protected override bool InMenu => Theme.PopMenuWidth > 0 && menu.Open;
        bool panel;
        protected override bool BesidePanel => panel;

        /// Looks if the panel is open in the lobby. True when that has changed.
        bool FindPanel()
        {
            if (!InMenu || !Theme.IsFortnite(Theme.FrontApp())) return false;
            var now = Lobby.PanelOpen(Native.FrontPicture());
            if (now == panel) return false;
            panel = now;
            return true;
        }
        protected override void Resized() { title.Restart(); sub.Restart(); }

        protected override UIElement Draw()
        {
            var t = Theme;
            art = Lean(new ArtView(t.PopArt, t.ArtRadius, true));
            title = new Marquee(Heading(t.PopTitle)); sub = new Marquee(Small(t.PopText));
            bar = new Bar(t.PopBar, t.Blocks ? t.PopBar + 8 : t.PopBar, t.BarRadius, t.Track, t.Segments, t.Redline) { Margin = new Thickness(0, 7, 0, 0), Marker = t.Blocks ? t.Stripe : null, Well = t.Well };
            var text = new StackPanel { Margin = new Thickness(14, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(title); text.Children.Add(sub);
            var row = new DockPanel();
            time = null;
            if (t.Frame)
            {
                time = Look.Label(t.PopTitle, Look.Text);
                time.FontFamily = t.TextFont; time.Margin = new Thickness(8, 0, 0, 0);
                DockPanel.SetDock(time, Dock.Right);
                bar.Margin = new Thickness(); bar.Corner = t.Radius - FrameCard.Edge;
                row.Margin = new Thickness(10, 9, 14, 15);
                row.Children.Add(art); row.Children.Add(time); row.Children.Add(text);
                var all = new StackPanel();
                all.Children.Add(bar); all.Children.Add(row);
                return Card(all, t.PopWidth, new Thickness(0, FrameCard.Edge, FrameCard.Edge, 0));
            }
            text.Children.Add(bar);
            row.Children.Add(Framed(art)); row.Children.Add(text);
            return Card(row, t.PopWidth, t.Slant != 0 ? new Thickness(20, 10, 18, 14) : new Thickness(Theme.PopPad));
        }

        public void Update(Media m)
        {
            media = m;
            UseCurrentTheme();
            art.Set(m); Tint(m.Colors);
            title.Text = Titled(m.HasTrack ? m.Title : "No music playing");
            sub.Text = m.HasTrack ? m.Artist : "Start a song in Spotify first";
            if (moving)
            {
                title.Text = Titled("Drag me"); sub.Text = "Click when you're done";
                Cursor = Cursors.SizeAll; Outline.Visibility = Visibility.Visible;
            }
            // How far into the song you are.
            ShowBar(m.HasTrack && m.Length.Ticks > 0);
            if (time != null) time.Text = "";
            bar.Fill = Theme.Progress ?? m.Colors.Accent;
            Progress();
        }

        /// Along the top edge of a frame the bar leaves its space empty, so the card keeps its shape.
        void ShowBar(bool on) => bar.Visibility = on ? Visibility.Visible : Theme.Frame ? Visibility.Hidden : Visibility.Collapsed;

        /// True when it took the big panel's place, so the next press puts it away.
        public bool AfterPanel { get; private set; }
        public void ShowTrack(Media m, bool afterPanel = false)
        {
            AfterPanel = afterPanel; ShowingVolume = false;
            Update(m);
            title.Restart(); sub.Restart();
            FindPanel();
            Pop(moving ? MoveTime : Cfg.Seconds);
            // A long name gets the time it needs to be read.
            if (!moving) Keep(Math.Max(Cfg.Seconds, Math.Max(title.ReadingTime, sub.ReadingTime)));
        }

        public void ShowVolume(Media m, float? level)
        {
            Update(m);
            ShowingVolume = true;
            title.Text = Titled(level == null ? "Can't change the volume yet" : "Music volume");
            sub.Text = level == null ? "Play a song first" : $"{Math.Round(level.Value * 100)}%";
            ShowBar(level != null);
            if (time != null) time.Text = "";
            bar.Fill = Theme.Volume ?? m.Colors.Accent;
            bar.Set(level ?? 0);
            FindPanel();
            Pop(1.5);
        }
    }

    /// The panel you open with a shortcut and use with the mouse.
    class Panel : OverlayWindow
    {
        const double Idle = 15;
        readonly Media media;
        readonly Action<Act> run;
        readonly Action openSettings, movePopup;
        readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        ArtView art;
        TextBlock now, length, percent;
        Marquee title, artist;
        Bar seek, volume;
        Gauge gauge;   // only in looks with a frame
        Path playIcon, shuffleIcon, repeatIcon, speakerIcon;
        Border play, shuffle, repeat;

        public Panel(Settings cfg, Media media, Action<Act> run, Action openSettings, Action movePopup) : base(cfg, false)
        {
            this.media = media; this.run = run; this.openSettings = openSettings; this.movePopup = movePopup;
            tick.Tick += (s, e) => Tick();
            PreviewMouseMove += (s, e) => { if (Shown) Keep(Idle); };
            // Scrolling anywhere on the panel changes the volume.
            PreviewMouseWheel += (s, e) => { e.Handled = true; if (Shown) Keep(Idle); run(e.Delta > 0 ? Act.VolumeUp : Act.VolumeDown); };
            IsVisibleChanged += (s, e) => { if (IsVisible) tick.Start(); else tick.Stop(); };
        }

        protected override double CardTop => Theme.PanTop;
        protected override string Kind => "Panel";

        protected override UIElement Draw()
        {
            var t = Theme;
            var k = t.PanWidth / 390;   // buttons follow the size of the panel
            art = Lean(new ArtView(t.PanArt, t.ArtRadius, false));
            var heading = Heading(t.PanTitle);
            now = Small(t.PanText - 2); length = Small(t.PanText - 2); percent = Small(t.PanText - 2);

            var corner = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -6, -6, 0) };
            corner.Children.Add(Look.Button(Look.Icon(Look.Sliders, 14 * k, t.Dim ?? Look.Dim), 30 * k, 30 * k, t.ButtonRadius, "Settings", () => { FadeOut(); openSettings(); }));
            corner.Children.Add(Look.Button(Look.Icon(Look.Close, 10 * k, t.Dim ?? Look.Dim), 30 * k, 30 * k, t.ButtonRadius, "Close", FadeOut));
            DockPanel.SetDock(corner, Dock.Right);
            // Long titles get a second line before they start to slide.
            heading.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            heading.LineHeight = Math.Round(t.PanTitle * (t.Slant != 0 ? 1.02 : 1.24));
            title = new Marquee(heading, 2); artist = new Marquee(Small(t.PanText));
            artist.Margin = new Thickness(0, 4, 0, 0);
            var text = new StackPanel { Margin = new Thickness(18, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(title); text.Children.Add(artist);
            var head = new DockPanel();
            head.Children.Add(corner); head.Children.Add(Framed(art)); head.Children.Add(text);

            seek = new Bar(t.PanBar, Math.Max(18, t.PanBar + 8), t.BarRadius, t.Track, t.Segments, t.Redline) { Margin = new Thickness(0, 14, 0, 2), Marker = t.Blocks ? t.Stripe : null, Well = t.Well };
            if (t.Bevel) seek.Segments = 20;
            length.HorizontalAlignment = HorizontalAlignment.Right;
            var times = new Grid();
            times.Children.Add(now); times.Children.Add(length);

            shuffleIcon = Look.Icon(Look.Shuffle, 16 * k); repeatIcon = Look.Icon(Look.Repeat, 16 * k); playIcon = Look.Icon(Look.Play, 15 * k);
            shuffle = Look.Button(shuffleIcon, 40 * k, 40 * k, t.ButtonRadius, "Shuffle", () => Try("Shuffle", media.ToggleShuffle()));
            repeat = Look.Button(repeatIcon, 40 * k, 40 * k, t.ButtonRadius, "Repeat", () => Try("Repeat", media.ToggleRepeat()));
            play = Look.Button(playIcon, t.PlayWidth, t.PlayHeight, t.PlayRadius, "Play or pause", () => run(Act.PlayPause));
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 12) };
            foreach (var b in new[] {
                shuffle, Look.Button(Look.Icon(Look.Prev, 16 * k), 44 * k, 44 * k, t.ButtonRadius, "Previous", () => run(Act.Previous)),
                play, Look.Button(Look.Icon(Look.Next, 16 * k), 44 * k, 44 * k, t.ButtonRadius, "Next", () => run(Act.Next)), repeat })
            {
                b.Margin = new Thickness(6 * k, 0, 6 * k, 0);
                if (t.Bevel) ((Grid)b.Child).Children.Insert(0, new BevelBox(t.Play, 3, 2, true));
                buttons.Children.Add(b);
            }
            gauge = null;
            if (t.Frame)
            {
                gauge = new Gauge();
                ((Grid)play.Child).Children.Insert(0, gauge);
            }

            speakerIcon = Look.Icon(Look.Speaker, 15 * k);
            var speaker = Look.Button(speakerIcon, 32 * k, 32 * k, t.ButtonRadius, "Mute the music", Mute);
            speaker.Margin = new Thickness(-6, 0, 8, 0);
            volume = new Bar(4 * k, 20, 2 * k, t.Well == null ? t.Track : Brushes.Transparent) { Well = t.Well };
            percent.Width = 40 * k; percent.TextAlignment = TextAlignment.Right;
            DockPanel.SetDock(percent, Dock.Right);
            var move = Look.Button(Look.Icon(Look.Move, 15 * k, t.Dim ?? Look.Dim), 32 * k, 32 * k, t.ButtonRadius, "Move the small popup", () => { FadeOut(); movePopup(); });
            move.Margin = new Thickness(6, 0, -6, 0);
            DockPanel.SetDock(move, Dock.Right);
            var foot = new DockPanel();
            foot.Children.Add(move);
            foot.Children.Add(speaker); foot.Children.Add(percent); foot.Children.Add(volume);

            seek.Moving += v => now.Text = Time(TimeSpan.FromTicks((long)(media.Length.Ticks * v)));
            seek.Picked += v => Try("Seek", media.Seek(TimeSpan.FromTicks((long)(media.Length.Ticks * v))));
            volume.Moving += v => { ShowLevel(AppVolume.Change(media.ProcessName, _ => (float)v)); };
            volume.Picked += v => { };

            var all = new StackPanel();
            if (t.Frame)
            {
                seek.Height = t.PanBar; seek.Margin = new Thickness(); seek.Corner = t.Radius - FrameCard.Edge;
                times.Margin = new Thickness(0, 12, 0, 0);
                var inside = new StackPanel { Margin = new Thickness(t.PanPad, t.PanPad, t.PanPad - FrameCard.Edge, t.PanPad - 8) };
                foreach (var x in new UIElement[] { head, times, buttons, foot }) inside.Children.Add(x);
                all.Children.Add(seek); all.Children.Add(inside);
                return Card(all, t.PanWidth, new Thickness(0, FrameCard.Edge, FrameCard.Edge, FrameCard.Edge), true);
            }
            foreach (var x in new UIElement[] { head, seek, times, buttons, foot }) all.Children.Add(x);
            var side = t.PanPad + (t.Slant != 0 ? 10 : 0);   // keeps the text inside the slanted edge
            return Card(all, t.PanWidth, new Thickness(side, t.PanPad, side, t.PanPad - 4));
        }

        public static async void Try(string what, System.Threading.Tasks.Task work)
        {
            try { await work; } catch (Exception e) { Log.Write(what, e); }
        }

        public static string Time(TimeSpan t) => $"{(int)t.TotalMinutes}:{t.Seconds:00}";

        void Tick()
        {
            if (seek == null || seek.Dragging) return;
            now.Text = Time(media.Position); length.Text = Time(media.Length);
            var part = media.Length.Ticks > 0 ? (double)media.Position.Ticks / media.Length.Ticks : 0;
            seek.Set(part); gauge?.Set(part);
        }

        public void Update()
        {
            var accent = media.Colors.Accent;
            Brush main = Theme.Play ?? accent;
            art.Set(media); Tint(media.Colors); seek.Fill = Theme.Progress ?? accent; volume.Fill = Theme.Volume ?? accent;
            title.Text = Titled(media.HasTrack ? media.Title : "No music playing");
            artist.Text = media.HasTrack ? media.Artist : "Start a song in Spotify first";
            play.Background = main; playIcon.Fill = Theme.PlayInk;
            playIcon.Data = Geometry.Parse(media.Playing ? Look.Pause : Look.Play);
            playIcon.Margin = new Thickness(media.Playing ? 0 : 3, 0, 0, 0);
            // On stone buttons, and beside the gauge, the icon itself turns green when the switch is on.
            var ink = Theme.Bevel ? Theme.Progress : Theme.Frame ? Gauge.Full : Theme.PlayInk;
            var off = Theme.Bevel ? Theme.PlayInk : null;
            Look.Switch(shuffle, shuffleIcon, media.Shuffle, media.CanShuffle, main, ink, off);
            Look.Switch(repeat, repeatIcon, media.Repeat, media.CanRepeat, main, ink, off);
            seek.IsHitTestVisible = media.CanSeek;
            Tick();
        }

        void Mute() => SetVolume(AppVolume.Mute(media.ProcessName));

        public void SetVolume(float? v) { volume.Set(v ?? 0); ShowLevel(v); }

        void ShowLevel(float? v)
        {
            percent.Text = v == null ? "" : $"{Math.Round(v.Value * 100)}%";
            speakerIcon.Data = Geometry.Parse(v == 0 ? Look.Muted : Look.Speaker);
            speakerIcon.Fill = Theme.Dim ?? Look.Dim;
        }

        public event Action PutAway;
        public override void FadeOut()
        {
            var was = Up;
            base.FadeOut();
            if (was) PutAway?.Invoke();
        }

        public void Open()
        {
            UseCurrentTheme();
            Update(); SetVolume(AppVolume.Get(media.ProcessName)); Pop(Idle);
        }

    }

    class SettingsWindow : Window
    {
        static readonly Dictionary<Act, string> Names = new Dictionary<Act, string>
        {
            [Act.PlayPause] = "Play or pause", [Act.Next] = "Next song", [Act.Previous] = "Previous song",
            [Act.VolumeDown] = "Music quieter", [Act.VolumeUp] = "Music louder", [Act.Panel] = "Big panel, again for the small one",
        };
        readonly Settings cfg;
        readonly Hotkeys keys;
        readonly Dictionary<Act, Button> buttons = new Dictionary<Act, Button>();
        readonly TextBlock hint = Note("");
        readonly TabControl tabs = new TabControl { Margin = new Thickness(20, 16, 20, 0) };
        // All pages share one spot, so the window is as tall as the longest and keeps its size.
        readonly Grid pages = new Grid { Margin = new Thickness(20, 16, 20, 20) };
        readonly ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        const string Help = "Click a shortcut, then press the new keys. Esc cancels.";
        Act? capturing;

        public SettingsWindow(Settings cfg, Hotkeys keys, Updater updater, Action update, Action preview, Action previewLook, Action quit)
        {
            this.cfg = cfg; this.keys = keys;
            Title = "Game Music Overlay"; Width = 500; SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = Look.Font; FontSize = 14; Background = Look.Card; Foreground = Look.Text;
            Resources = (ResourceDictionary)XamlReader.Parse(Styles);
            SourceInitialized += (s, e) => Native.DarkTitleBar(new WindowInteropHelper(this).Handle);

            // Scrolls on screens too short for the longest page.
            MaxHeight = SystemParameters.WorkArea.Height;
            var body = new DockPanel();
            DockPanel.SetDock(tabs, Dock.Top);
            body.Children.Add(tabs);
            body.Children.Add(scroll);
            Content = body;
            scroll.Content = pages;
            tabs.SelectionChanged += (s, e) =>
            {
                Stop();
                for (var i = 0; i < pages.Children.Count; i++) pages.Children[i].Visibility = i == tabs.SelectedIndex ? Visibility.Visible : Visibility.Hidden;
                scroll.ScrollToTop();
            };

            Page("Popup",
                Group(
                    Row("Look", LookPicker(previewLook)),
                    Row("Size", Stepper(() => cfg.Size + "%", by => cfg.Size = Math.Max(70, Math.Min(130, cfg.Size + by * 10)), "Smaller", "Larger", preview)),
                    Row("Where it appears in other games", CornerPicker(preview)),
                    Row("Undo dragging", PutBack())),
                Head("When it shows"),
                Group(
                    Row("Show it when the song changes", Switch("Show it when the song changes", cfg.PopupOnChange, v => { cfg.PopupOnChange = v; cfg.Save(); })),
                    Row("Stays for", Stepper(() => cfg.Seconds == 1 ? "1 second" : cfg.Seconds + " seconds", by => cfg.Seconds = Math.Max(1, Math.Min(10, cfg.Seconds + by)), "Shorter", "Longer", preview)),
                    Row("Keep it on screen", Switch("Keep it on screen", cfg.Pinned, v => { cfg.Pinned = v; cfg.Save(); preview(); }))),
                Head("Outside games"),
                Group(Row("Small pill at the top", Switch("Small pill at the top outside games", cfg.Pill, v => { cfg.Pill = v; cfg.Save(); preview(); }))));

            var rows = Names.Keys.Select(a =>
            {
                var b = new Button { MinWidth = 116 };
                b.Click += (s, e) => { Stop(); capturing = a; keys.Clear(); b.Content = "Press keys..."; b.Tag = "on"; hint.Text = Help; };
                buttons[a] = b;
                return Row(Names[a], b);
            }).ToArray();
            Page("Shortcuts", Group(rows), hint);

            Page("Controller",
                Group(Row("Use shortcuts in", PadPicker())),
                Head("Playback"),
                Group(
                    Row("Volume", Keys("Hold LB, right stick up or down")),
                    Row("Play or pause", Keys("Hold LB, click right stick")),
                    Row("Big panel", Keys("Hold LB, keep right stick clicked"))),
                Head("Change the song"),
                Group(
                    Row("Forza Horizon", Keys("D-pad left or right")),
                    Row("Other games", Keys("Hold LB, right stick left or right"))),
                Note("In Forza, unbind Radio, Telemetry and Forza Link from D-pad left and right in the game's controller settings."));

            var version = new Button { MinWidth = 116 };
            void ShowUpdate() { version.Content = updater.Label; version.IsEnabled = !updater.Busy; version.Tag = updater.Available != null ? "on" : null; }
            version.Click += (s, e) => update();
            updater.Changed += ShowUpdate;
            Closed += (s, e) => updater.Changed -= ShowUpdate;
            ShowUpdate();
            var close = new Button { MinWidth = 116, Content = "Quit" };
            close.Click += (s, e) => quit();
            Page("General",
                Group(Row("Start when I sign in", Switch("Start when I sign in", Settings.StartWithWindows, v => Settings.StartWithWindows = v))),
                Head("Updates"),
                Group(
                    Row("Version " + Updater.Current, version),
                    Row("Tell me about new versions", Switch("Tell me about new versions", cfg.CheckUpdates, v => { cfg.CheckUpdates = v; cfg.Save(); }))),
                Head("Quit"),
                Group(Row("Close the app completely", close)),
                Note("The popup, shortcuts and icon by the clock stop until you open the app again."));

            tabs.SelectedIndex = 0;
            PreviewKeyDown += OnKey;
            Deactivated += (s, e) => Stop();
            Closed += (s, e) => Stop();
            Refresh();
        }

        const string Styles = @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='Button'>
    <Setter Property='Foreground' Value='White'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Height' Value='32'/><Setter Property='Padding' Value='12,0'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
      <Border x:Name='b' Background='#14FFFFFF' BorderBrush='#26FFFFFF' BorderThickness='1' CornerRadius='8' Padding='{TemplateBinding Padding}'>
        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='#28FFFFFF'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#99FFFFFF'/></Trigger>
        <Trigger Property='Tag' Value='on'><Setter TargetName='b' Property='Background' Value='White'/><Setter Property='Foreground' Value='#15161A'/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='TabControl'>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TabControl'>
      <Border Background='#0DFFFFFF' CornerRadius='12' Padding='4'><UniformGrid Rows='1' IsItemsHost='True'/></Border></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='TabItem'>
    <Setter Property='Foreground' Value='#C4C7CE'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TabItem'>
      <Border x:Name='b' Height='32' Background='Transparent' BorderBrush='Transparent' BorderThickness='1' CornerRadius='8'>
        <ContentPresenter ContentSource='Header' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='#14FFFFFF'/></Trigger>
        <Trigger Property='IsSelected' Value='True'><Setter TargetName='b' Property='Background' Value='#28FFFFFF'/><Setter Property='Foreground' Value='White'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#99FFFFFF'/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='CheckBox'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
      <Border x:Name='t' Width='44' Height='24' CornerRadius='12' Background='#14FFFFFF' BorderBrush='#66FFFFFF' BorderThickness='1'>
        <Ellipse x:Name='k' Width='14' Height='14' Fill='#C4C7CE' HorizontalAlignment='Left' Margin='4,0'/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsChecked' Value='True'><Setter TargetName='t' Property='Background' Value='White'/>
          <Setter TargetName='k' Property='Fill' Value='#15161A'/><Setter TargetName='k' Property='HorizontalAlignment' Value='Right'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='t' Property='BorderBrush' Value='White'/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='RadioButton'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'>
      <Border Background='Transparent' Padding='5'>
        <Border x:Name='r' Width='30' Height='13' CornerRadius='4' Background='#33FFFFFF' BorderBrush='Transparent' BorderThickness='1'/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='r' Property='Background' Value='#66FFFFFF'/></Trigger>
        <Trigger Property='IsChecked' Value='True'><Setter TargetName='r' Property='Background' Value='White'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='r' Property='BorderBrush' Value='#C4C7CE'/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
</ResourceDictionary>";

        void Page(string name, params UIElement[] parts)
        {
            var p = new StackPanel { Visibility = Visibility.Hidden };
            foreach (var x in parts) p.Children.Add(x);
            pages.Children.Add(p);
            tabs.Items.Add(new TabItem { Header = name });
        }

        /// The names of the tabs, and a way to open one, for the pictures.
        public IEnumerable<string> Tabs => tabs.Items.Cast<TabItem>().Select(t => (string)t.Header);
        public void Turn(string name) => tabs.SelectedIndex = Tabs.ToList().IndexOf(name);

        static TextBlock Note(string t) => new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 8, 0, 0), FontSize = 12, Foreground = Look.Dim };

        static TextBlock Keys(string t) => new TextBlock { Text = t, Foreground = Look.Dim };

        static TextBlock Head(string t) => new TextBlock { Text = t, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Look.Dim, Margin = new Thickness(2, 14, 0, 8) };

        /// Rows on a slightly lighter rounded block, with thin lines between them.
        static UIElement Group(params UIElement[] rows)
        {
            var s = new StackPanel();
            for (int i = 0; i < rows.Length; i++)
                s.Children.Add(new Border { Child = rows[i], BorderBrush = Look.B("#14FFFFFF"), BorderThickness = new Thickness(0, i == 0 ? 0 : 1, 0, 0), Padding = new Thickness(0, 7, 0, 7) });
            return new Border { Background = Look.B("#0DFFFFFF"), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 3, 12, 3), Child = s };
        }

        static UIElement Row(string label, FrameworkElement control)
        {
            var d = new DockPanel { MinHeight = 32 };
            control.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(control, Dock.Right);
            d.Children.Add(control);
            d.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
            return d;
        }

        static CheckBox Switch(string name, bool on, Action<bool> set)
        {
            var c = new CheckBox { IsChecked = on };
            System.Windows.Automation.AutomationProperties.SetName(c, name);
            c.Click += (s, e) => set(c.IsChecked == true);
            return c;
        }

        /// Forgets every spot the windows were dragged to.
        Button PutBack()
        {
            var b = new Button { Content = "Put back", MinWidth = 116, IsEnabled = cfg.Spots.Count > 0 };
            b.Click += (s, e) => { cfg.Spots.Clear(); cfg.Save(); b.Content = "Done"; b.IsEnabled = false; };
            return b;
        }

        FrameworkElement Stepper(Func<string> text, Action<int> change, string less, string more, Action preview)
        {
            var value = new TextBlock { Text = text(), Width = 84, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Button Step(string sign, string name, int by)
            {
                var b = new Button { Content = sign, Width = 32, Padding = new Thickness(0) };
                System.Windows.Automation.AutomationProperties.SetName(b, name);
                b.Click += (s, e) => { change(by); value.Text = text(); cfg.Save(); preview(); };
                return b;
            }
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            p.Children.Add(Step("\u2212", less, -1)); p.Children.Add(value); p.Children.Add(Step("+", more, 1));
            return p;
        }

        /// Automatic follows the game in front; the others keep one look everywhere and show it straight away.
        FrameworkElement LookPicker(Action preview)
        {
            var p = new WrapPanel();
            var all = new List<Button>();
            foreach (LookChoice c in Enum.GetValues(typeof(LookChoice)))
            {
                var b = new Button { Content = c.ToString(), Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 6, 6), Tag = cfg.Look == c ? "on" : null };
                b.Click += (s, e) => { foreach (var x in all) x.Tag = x == b ? "on" : null; cfg.Look = c; cfg.Save(); preview(); };
                all.Add(b); p.Children.Add(b);
            }
            return p;
        }

        FrameworkElement PadPicker()
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            var all = new List<Button>();
            foreach (var c in new[] { PadUse.Off, PadUse.Forza, PadUse.AllGames })
            {
                var name = c == PadUse.Off ? "Nothing" : c == PadUse.Forza ? "Forza Horizon" : "All games";
                var b = new Button { Content = name, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(all.Count == 0 ? 0 : 6, 0, 0, 0), Tag = cfg.Pad == c ? "on" : null };
                b.Click += (s, e) => { foreach (var x in all) x.Tag = x == b ? "on" : null; cfg.Pad = c; cfg.Save(); };
                all.Add(b); p.Children.Add(b);
            }
            return p;
        }

        /// A tiny screen: click the corner where the popup should go.
        FrameworkElement CornerPicker(Action preview)
        {
            var g = new Grid { Width = 116, Height = 66 };
            g.Children.Add(new Border { Background = Look.B("#66000000"), BorderBrush = Look.B("#40FFFFFF"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) });
            foreach (Corner c in Enum.GetValues(typeof(Corner)))
            {
                var name = new[] { "Top left", "Top right", "Bottom left", "Bottom right" }[(int)c];
                var r = new RadioButton
                {
                    IsChecked = cfg.Corner == c, ToolTip = name, Margin = new Thickness(3),
                    HorizontalAlignment = c == Corner.TopLeft || c == Corner.BottomLeft ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                    VerticalAlignment = c == Corner.TopLeft || c == Corner.TopRight ? VerticalAlignment.Top : VerticalAlignment.Bottom,
                };
                System.Windows.Automation.AutomationProperties.SetName(r, name);
                r.Click += (s, e) => { cfg.Corner = c; cfg.Spots.Remove("Popup." + Settings.Desktop); cfg.Spots.Remove("Panel." + Settings.Desktop); cfg.Save(); Theme.CornerUntil = DateTime.UtcNow.AddSeconds(cfg.Seconds); preview(); };
                g.Children.Add(r);
            }
            return g;
        }

        void Stop()
        {
            if (capturing == null) return;
            capturing = null; keys.Apply(cfg); Refresh();
        }

        void Refresh()
        {
            foreach (var b in buttons) { b.Value.Content = cfg.Keys[b.Key].ToString(); b.Value.Tag = null; }
            hint.Text = keys.Failed.Count == 0 ? Help
                : "Another app already uses: " + string.Join(", ", keys.Failed.Select(a => cfg.Keys[a].ToString())) + ". Pick different keys.";
        }

        void OnKey(object s, KeyEventArgs e)
        {
            if (capturing == null) return;
            e.Handled = true;
            var k = e.Key == Key.System ? e.SystemKey : e.Key;
            if (k == Key.Escape) { Stop(); return; }
            if (k == Key.LeftAlt || k == Key.RightAlt || k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftShift
                || k == Key.RightShift || k == Key.LWin || k == Key.RWin || k == Key.None) return;
            uint mods = 0;
            var m = Keyboard.Modifiers;
            if ((m & ModifierKeys.Alt) != 0) mods |= Native.MOD_ALT;
            if ((m & ModifierKeys.Control) != 0) mods |= Native.MOD_CONTROL;
            if ((m & ModifierKeys.Shift) != 0) mods |= Native.MOD_SHIFT;
            var combo = new Combo(mods, (uint)KeyInterop.VirtualKeyFromKey(k));
            if (combo.Vk == 0) return;
            if (!Combo.Allowed(combo.Mods, combo.Vk)) { hint.Text = "Add Ctrl or Alt to that key, or you couldn't type with it any more."; return; }
            foreach (var other in cfg.Keys)
                if (other.Key != capturing && other.Value.Equals(combo)) { hint.Text = combo + " is already used for: " + Names[other.Key] + "."; return; }
            cfg.Keys[capturing.Value] = combo;
            cfg.Save();
            Stop();
        }
    }
}
