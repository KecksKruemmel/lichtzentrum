using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Lettering
{
    static readonly Typeface face = new Typeface(new FontFamily("Segoe UI Variable Small, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    public static readonly Brush Bright = Solid(236, 236, 240), Soft = Solid(168, 168, 178), Dim = Solid(112, 112, 122);

    static Brush Solid(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }

    public static double Wide(string text, double size, double gap) { return text.Sum(c => new FormattedText(c.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Bright, 1.0).WidthIncludingTrailingWhitespace + gap); }

    public static void Draw(DrawingContext d, string text, double x, double y, double size, Brush brush, double gap, double align, double room = 9999)
    {
        Func<string, List<FormattedText>> set = t => t.Select(c => new FormattedText(c.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, brush, 1.0)).ToList();
        Func<List<FormattedText>, double> wide = l => l.Sum(f => f.WidthIncludingTrailingWhitespace) + gap * Math.Max(0, l.Count - 1);
        var letters = set(text);
        while (wide(letters) > room && text.Length > 2) letters = set((text = text.Substring(0, text.Length - 1)) + "…");
        x -= wide(letters) * align;
        foreach (var f in letters)
        {
            d.DrawText(f, new Point(x, y - f.Height / 2));
            x += f.WidthIncludingTrailingWhitespace + gap;
        }
    }
}

sealed class Tile : Button
{
    static readonly Brush face = Fill(205, 30, 30, 35), faceOver = Fill(225, 44, 43, 49);
    static readonly Pen edge = new Pen(Fill(255, 54, 54, 62), 1), focus = new Pen(Fill(200, 255, 200, 170), 1.5);
    public static Color Accent = Color.FromRgb(255, 184, 145);
    public Func<string> Text = () => "", Value;
    public Func<bool> Lit = () => false;
    public WriteableBitmap Image;
    public Func<Rgb[]> Colors;
    public bool Tab;
    public event Action Other;
    string shown = "";

    static Brush Fill(byte a, byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromArgb(a, r, g, b)); x.Freeze(); return x; }

    public void Refresh()
    {
        string now = Text() + "|" + (Value == null ? "" : Value()) + "|" + Lit() + (Lit() ? Accent.ToString() : "") + (Colors == null ? "" : string.Concat(Colors().Select(State.ToHex)));
        if (now == shown) return;
        shown = now;
        InvalidateVisual();
    }

    protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); InvalidateVisual(); }
    protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); InvalidateVisual(); }
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { if (Other != null) Other(); e.Handled = true; }
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e) { base.OnIsKeyboardFocusedChanged(e); InvalidateVisual(); }

    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight;
        bool lit = Lit();
        var accent = new SolidColorBrush(Accent);
        if (Tab)
        {
            d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
            Lettering.Draw(d, Text(), w / 2, h / 2, 9.5, lit ? Lettering.Bright : IsMouseOver ? Lettering.Soft : Lettering.Dim, 0.5, 0.5);
            if (lit)
            {
                d.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(60, Accent.R, Accent.G, Accent.B)), null, new Rect(5, h - 6, w - 10, 6), 3, 3);
                d.DrawRoundedRectangle(accent, null, new Rect(8, h - 4, w - 16, 2), 1, 1);
            }
        }
        else
        {
            d.DrawRoundedRectangle(IsMouseOver ? faceOver : face, lit ? new Pen(accent, 1.5) : edge, new Rect(0.75, 0.75, w - 1.5, h - 1.5), 5, 5);
            if (lit) d.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(34, Accent.R, Accent.G, Accent.B)), null, new Rect(1.5, 1.5, w - 3, h - 3), 4, 4);
            Brush text = lit ? Lettering.Bright : Lettering.Soft;
            if (Image != null)
            {
                d.PushClip(new RectangleGeometry(new Rect(5, 5, w - 10, h - 25), 3, 3));
                d.DrawImage(Image, new Rect(4, 4, w - 8, h - 23));
                d.Pop();
                Lettering.Draw(d, Text(), w / 2, h - 10.5, 9.5, text, 0.9, 0.5, w - 8);
            }
            else if (Colors != null)
            {
                Rgb[] c = Colors();
                for (int i = 0; i < c.Length; i++) d.DrawRoundedRectangle(new SolidColorBrush(Panel.Screen(c[i])), null, new Rect(9 + (w - 18) / c.Length * i, h - 13, (w - 18) / c.Length - 2, 4), 2, 2);
                Lettering.Draw(d, Text(), w / 2, h / 2 - 5, 10, text, 0.9, 0.5, w - 12);
            }
            else if (Value != null)
            {
                Lettering.Draw(d, Text(), 12, h / 2, 10, Lettering.Soft, 1.1, 0);
                Lettering.Draw(d, Value(), w - 12, h / 2, 10, lit ? accent : Lettering.Bright, 1.1, 1);
            }
            else Lettering.Draw(d, Text(), w / 2, h / 2, 10, text, 1.1, 0.5, w - 10);
        }
        if (IsKeyboardFocused && InputManager.Current.MostRecentInputDevice is KeyboardDevice) d.DrawRoundedRectangle(null, focus, new Rect(0.75, 0.75, w - 1.5, h - 1.5), 5, 5);
    }
}

sealed class Bar : Slider
{
    static readonly Brush groove = new SolidColorBrush(Color.FromRgb(52, 52, 60));
    public Func<double, string> Write;
    public string Label;

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); CaptureMouse(); Pull(e); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Pull(e); }
    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e) { ReleaseMouseCapture(); e.Handled = true; }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { Value += SmallChange * Math.Sign(e.Delta); e.Handled = true; }
    protected override void OnValueChanged(double before, double now) { base.OnValueChanged(before, now); InvalidateVisual(); }
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e) { base.OnIsKeyboardFocusedChanged(e); InvalidateVisual(); }
    void Pull(MouseEventArgs e) { Value = Minimum + (Maximum - Minimum) * Math.Max(0, Math.Min(1, (e.GetPosition(this).X - 6) / (ActualWidth - 12))); }

    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, at = 6 + (w - 12) * (Value - Minimum) / (Maximum - Minimum), y = ActualHeight - 9;
        var accent = new SolidColorBrush(Tile.Accent);
        Hit.Draw(d, this, 5);
        Lettering.Draw(d, Label, 6, 9, 9.5, Lettering.Soft, 1.1, 0);
        Lettering.Draw(d, Write(Value), w - 6, 9, 9.5, Lettering.Bright, 0.8, 1);
        d.DrawRoundedRectangle(groove, null, new Rect(6, y - 1.5, w - 12, 3), 1.5, 1.5);
        d.DrawRoundedRectangle(accent, null, new Rect(6, y - 1.5, Math.Max(0, at - 6), 3), 1.5, 1.5);
        d.DrawEllipse(Lettering.Bright, null, new Point(at, y), 5, 5);
    }
}

sealed class KeyMap : Control
{
    static readonly Pen rim = new Pen(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), 1);
    readonly Channel keys;
    readonly Func<State> state;
    public event Action<int, bool> Painted;
    int last = -1;

    public KeyMap(Channel keys, Func<State> state) { this.keys = keys; this.state = state; }

    Rect Place(int i)
    {
        double w = ActualWidth / 23, h = ActualHeight / 11;
        return new Rect(keys.X[i] * (ActualWidth - w) + 1.5, keys.Y[i] * (ActualHeight - h) + 1.5, w - 3, h - 3);
    }

    void Use(MouseEventArgs e)
    {
        Point p = e.GetPosition(this);
        for (int i = 0; i < Math.Min(keys.X.Length, keys.Y.Length); i++)
        {
            var r = Place(i);
            r.Inflate(1.5, 1.5);
            if (!r.Contains(p)) continue;
            if (i != last && Painted != null) Painted(i, e.RightButton != MouseButtonState.Pressed);
            last = i;
            return;
        }
    }

    protected override void OnMouseDown(MouseButtonEventArgs e) { last = -1; CaptureMouse(); Use(e); e.Handled = true; }
    protected override void OnMouseUp(MouseButtonEventArgs e) { ReleaseMouseCapture(); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Use(e); }

    protected override void OnRender(DrawingContext d)
    {
        d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (keys.X.Length < 2)
        {
            Lettering.Draw(d, "TASTATUR NICHT VERBUNDEN", ActualWidth / 2, ActualHeight / 2, 11, Lettering.Dim, 1.6, 0.5);
            return;
        }
        var s = state();
        Rgb rest = State.FromHsv(s.Hue, s.Saturation, 1);
        for (int i = 0; i < Math.Min(keys.X.Length, keys.Y.Length); i++)
        {
            string hex;
            bool own = s.Keys.TryGetValue(i, out hex);
            Color c = Panel.Screen(own ? State.Parse(hex) : rest * 0.10);
            d.DrawRoundedRectangle(new SolidColorBrush(c), own ? rim : null, Place(i), 3, 3);
            string label = KeyNumbers.Label(i < keys.Keys.Length ? keys.Keys[i] : 0);
            Rect r = Place(i);
            if (label != "") Lettering.Draw(d, label, r.X + r.Width / 2, r.Y + r.Height / 2, 9, 0.3 * c.R + 0.59 * c.G + 0.11 * c.B > 120 ? Brushes.Black : own ? Lettering.Bright : Lettering.Soft, 0, 0.5);
        }
    }
}

sealed class Curves : Control
{
    const double Left = 190, Right = 652, Top = 34, Row = 78, Tall = 52;
    static readonly Pen line = new Pen(new SolidColorBrush(Color.FromRgb(44, 44, 52)), 1);
    int[] now = { Values.Missing, Values.Missing, Values.Missing, Values.Missing };
    int[][] history = { };
    double mouse = -1;

    public void Read() { now = Values.Now(); history = Values.History; InvalidateVisual(); }

    protected override void OnMouseMove(MouseEventArgs e) { mouse = e.GetPosition(this).X; InvalidateVisual(); }
    protected override void OnMouseLeave(MouseEventArgs e) { mouse = -1; InvalidateVisual(); }

    static string Write(int value, int which) { return value == Values.Missing ? "–" : value + (which == 2 ? " °C" : " %"); }

    protected override void OnRender(DrawingContext d)
    {
        d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        int end = Values.Minute, start = end - Values.Day;
        Func<int, double> at = minute => Left + (Right - Left) * (minute - start) / Values.Day;
        Lettering.Draw(d, "JETZT", 20, 16, 10, Lettering.Soft, 1.6, 0);
        Lettering.Draw(d, "LETZTE 24 STUNDEN", Left, 16, 10, Lettering.Soft, 1.6, 0);
        bool over = mouse >= Left && mouse <= Right && history.Length > 0;
        int[] near = over ? history.OrderBy(h => Math.Abs(at(h[0]) - mouse)).First() : null;
        if (over && Math.Abs(at(near[0]) - mouse) > 8) near = null;
        if (near != null) Lettering.Draw(d, new DateTime(1970, 1, 1).AddMinutes(near[0]).ToLocalTime().ToString("HH:mm"), Right, 16, 10, Lettering.Bright, 0.8, 1);
        var accent = new SolidColorBrush(Tile.Accent);
        for (int k = 0; k < 4; k++)
        {
            double y = Top + k * Row;
            Lettering.Draw(d, Values.Names[k], 20, y + 8, 9.5, Lettering.Dim, 1.1, 0);
            Lettering.Draw(d, Write(now[k], k), 20, y + 32, 22, Lettering.Bright, 0, 0);
            d.DrawLine(line, new Point(Left, y), new Point(Right, y));
            d.DrawLine(line, new Point(Left, y + Tall), new Point(Right, y + Tall));
            var shape = new StreamGeometry();
            using (var g = shape.Open())
            {
                int before = int.MinValue / 2;
                foreach (var h in history.Where(h => h[k + 1] != Values.Missing))
                {
                    var p = new Point(at(h[0]), y + Tall - Tall * Math.Min(100, h[k + 1]) / 100.0);
                    if (h[0] - before > 3) g.BeginFigure(p, false, false); else g.LineTo(p, true, true);
                    before = h[0];
                }
            }
            d.DrawGeometry(null, new Pen(accent, 1.5) { LineJoin = PenLineJoin.Round }, shape);
            if (near == null || near[k + 1] == Values.Missing) continue;
            double x = at(near[0]), dot = y + Tall - Tall * Math.Min(100, near[k + 1]) / 100.0;
            d.DrawLine(line, new Point(x, y), new Point(x, y + Tall));
            d.DrawEllipse(Lettering.Bright, null, new Point(x, dot), 3, 3);
            Lettering.Draw(d, Write(near[k + 1], k), x > Right - 60 ? x - 8 : x + 8, y + 9, 10, Lettering.Bright, 0.4, x > Right - 60 ? 1 : 0);
        }
        for (int h = 0; h <= 24; h += 6) Lettering.Draw(d, h == 24 ? "JETZT" : "-" + (24 - h) + " H", Left + (Right - Left) * h / 24.0, H, 9, Lettering.Dim, 0.6, h / 24.0);
        if (history.Length < 2) Lettering.Draw(d, "DER VERLAUF FÜLLT SICH, EIN WERT JE MINUTE", (Left + Right) / 2, Top + Tall / 2, 9.5, Lettering.Dim, 1, 0.5);
    }

    const double H = 349;
}

sealed class Pages : Canvas
{
    public const int W = 672, H = 360;
    public static readonly string[] Names = { "Zimmer", "Effekte", "Kanäle", "Tasten", "Szenen", "Apps", "Farben", "Werte", "Spiele", "Mehr" };
    static readonly int[] cycles = { 0, 1, 5, 15, 30, 60 }, idles = { 0, 5, 10, 20, 30, 60 };
    const int PreviewW = 16, PreviewH = 4;
    readonly Engine engine;
    readonly Canvas body = new Canvas { Width = W, Height = H };
    readonly TranslateTransform slide = new TranslateTransform();
    readonly List<Tile> tiles = new List<Tile>();
    readonly List<KeyValuePair<string, WriteableBitmap>> previews = new List<KeyValuePair<string, WriteableBitmap>>();
    readonly Func<string> brush;
    readonly Games games;
    KeyMap map;
    Curves curves;
    readonly System.Windows.Threading.DispatcherTimer reading = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    readonly Bar[] gains = new Bar[12];
    string kept;
    Bar size, floor;
    string built = "", naming = "", note = "";
    double time, since, enter = 1;
    bool syncing;
    string[] open = { };

    public int Page { get; private set; }
    const int GamesAt = 8;

    public Pages(Engine engine, Func<string> brush, Games games)
    {
        this.games = games;
        this.engine = engine;
        this.brush = brush;
        Width = W;
        Height = H;
        Visibility = Visibility.Collapsed;
        Clip = new RectangleGeometry(new Rect(0, 0, W, H), 7, 7);
        var back = new LinearGradientBrush(Color.FromArgb(244, 13, 13, 16), Color.FromArgb(236, 20, 20, 25), 65);
        Background = back;
        body.RenderTransform = slide;
        Children.Add(body);
        reading.Tick += (s, e) => { if (!IsVisible) return; if (curves != null) curves.Read(); if (Page == GamesAt) Sync(); };
    }

    public void Go(int page, bool calm)
    {
        if (page == Page) return;
        reading.Stop();
        Page = page;
        built = "";
        note = "";
        if (page == 5) open = Desk.Open();
        Visibility = page == 0 ? Visibility.Collapsed : Visibility.Visible;
        enter = calm ? 1 : 0;
        Sync();
    }

    public void Sync()
    {
        if (Page == 0) return;
        var s = engine.State;
        string shape = Page + "|" + (Page == 2 ? s.Effect : Page == 3 ? engine.Channels[3].X.Length.ToString() : Page == 4 ? string.Join("|", s.Extra) : Page == 5 ? string.Join("|", s.Rules.Select(r => r.Split(';')[0])) + string.Join("|", open) : Page == GamesAt ? string.Join("|", Library.Names) : "");
        if (shape != built)
        {
            built = shape;
            body.Children.Clear();
            tiles.Clear();
            previews.Clear();
            map = null;
            curves = null;
            Array.Clear(gains, 0, gains.Length);
            size = floor = null;
            new Action[] { null, EffectPage, ChannelPage, KeyPage, ScenePage, ProgramPage, BalancePage, ValuePage, GamePage, MorePage }[Page]();
            since = 1;
            reading.IsEnabled = curves != null || Page == GamesAt;
        }
        syncing = true;
        for (int i = 0; i < gains.Length; i++) if (gains[i] != null && !gains[i].IsMouseCaptured) gains[i].Value = s.Gains[i];
        Tune tune = s.Tuned(s.Effect);
        if (size != null && !size.IsMouseCaptured) size.Value = tune.Size;
        if (floor != null && !floor.IsMouseCaptured) floor.Value = tune.Floor;
        syncing = false;
        Refresh();
    }

    void Refresh()
    {
        foreach (var t in tiles) t.Refresh();
        if (map != null) map.InvalidateVisual();
        if (size != null) { size.InvalidateVisual(); floor.InvalidateVisual(); }
    }

    public bool Advance(double step, bool calm)
    {
        if (Page == 0) return false;
        bool moving = enter < 1;
        enter = Math.Min(1, enter + step / 0.22);
        double left = Math.Pow(1 - enter, 3);
        body.Opacity = 1 - left;
        slide.X = 26 * left;
        since += step;
        if (Page == 1 && since > 0.066)
        {
            if (!calm) time += since;
            since = 0;
            Preview();
        }
        if (Page != 1) foreach (var t in tiles) if (t.Lit()) t.Refresh();
        return moving || Page == 1 && !calm;
    }

    void Preview()
    {
        var s = engine.State;
        double t = calmTime + time;
        var demo = Fx.Demo(State.FromHsv(s.Hue, s.Saturation, 1), State.FromHsv(s.SecondHue, s.SecondSaturation, 1), s.Saturation, t);
        var pixels = new int[PreviewW * PreviewH];
        foreach (var p in previews)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                Rgb c = Fx.Lamp(p.Key, demo, s.Tuned(p.Key), i % PreviewW / (PreviewW - 1.0), i / PreviewW / (PreviewH - 1.0), false, 3, i);
                pixels[i] = Rgb.Byte(Rgb.Screen(c.R)) << 16 | Rgb.Byte(Rgb.Screen(c.G)) << 8 | Rgb.Byte(Rgb.Screen(c.B));
            }
            p.Value.WritePixels(new Int32Rect(0, 0, PreviewW, PreviewH), pixels, PreviewW * 4, 0);
        }
    }

    const double calmTime = 7.3;

    T Put<T>(T control, string name, double x, double y, double w, double h, string tip = null) where T : Control
    {
        body.Children.Add(Hit.Place(control, name, x, y, w, h, tip));
        return control;
    }

    Tile Put(string name, Func<string> text, double x, double y, double w, double h, Action click, string tip = null)
    {
        var t = Put(new Tile { Text = text }, name, x, y, w, h, tip);
        t.Click += (s, e) => click();
        tiles.Add(t);
        return t;
    }

    void Say(string text, double x, double y, bool dim = false)
    {
        body.Children.Add(new Caption { Text = text, Dim = dim, IsHitTestVisible = false });
        Canvas.SetLeft(body.Children[body.Children.Count - 1], x);
        Canvas.SetTop(body.Children[body.Children.Count - 1], y);
    }

    sealed class Caption : FrameworkElement
    {
        public string Text;
        public bool Dim;
        protected override void OnRender(DrawingContext d) { Lettering.Draw(d, Text, 0, 0, Dim ? 9.5 : 10, Dim ? Lettering.Dim : Lettering.Soft, Dim ? 0.4 : 1.6, 0); }
    }

    static string Title(string name) { return name == "" ? "" : char.ToUpper(name[0]) + name.Substring(1); }

    void EffectPage()
    {
        for (int i = 0; i < State.Effects.Length; i++)
        {
            string effect = State.Effects[i];
            var tile = Put("Auswahl " + Title(effect), () => effect.ToUpper(), 12 + i % 7 * 93.2, 8 + i / 7 * 57.5, 88, 54, () => engine.Change(s => { s.Effect = effect; s.On = true; }), Panel.EffectTips[i]);
            tile.Lit = () => engine.State.Effect == effect;
            tile.Image = new WriteableBitmap(PreviewW, PreviewH, 96, 96, PixelFormats.Bgr32, null);
            RenderOptions.SetBitmapScalingMode(tile, BitmapScalingMode.Linear);
            previews.Add(new KeyValuePair<string, WriteableBitmap>(effect, tile.Image));
        }
    }

    void ChannelPage()
    {
        string[] choices = new[] { "" }.Concat(State.Effects.Where(State.IsOwn)).ToArray();
        Say("EIGENER EFFEKT JE KANAL", 20, 26);
        for (int i = 0; i < 4; i++)
        {
            int k = i;
            double y = 44 + 44 * i;
            string label = engine.Channels[k].Label;
            Action<int> roll = by => engine.Change(s => s.Own[k] = choices[(Array.IndexOf(choices, s.Own[k]) + by + choices.Length) % choices.Length]);
            Put(label + " voriger Effekt", () => "‹", 20, y, 34, 36, () => roll(-1));
            var tile = Put(label + " Effekt", () => label, 60, y, 330, 36, () => roll(1), "Klick: nächster Effekt. Rechtsklick: wieder wie alle");
            tile.Value = () => engine.State.Own[k] == "" ? "WIE ALLE" : engine.State.Own[k].ToUpper();
            tile.Lit = () => engine.State.Own[k] != "";
            tile.Other += () => engine.Change(s => s.Own[k] = "");
            Put(label + " nächster Effekt", () => "›", 396, y, 34, 36, () => roll(1));
        }
        Put("Alle Kanäle gleich", () => "ALLE GLEICH", 450, 44, 202, 36, () => engine.Change(s => s.Own = new[] { "", "", "", "" }));
        Say("Beispiel: PC auf Fest, Tastatur auf Tippen.", 450, 100, true);
        Say("Szenen merken sich das mit.", 450, 118, true);

        string effect = engine.State.Effect;
        Say("FEINSCHLIFF FÜR " + effect.ToUpper(), 20, 240);
        size = Put(new Bar { Minimum = 0.3, Maximum = 3, SmallChange = 0.1, LargeChange = 0.5, Label = "MUSTERGRÖSSE", Write = v => Math.Round(v * 100) + " %", Value = 1 }, "Mustergröße", 20, 258, 300, 40);
        floor = Put(new Bar { Minimum = 0, Maximum = 0.6, SmallChange = 0.05, LargeChange = 0.1, Label = "MINDESTLICHT", Write = v => Math.Round(v * 100) + " %" }, "Mindestlicht", 352, 258, 300, 40, "Dunkle Stellen werden nie dunkler als das");
        size.ValueChanged += (s, e) => Shape((ref Tune t) => t.Size = Math.Abs(size.Value - 1) < 0.04 ? 1 : Math.Round(size.Value, 2));
        floor.ValueChanged += (s, e) => Shape((ref Tune t) => t.Floor = Math.Round(floor.Value, 2));
        var back = Put("Richtung umkehren", () => "RICHTUNG", 20, 310, 300, 36, () => Shape((ref Tune t) => t.Back = !t.Back));
        back.Value = () => engine.State.Tuned(effect).Back ? "UMGEKEHRT" : "NORMAL";
        back.Lit = () => engine.State.Tuned(effect).Back;
        Put("Feinschliff zurücksetzen", () => "ZURÜCKSETZEN", 352, 310, 300, 36, () => Shape((ref Tune t) => t = Tune.Plain));
    }

    delegate void Edit(ref Tune tune);

    void Shape(Edit edit) { if (!syncing) engine.Change(s => edit(ref s.Tunes[Array.IndexOf(State.Effects, s.Effect)])); }

    void KeyPage()
    {
        map = Put(new KeyMap(engine.Channels[3], () => engine.State) { Focusable = false }, "Tastatur bemalen", 16, 12, 640, 268);
        map.Painted += (lamp, on) => Paint(new[] { lamp }, on);
        string[] names = { "WASD", "PFEILE", "F-TASTEN", "ZAHLEN", "RAND" };
        int[][] groups = { KeyNumbers.Wasd, KeyNumbers.Arrows, KeyNumbers.Functions, KeyNumbers.Digits, KeyNumbers.Edge };
        for (int i = 0; i < names.Length; i++)
        {
            string name = names[i];
            int[] group = groups[i];
            var tile = Put("Bemalen " + Title(name.ToLower()), () => name, 16 + i * 91.5, 290, 86, 32, () => Paint(Lamps(group), true), "Mit der eingestellten Farbe. Rechtsklick löscht");
            tile.Other += () => Paint(Lamps(group), false);
        }
        Put("Tastenfarben löschen", () => "ALLES LÖSCHEN", 16 + 5 * 91.5, 290, 182, 32, () => engine.Change(s => s.Keys = new Dictionary<int, string>()));
        Say("Links malen, rechts löschen. Die Farbe kommt vom Farbknopf, der Rest leuchtet in Farbe 1.", 20, 341, true);
    }

    IEnumerable<int> Lamps(int[] numbers) { return Enumerable.Range(0, engine.Channels[3].Keys.Length).Where(i => numbers.Contains(engine.Channels[3].Keys[i])); }

    void Paint(IEnumerable<int> lamps, bool on)
    {
        string color = brush();
        engine.Change(s =>
        {
            var next = new Dictionary<int, string>(s.Keys);
            foreach (int lamp in lamps) if (on) next[lamp] = color; else next.Remove(lamp);
            s.Keys = next;
            if (s.Effect != "eigen") s.Own[3] = "eigen";
        });
    }

    void ScenePage()
    {
        var s0 = engine.State;
        Say("MEINE SZENEN", 20, 26);
        Say(s0.Extra.Length + " von " + State.MaxExtra, 130, 26, true);
        for (int i = 0; i < s0.Extra.Length; i++)
        {
            string entry = s0.Extra[i], name = entry.Substring(0, entry.IndexOf(';')), scene = entry.Substring(name.Length + 1);
            string[] p = scene.Split(' ');
            double x = 20 + i % 4 * 160, y = 44 + i / 4 * 74;
            var tile = Put("Eigene Szene " + name, () => name.ToUpper(), x, y, 122, 64, () => engine.Change(s => s.Apply(scene)), Title(p[2]) + ", " + p[4] + " % hell");
            tile.Lit = () => engine.State.On && engine.State.Matches(scene);
            tile.Colors = () => p[1] == "-" ? new[] { State.Parse(p[0]) } : new[] { State.Parse(p[0]), State.Parse(p[1]) };
            Put("Szene " + name + " löschen", () => "×", x + 125, y, 27, 64, () => engine.Change(s =>
            {
                s.Extra = s.Extra.Where(e => e != entry).ToArray();
                s.Rules = s.Rules.Where(r => s.FindScene(r.Split(';')[1]) != null).ToArray();
            }));
        }
        Say("JETZIGES LICHT SPEICHERN", 20, 284);
        var box = new TextBox { Text = naming, MaxLength = 14, Width = 300, Height = 34, Background = new SolidColorBrush(Color.FromRgb(30, 30, 35)), Foreground = Lettering.Bright, CaretBrush = Lettering.Bright, BorderBrush = new SolidColorBrush(Color.FromRgb(70, 70, 80)), FontSize = 13, Padding = new Thickness(8, 7, 8, 0) };
        AutomationProperties.SetName(box, "Name der Szene");
        Canvas.SetLeft(box, 20);
        Canvas.SetTop(box, 302);
        body.Children.Add(box);
        box.TextChanged += (s, e) => naming = box.Text;
        Action store = () =>
        {
            bool ok = false;
            string name = naming;
            naming = "";
            engine.Change(s => ok = s.AddScene(name));
            if (!ok) naming = name;
            note = ok ? "" : State.CleanName(name) == "" ? "ERST EINEN NAMEN EINTIPPEN" : engine.State.Extra.Length >= State.MaxExtra ? "ALLE PLÄTZE BELEGT" : "NAME SCHON VERGEBEN";
            if (ok) box.Text = "";
            Refresh();
        };
        box.KeyDown += (s, e) => { if (e.Key == Key.Enter) { store(); e.Handled = true; } };
        Put("Szene speichern", () => note == "" ? "SPEICHERN" : note, 330, 302, 322, 34, store);
    }

    void ProgramPage()
    {
        var s0 = engine.State;
        Say("PROGRAMM VORN, SZENE AN", 20, 26);
        for (int i = 0; i < s0.Rules.Length; i++)
        {
            string file = s0.Rules[i].Split(';')[0];
            int slot = i;
            double y = 44 + i * 38;
            Func<State, string> scene = s => slot < s.Rules.Length ? s.Rules[slot].Split(';')[1] : "";
            var tile = Put("Regel " + file, () => Short(file), 20, y, 322, 33, () => engine.Change(s =>
            {
                var names = s.AllScenes.Select(p => p.Key).ToArray();
                int at = Array.FindIndex(names, n => string.Equals(n, scene(s), StringComparison.OrdinalIgnoreCase));
                s.Rules[slot] = file + ";" + names[(at + 1) % names.Length];
            }), "Klick: nächste Szene");
            tile.Value = () => scene(engine.State).ToUpper();
            Put("Regel " + file + " löschen", () => "×", 347, y, 27, 33, () => engine.Change(s => s.Rules = s.Rules.Where(r => !r.StartsWith(file + ";")).ToArray()));
        }
        if (s0.Rules.Length == 0)
        {
            Say("Noch keine Regel. Rechts ein offenes Programm", 20, 56, true);
            Say("anklicken, dann hier die Szene wählen. Danach", 20, 74, true);
            Say("kommt dein altes Licht von selbst zurück.", 20, 92, true);
        }
        Say("OFFENE PROGRAMME", 400, 26);
        var rest = open.Where(o => !s0.Rules.Any(r => r.StartsWith(o + ";", StringComparison.OrdinalIgnoreCase))).Take(9).ToArray();
        for (int i = 0; i < rest.Length; i++)
        {
            string file = rest[i];
            Put("Regel anlegen für " + file, () => "+  " + Short(file), 400, 44 + i * 30, 252, 26, () => engine.Change(s => { if (s.Rules.Length < State.MaxRules) s.Rules = s.Rules.Concat(new[] { file + ";zocken" }).ToArray(); }));
        }
        Put("Programme neu suchen", () => "NEU SUCHEN", 400, 314, 252, 33, () => { open = Desk.Open(); built = ""; Sync(); });
    }

    static string Short(string file)
    {
        string name = Path.GetFileNameWithoutExtension(file);
        return (name.Length > 20 ? name.Substring(0, 19) + "…" : name).ToUpper();
    }

    void BalancePage()
    {
        string[] colors = { "ROT", "GRÜN", "BLAU" };
        Say("FARBABGLEICH JE KANAL", 20, 26);
        for (int i = 0; i < 12; i++)
        {
            int slot = i;
            if (i % 3 == 0) Say(engine.Channels[i / 3].Label, 20, 72 + i / 3 * 54);
            var bar = gains[i] = Put(new Bar { Minimum = State.LeastGain, Maximum = 1, SmallChange = 0.01, LargeChange = 0.05, Label = colors[i % 3], Write = v => Math.Round(v * 100) + " %", Value = engine.State.Gains[i] }, engine.Channels[i / 3].Label + " Anteil " + Title(colors[i % 3].ToLower()), 120 + i % 3 * 180, 50 + i / 3 * 54, 170, 40);
            bar.ValueChanged += (s, e) => { if (!syncing) engine.Change(x => x.Gains[slot] = Math.Round(bar.Value, 2)); };
        }
        var white = Put("Weiß zum Abgleichen", () => kept == null ? "WEISS ZEIGEN" : "ZURÜCK ZU MEINEM LICHT", 20, 276, 300, 36, () =>
        {
            string old = kept;
            kept = old == null ? engine.State.Capture() : null;
            engine.Change(s => s.Apply(old ?? "FFFFFF - fest 50 100"));
        });
        white.Lit = () => kept != null;
        Put("Abgleich zurücksetzen", () => "ZURÜCKSETZEN", 352, 276, 300, 36, () => engine.Change(s => s.Gains = new State().Gains));
        Say("Weiß zeigen, dann je Kanal wegnehmen, was zu stark ist, bis alle gleich aussehen.", 20, 336, true);
    }

    void ValuePage()
    {
        curves = new Curves { Width = W, Height = H };
        AutomationProperties.SetName(curves, "Messwerte der letzten 24 Stunden");
        body.Children.Add(curves);
        curves.Read();
    }

    void GamePage()
    {
        string[] names = Library.Names;
        Say("SPIELE-LICHT, KLICK SCHALTET EIN SPIEL AUS", 20, 18);
        for (int i = 0; i < Math.Min(names.Length, 27); i++)
        {
            string name = names[i];
            bool live = Library.Live.Contains(name);
            var tile = Put("Spiel " + name, () => name, 20 + i % 3 * 214, 32 + i / 3 * 31, 204, 28, () => engine.Change(s => s.Mute = s.Mute.Contains(name) ? s.Mute.Where(n => n != name).ToArray() : s.Mute.Concat(new[] { name }).ToArray()), live ? tips[Array.IndexOf(Library.Live, name)] : "Farben aus dem Bild, Wucht aus dem Ton, roter Rand bei Treffern");
            tile.Value = () => !engine.State.Games || engine.State.Mute.Contains(name) ? "AUS" : engine.Gaming == name ? "SPIELT" : live ? "LIVE" : "BILD";
            tile.Lit = () => engine.Gaming == name;
        }
        var show = Put("Vorschau", () => "VORSCHAU", 20, 320, 418, 32, () => { if (games != null) games.Preview(); Refresh(); }, "Zeigt zehn Sekunden lang ein Beispiel. Noch ein Klick: nächstes Spiel");
        show.Value = () => games == null || games.Sampling == "" ? "ABSPIELEN" : games.Sampling;
        show.Lit = () => games != null && games.Sampling != "";
        var all = Put("Spiele-Licht gesamt", () => "GESAMT", 448, 320, 204, 32, () => engine.Change(s => s.Games = !s.Games));
        all.Value = () => engine.State.Games ? "AN" : "AUS";
        all.Lit = () => engine.State.Games;
    }

    static readonly string[] tips =
    {
        "Leben, Magazin, Nachladen, Rauch, Blendgranate, Feuer, Treffer, Kopfschuss, Bombe, Rundenende",
        "Panzer: Besatzung und Tempo. Flugzeug: Höhe, Schub, Nachbrenner, Sprit, Bodenwarnung. Dazu Sieg und Niederlage",
        "Drehzahl, Tempo, Blinker, Bremse, Schaltlicht, Hitze, Aufprall",
        "Herzen, Hunger, Luft, Feuer, Wasser, Höhlen, Nether und End, Levelaufstieg. Ohne die Mod: Farben aus dem Bild"
    };

    void MorePage()
    {
        Func<int, string> minutes = m => m == 0 ? "AUS" : m == 1 ? "JEDE MINUTE" : "ALLE " + m + " MIN";
        Func<int[], int, int> next = (list, now) => list[(Array.IndexOf(list, now) + 1) % list.Length];
        Say("AUTOMATIK", 20, 26);
        Option("Wechsel", "Holt der Reihe nach Szenen oder Effekte", 20, 44, () => minutes(engine.State.Cycle), () => engine.State.Cycle > 0, () => engine.Change(s => s.Cycle = next(cycles, s.Cycle)));
        Option("Wechselt durch", null, 20, 86, () => engine.State.CycleEffects ? "EFFEKTE" : "SZENEN", () => false, () => engine.Change(s => s.CycleEffects = !s.CycleEffects));
        Option("Leerlauf dunkel", "Ohne Maus und Tastatur wird es dunkel. Videos und Spiele zählen als Benutzung", 20, 128, () => engine.State.Idle == 0 ? "AUS" : "NACH " + engine.State.Idle + " MIN", () => engine.State.Idle > 0, () => engine.Change(s => s.Idle = next(idles, s.Idle)));
        Say("PROGRAMM", 352, 26);
        Option("Tastenkürzel", "Strg+Alt mit L, Bild auf, Bild ab, Pos1", 352, 44, () => engine.State.Hotkeys ? "AN" : "AUS", () => engine.State.Hotkeys, () => engine.Change(s => s.Hotkeys = !s.Hotkeys));
        Option("Mit Windows starten", null, 352, 86, () => Startup.On ? "AN" : "AUS", () => Startup.On, () => { Startup.On = !Startup.On; Refresh(); });
        Option("Spiele-Licht", "Das laufende Spiel steuert das Licht. Einzelne Spiele stehen auf der Seite Spiele", 352, 128, () => engine.Gaming != "" ? engine.Gaming : engine.State.Games ? "AN" : "AUS", () => engine.State.Games, () => engine.Change(s => s.Games = !s.Games));
        Say("SICHERUNG", 20, 200);
        Put("Einstellungen sichern", () => "ALLES IN DATEI SICHERN", 20, 218, 300, 36, () => Files(true));
        Put("Einstellungen laden", () => "AUS DATEI LADEN", 352, 218, 300, 36, () => Files(false));
        Say("Tastenkürzel: Strg+Alt+L an/aus, Bild auf und ab heller und dunkler, Pos1 nächste Szene.", 20, 290, true);
        Say("Tipp-Effekte merken sich nur Ort und Zeit eines Anschlags, Ton und Bildschirm bleiben im Arbeitsspeicher.", 20, 310, true);
        Say("RAM-Licht geht nur über einen Treiber tief im System. Den hat diese App absichtlich nicht.", 20, 330, true);
    }

    void Option(string name, string tip, double x, double y, Func<string> value, Func<bool> lit, Action click)
    {
        var tile = Put(name, () => name.ToUpper(), x, y, 300, 36, click, tip);
        tile.Value = value;
        tile.Lit = lit;
    }

    void Files(bool store)
    {
        Microsoft.Win32.FileDialog dialog = store ? (Microsoft.Win32.FileDialog)new Microsoft.Win32.SaveFileDialog { FileName = "Lichtzentrum.licht" } : new Microsoft.Win32.OpenFileDialog();
        dialog.Filter = "Lichtzentrum|*.licht";
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        try
        {
            if (store) File.WriteAllText(dialog.FileName, engine.State.Save());
            else if (new FileInfo(dialog.FileName).Length < 65536) engine.Replace(State.Load(File.ReadAllText(dialog.FileName)));
        }
        catch (IOException e) { MessageBox.Show(Window.GetWindow(this), e.Message, "Lichtzentrum"); }
        catch (UnauthorizedAccessException e) { MessageBox.Show(Window.GetWindow(this), e.Message, "Lichtzentrum"); }
    }
}

static class Startup
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "Lichtzentrum";

    public static bool On
    {
        get { using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Key)) return key != null && key.GetValue(Name) != null; }
        set
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Key))
            {
                if (value) key.SetValue(Name, "\"" + System.Reflection.Assembly.GetEntryAssembly().Location + "\" --still");
                else key.DeleteValue(Name, false);
            }
        }
    }
}
