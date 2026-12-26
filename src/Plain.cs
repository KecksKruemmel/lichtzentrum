using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

sealed class Plain : Window
{
    const int W = 1280, H = 820, KnobX = 924, KnobY = 224, Nap = 3, Level = 4, Clock = 8;
    static readonly int[] dialX = { 812, 924, 1036, 1164, 262, 398, 534, 670, 1036, 1164 }, leverX = { 96, 196, 332, 468, 604, 812, 924 };
    static readonly string[] titles = Pages.Names.Concat(new[] { "Aussehen" }).ToArray();
    static readonly string[] marks = { "alltag", "fokus", "film", "zocken", "party", "nacht" };
    static readonly Typeface text = new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), strong = new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    static readonly Pen[] rainbow = Enumerable.Range(0, 72).Select(i => { var p = new Pen(new SolidColorBrush(Panel.Screen(State.FromHsv(i * 5, 0.8, 1))), 15); p.Freeze(); return p; }).ToArray();
    readonly Engine engine;
    readonly bool hidden;
    readonly Canvas canvas = new Canvas { Width = W, Height = H };
    readonly Pages pages;
    readonly Room room;
    readonly List<Action> syncs = new List<Action>();
    readonly List<Control> alive = new List<Control>();
    readonly Pad[] tabs = new Pad[titles.Length];
    readonly Sketch still, live, core, pill;
    readonly List<Func<double, bool, bool>> gliders = new List<Func<double, bool, bool>>();
    readonly Feder[] levers = Enumerable.Range(0, leverX.Length).Select(i => new Feder(0.36, 0.78, 0.004)).ToArray();
    readonly Feder pillX = new Feder(0.4, 0.86, 0.05), pillW = new Feder(0.4, 1, 0.05);
    readonly Dictionary<Dial, Feder> shows = new Dictionary<Dial, Feder>();
    readonly TranslateTransform push = new TranslateTransform();
    readonly TextBox hex;
    string spoken;
    int seen = -1, calm;
    bool syncing, second, running;

    static bool Calm { get { return !SystemParameters.ClientAreaAnimation; } }

    public Plain(Engine engine, bool hidden = false, Games games = null)
    {
        this.engine = engine;
        this.hidden = hidden;
        Title = "Lichtzentrum";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanMinimize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = hidden ? WindowStartupLocation.Manual : WindowStartupLocation.CenterScreen;
        if (hidden) { Left = -4000; ShowActivated = false; }
        Background = canvas.Background = Ton.Grund;
        UseLayoutRounding = true;
        Icon = Art.Load("symbol", true);
        Content = canvas;

        canvas.Children.Add(still = new Sketch { Paint = Still });
        canvas.Children.Add(live = new Sketch { Paint = Tracks });
        var glass = new Canvas { Width = W, Height = H, Clip = new RectangleGeometry(new Rect(48.5, 72.5, 671, 359), 8, 8) };
        glass.Children.Add(room = new Room(engine) { RenderTransform = push });
        canvas.Children.Add(glass);

        for (int i = 0; i < 14; i++)
        {
            string effect = State.Effects[i], name = Panel.effectNames[i];
            Key("Effekt " + name, name, effect, 92.5 + 583 / 6.0 * (i % 7) - 44.5, 455 + i / 7 * 70, 89, Panel.EffectTips[i], () => engine.State.Effect == effect, null)
                .Click += (s, e) => Edit(x => { x.Effect = effect; x.On = true; });
        }
        for (int i = 0; i < 6; i++)
        {
            int slot = i;
            var scene = Key("Szene " + Panel.sceneNames[i], Panel.sceneNames[i], marks[i], 1111, 73 + 68 * i, 106, "Klick: Szene holen. Lang drücken: jetziges Licht als Szene speichern", () => engine.State.On && engine.State.Matches(engine.State.Scenes[slot]), () => Panel.Screen(State.Parse(engine.State.Scenes[slot].Substring(0, 6))));
            scene.Click += (s, e) => { second = false; Edit(x => x.Apply(x.Scenes[slot])); };
            scene.Long += () => Edit(x => x.Scenes[slot] = x.Capture());
            Spot("Farbspeicher " + (i + 1), 812 + 44.8 * i, 622, 13, "Klick: Farbe holen. Lang drücken: Farbe speichern", () => Panel.Screen(State.Parse(engine.State.Memory[slot])), () => engine.State.Memory[slot] == Chosen(engine.State, engine.State.Brightness),
                () => Edit(x => { Panel.Choose(x, x.Memory[slot], second); x.On = true; }), () => Edit(x => x.Memory[slot] = Chosen(x, x.Brightness)));
        }
        for (int i = 0; i < 2; i++)
        {
            bool other = i == 1;
            Spot("Farbe " + (i + 1) + " einstellen", other ? 1048 : 800, 344, 11, other ? "Zweite Farbe einstellen. Lang drücken: wieder passend zur ersten" : "Erste Farbe einstellen", () => Panel.Screen(other ? State.FromHsv(engine.State.SecondHue, engine.State.SecondSaturation, 1) : State.FromHsv(engine.State.Hue, engine.State.Saturation, 1)), () => second == other,
                () => { second = other; Sync(); }, other ? () => Edit(x => x.Hue2 = -1) : (Action)null);
        }

        string[] leverNames = { "Licht", "Kanal PC", "Kanal 12 V · 1", "Kanal 12 V · 2", "Kanal Tastatur", "Sperre", "Zeitplan" };
        for (int i = 0; i < leverX.Length; i++) Switch(i, leverNames[i]);
        var hue = Turner("Farbton", new Dial(0, 360, 1, true), KnobX, KnobY, 126, null, s => second ? s.SecondHue : s.Hue, (s, v) => { if (second) { s.Unpair(); s.Hue2 = v % 360; } else s.Hue = v; Panel.Reveal(s, second); });
        hue.Paint = d => Wheel(d, hue);
        string[] dialNames = { "Sättigung", "Helligkeit", "Tempo", "Schlummer in Minuten", "Stärke PC", "Stärke 12 V · 1", "Stärke 12 V · 2", "Stärke Tastatur", "Zeitplan an um", "Zeitplan aus um" };
        for (int i = 0; i < dialX.Length; i++) Small(i, dialNames[i]);

        hex = Ton.Box(new TextBox { Width = 282, Height = 60, MaxLength = 7, CharacterCasing = CharacterCasing.Upper, FontSize = 31, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, Padding = new Thickness(8, 0, 8, 0) });
        AutomationProperties.SetName(hex, Sprache.T("Farbwert"));
        Canvas.SetLeft(hex, 783);
        Canvas.SetTop(hex, 392);
        canvas.Children.Add(hex);
        hex.TextChanged += (s, e) =>
        {
            string v = hex.Text.TrimStart('#');
            if (!syncing && State.IsHex(v)) Edit(x => { Panel.Choose(x, v, second); x.On = true; });
        };
        syncs.Add(() => { if (!hex.IsKeyboardFocusWithin) hex.Text = Chosen(engine.State, engine.State.Brightness); });

        Button("Minimieren", 1176, 18, 30, 28, d => Fenster(d, "\uE921")).Click += (s, e) => WindowState = WindowState.Minimized;
        Button("Schließen, Licht bleibt an", 1208, 18, 30, 28, d => Fenster(d, "\uE8BB")).Click += (s, e) => Hide();
        Corner("PC im Zimmer", 0, 540, 160, 126, 232);
        Corner("Tastatur im Zimmer", 3, 214, 372, 196, 52);
        Corner("Wandlicht im Zimmer", 1, 52, 236, 60, 90);
        Corner("Regal im Zimmer", 2, 52, 76, 180, 56);

        pages = new Pages(engine, () => Chosen(engine.State, 1), games) { Back = Ton.Leiste };
        Canvas.SetLeft(pages, 48);
        Canvas.SetTop(pages, 72);
        canvas.Children.Add(pages);
        canvas.Children.Add(pill = new Sketch { Paint = d => Stoff.Reiter(d, new Rect(pillX.At, 23, Math.Max(2, pillW.At), 31), 7) });
        gliders.Add((step, snap) =>
        {
            pillX.To = Canvas.GetLeft(tabs[pages.Page]);
            pillW.To = tabs[pages.Page].Width;
            if (!(pillX.Step(step, snap) | pillW.Step(step, snap))) return false;
            pill.InvalidateVisual();
            return true;
        });
        for (int i = 0; i < tabs.Length; i++)
        {
            int page = i;
            var tab = tabs[i] = Button("Seite " + titles[i], 0, 23, 40, 31, null);
            tab.Paint = d =>
            {
                bool here = pages.Page == page;
                Write(d, Sprache.T(titles[page]), tab.ActualWidth / 2, 15.5, 12, here ? Ton.Bright : tab.IsMouseOver ? Ton.Soft : Ton.Dim, 0.5, here);
            };
            tab.Click += (s, e) => { pages.Go(page, Calm); Look(); };
        }
        canvas.Children.Add(core = new Sketch { Paint = Core });

        engine.Changed += () => Dispatcher.BeginInvoke(new Action(Sync));
        engine.Painted += () => { if (!running) Dispatcher.BeginInvoke(new Action(Wake)); };
        MouseLeftButtonDown += (s, e) => { System.Windows.Input.Keyboard.ClearFocus(); DragMove(); };
        KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape && !(e.OriginalSource is TextBox)) Hide(); };
        Closing += (s, e) => { e.Cancel = true; Hide(); };
        IsVisibleChanged += (s, e) => { Glide(0, true); Wake(); };
        StateChanged += (s, e) => Wake();
        var tick = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        tick.Tick += (s, e) => { if (IsVisible && engine.Napping > 0) Sync(); };
        tick.Start();
        SourceInitialized += (s, e) =>
        {
            int round = 2;
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref round, 4);
        };
        Sync();
    }

    public void Open()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Sync();
        if (hidden) return;
        Topmost = true;
        Topmost = false;
        Activate();
    }

    public void Shoot(string file)
    {
        var target = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
        target.Render(canvas);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(target));
        using (var stream = System.IO.File.Create(file)) png.Save(stream);
    }

    static string Percent(double v) { return Math.Round(v * 100) + " %"; }
    static int DialY(int i) { return i < Level ? 526 : 718; }
    string Chosen(State s, double value) { return State.ToHex(second ? State.FromHsv(s.SecondHue, s.SecondSaturation, value) : State.FromHsv(s.Hue, s.Saturation, value)); }
    void Edit(Action<State> change) { if (!syncing) engine.Change(change); }

    void Sync()
    {
        if (spoken != Sprache.Code) Speak();
        Stoff.Set();
        syncing = true;
        foreach (var a in syncs) a();
        syncing = false;
        pages.Sync();
        Look();
    }

    void Look()
    {
        still.InvalidateVisual();
        pill.InvalidateVisual();
        foreach (var c in alive) c.InvalidateVisual();
        seen = -1;
        Wake();
    }

    void Speak()
    {
        spoken = Sprache.Code;
        double[] wide = titles.Select(t => Set(Sprache.T(t), 12, Ton.Bright, true).Width).ToArray();
        double left = 182, air = Math.Min(20, (730 - left - wide.Sum()) / wide.Length);
        left = 730 - wide.Sum() - air * wide.Length;
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i].Width = wide[i] + air;
            Canvas.SetLeft(tabs[i], left);
            left += tabs[i].Width;
        }
    }

    void Wake()
    {
        bool wanted = IsVisible && WindowState != WindowState.Minimized;
        calm = 0;
        if (wanted == running) return;
        running = wanted;
        if (wanted) { last = DateTime.UtcNow; CompositionTarget.Rendering += Tick; }
        else CompositionTarget.Rendering -= Tick;
    }

    DateTime last;

    void Tick(object sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        if (Advance(Math.Min(0.05, (now - last).TotalSeconds))) calm = 0;
        last = now;
        if (++calm < 12) return;
        running = false;
        CompositionTarget.Rendering -= Tick;
    }

    bool Glide(double step, bool snap)
    {
        bool moving = false;
        foreach (var g in gliders) moving |= g(step, snap);
        return moving;
    }

    public bool Advance(double step)
    {
        bool moving = pages.Advance(step, Calm) | Glide(step, Calm);
        push.X = -0.28 * Pages.W * pages.Cover;
        room.Opacity = 1 - 0.45 * pages.Cover;
        if (seen == engine.Frame) return moving;
        seen = engine.Frame;
        if (pages.Page == 0) room.Paint(1);
        live.InvalidateVisual();
        core.InvalidateVisual();
        return true;
    }

    static FormattedText Set(string words, double size, Brush brush, bool bold) { return new FormattedText(words, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, bold ? strong : text, size, brush, 1.0); }

    static void Fenster(DrawingContext d, string sign)
    {
        Stoff.Knopf(d, new Point(15, 14), 11);
        Ton.Sign(d, sign, 15, 14, 8, Ton.Bright);
    }

    static void Write(DrawingContext d, string words, double x, double y, double size, Brush brush, double align = 0.5, bool bold = false, double room = 0)
    {
        var line = Set(words, size, brush, bold);
        if (room > 0 && line.Width > room) line = Set(words, size * room / line.Width, brush, bold);
        d.DrawText(line, new Point(x - line.Width * align, y - line.Height / 2));
    }

    void Still(DrawingContext d)
    {
        Stoff.Platte(d, new Rect(37, 61, 694, 382), 16, true);
        d.DrawRoundedRectangle(Ton.Leiste, new Pen(Stoff.Tief, 3), new Rect(46.5, 70.5, 675, 363), 9, 9);
        Stoff.Platte(d, new Rect(38, 636, 692, 158), 16, true);
        Stoff.Platte(d, new Rect(764, 654, 468, 140), 16, true);
        Write(d, "Licht", 48, 38, 17, Ton.Bright, 0, true);
        Write(d, "zentrum", 48 + Set("Licht", 17, Ton.Bright, true).Width, 38, 17, Ton.Akzent, 0, true);
        Write(d, Sprache.T("Kanäle"), 434, 616, 12.5, Ton.Dim);
        Write(d, Sprache.T("Szenen"), 1164, 60, 12.5, Ton.Dim);
        Write(d, Sprache.T("Speicher"), 1111, 622, 12.5, Ton.Dim, 0);
        Write(d, Sprache.T("Farbe 1"), 800, 370, 12, second ? Ton.Dim : Ton.Bright);
        Write(d, Sprache.T("Farbe 2"), 1048, 370, 12, second ? Ton.Bright : Ton.Dim);
        string[] arcs = { "Sättigung", "Helligkeit", "Tempo", "Schlummer", "An um", "Aus um" }, rows = { "PC", "12 V · 1", "12 V · 2", "Tastatur" };
        for (int i = 0; i < arcs.Length; i++) Write(d, Sprache.T(arcs[i]), dialX[i < 4 ? i : i + 4], i < 4 ? 582 : 776, 12.5, Ton.Soft, 0.5, false, 104);
        Write(d, Sprache.T("Licht"), 96, 776, 12.5, Ton.Soft);
        for (int i = 0; i < 4; i++) Write(d, Sprache.T(rows[i]), leverX[i + 1] + 38, 776, 12.5, engine.Ready(i) ? Ton.Soft : Ton.Dim);
        Write(d, Sprache.T("Sperre"), 812, 776, 12.5, Ton.Soft, 0.5, false, 104);
        Write(d, Sprache.T("Zeitplan"), 924, 776, 12.5, Ton.Soft, 0.5, false, 104);
        d.DrawRectangle(Ton.Rand, null, new Rect(148, 654, 1, 122));
    }

    static Color Seen(Color c)
    {
        double k = Stoff.Hell && Stoff.Bright(c) > 0.72 ? 0.62 : 1;
        return Color.FromRgb((byte)(c.R * k), (byte)(c.G * k), (byte)(c.B * k));
    }

    static Rect Track(int i)
    {
        double wide = i == 0 ? 34 : 26, high = i == 0 ? 62 : 50;
        return new Rect(leverX[i] - wide / 2, 718 - high / 2, wide, high);
    }

    void Tracks(DrawingContext d)
    {
        for (int i = 0; i < leverX.Length; i++)
        {
            Rect at = Track(i);
            Stoff.Mulde(d, at, at.Width / 2);
            double up = Math.Max(0, Math.Min(1, levers[i].At));
            if (up == 0) continue;
            d.PushOpacity(up);
            Color c = i > 4 ? Ton.Akzent.Color : Panel.Screen(Panel.Lift(i == 0 ? engine.Main : Panel.Mean(engine.Channels[i - 1])));
            for (int k = 0; k < 3; k++)
            {
                var glow = at;
                glow.Inflate(6 - 2 * k, 6 - 2 * k);
                d.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(26, c.R, c.G, c.B)), null, glow, glow.Width / 2, glow.Width / 2);
            }
            var fill = at;
            fill.Inflate(-2.5, -2.5);
            d.DrawRoundedRectangle(new SolidColorBrush(c), Stoff.Hell ? Ton.Linie : null, fill, fill.Width / 2, fill.Width / 2);
            d.Pop();
        }
    }

    void Core(DrawingContext d)
    {
        Color c = Panel.Screen(engine.State.On ? Panel.Lift(second ? engine.State.Second : engine.Main) : new Rgb());
        var at = new Point(KnobX, KnobY);
        d.DrawEllipse(Stoff.Tief, null, at, 46, 46);
        d.DrawEllipse(new RadialGradientBrush(Color.FromArgb(120, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)) { GradientStops = { new GradientStop(Color.FromArgb(90, c.R, c.G, c.B), 0.72) } }, null, at, 58, 58);
        d.DrawEllipse(new SolidColorBrush(c), null, at, 42, 42);
    }

    static Point Around(double x, double y, double r, double angle) { double a = angle * Math.PI / 180; return new Point(x + r * Math.Sin(a), y - r * Math.Cos(a)); }

    static void Arc(DrawingContext d, Pen pen, double x, double y, double r, double from, double to)
    {
        if (to - from < 0.1) return;
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(Around(x, y, r, from), false, false);
            c.ArcTo(Around(x, y, r, to), new Size(r, r), 0, to - from > 180, SweepDirection.Clockwise, true, false);
        }
        d.DrawGeometry(null, pen, g);
    }

    static void Line(DrawingContext d, Brush brush, double wide, double x, double y, double from, double to, double angle)
    {
        d.DrawLine(new Pen(brush, wide) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Around(x, y, from, angle), Around(x, y, to, angle));
    }

    void Wheel(DrawingContext d, Dial dial)
    {
        double m = dial.ActualWidth / 2, turn = shows[dial].At;
        d.DrawEllipse(Stoff.Tief, new Pen(Stoff.Kante, 1.5), new Point(m, m), 123, 123);
        for (int i = 0; i < 72; i++) Arc(d, rainbow[i], m, m, 109, i * 5 - 2, i * 5 + 2);
        Stoff.Knopf(d, new Point(m, m), 88);
        Line(d, Ton.Bright, 4, m, m, 64, 78, turn);
        Point at = Around(m, m, 109, turn);
        d.DrawEllipse(new SolidColorBrush(Panel.Screen(State.FromHsv((turn % 360 + 360) % 360, 0.8, 1))), new Pen(Brushes.White, 3.5), at, 11, 11);
        d.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)), 1), at, 13.2, 13.2);
    }

    T Keep<T>(T control, string name, double x, double y, double w, double h, string tip = null) where T : Control
    {
        canvas.Children.Add(Hit.Place(control, name, x, y, w, h, tip));
        control.MouseEnter += (s, e) => control.InvalidateVisual();
        control.MouseLeave += (s, e) => control.InvalidateVisual();
        control.PreviewMouseLeftButtonDown += (s, e) => control.InvalidateVisual();
        control.LostMouseCapture += (s, e) => control.InvalidateVisual();
        alive.Add(control);
        return control;
    }

    Pad Button(string name, double x, double y, double w, double h, Action<DrawingContext> paint, string tip = null)
    {
        var pad = Keep(new Pad { Corner = 7 }, name, x, y, w, h, tip);
        pad.Paint = d => { if (pad.IsMouseOver) d.DrawRoundedRectangle(Ton.Hauch, null, new Rect(0, 0, w, h), 7, 7); if (paint != null) paint(d); };
        return pad;
    }

    Pad Key(string name, string label, string mark, double x, double y, double w, string tip, Func<bool> lit, Func<Color> own)
    {
        var pad = Keep(new Pad { Corner = 11 }, name, x, y, w, 62, tip);
        pad.Paint = d =>
        {
            bool on = lit();
            bool down = pad.IsPressed;
            var all = new Rect(1.5, down ? 2.5 : 1.5, w - 3, 58);
            Stoff.Platte(d, all, 12);
            if (on || pad.IsMouseOver || down) d.DrawRoundedRectangle(on ? Ton.Wahl : Ton.Hauch, null, all, 12, 12);
            if (on)
            {
                Color c = Ton.Akzent.Color;
                d.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(70, c.R, c.G, c.B)), 5), all, 12, 12);
                d.DrawRoundedRectangle(null, new Pen(Ton.Akzent, 1.75), all, 12, 12);
            }
            Zeichen.Draw(d, mark, w / 2, 23, own != null ? new SolidColorBrush(Seen(own())) : on ? Ton.Akzent : Ton.Soft);
            Write(d, Sprache.T(label), w / 2, 47.5, 12, on ? Ton.Bright : Ton.Soft, 0.5, on, w - 10);
        };
        return pad;
    }

    void Spot(string name, double x, double y, double r, string tip, Func<Color> fill, Func<bool> lit, Action click, Action keep)
    {
        var pad = Keep(new Pad(), name, x - 18, y - 18, 36, 36, tip);
        pad.Paint = d =>
        {
            d.DrawEllipse(Stoff.Tief, new Pen(Stoff.Kante, 1.5), new Point(18, 18), r + 1.5, r + 1.5);
            d.DrawEllipse(new SolidColorBrush(fill()), null, new Point(18, 18), r - 1, r - 1);
            if (lit()) d.DrawEllipse(null, new Pen(Ton.Bright, 1.75), new Point(18, 18), r + 3.6, r + 3.6);
            else if (pad.IsMouseOver) d.DrawEllipse(null, new Pen(Ton.Dim, 1.25), new Point(18, 18), r + 3.6, r + 3.6);
        };
        pad.Click += (s, e) => click();
        if (keep != null) pad.Long += keep;
    }

    static bool Up(State s, int i) { return i == 0 ? s.On : i == 5 ? s.Lock : i == 6 ? s.Plan : s.Channels[i - 1]; }

    void Switch(int i, string name)
    {
        double w = i == 0 ? 60 : 44, h = i == 0 ? 72 : 60, wide = i == 0 ? 34 : 26;
        var lever = Keep(new Lever(), name, leverX[i] - w / 2, 718 - h / 2, w, h, i == 5 ? "Dunkel, solange der PC gesperrt ist" : i == 6 ? "Schaltet zu den Uhrzeiten rechts an und aus" : null);
        lever.Paint = d =>
        {
            Rect at = Track(i);
            double r = wide / 2;
            var thumb = new Point(w / 2, (h + at.Height) / 2 - r - (at.Height - 2 * r) * levers[i].At);
            Stoff.Knopf(d, thumb, r - 3.5);
            if (!Stoff.Hell) d.DrawEllipse(new SolidColorBrush(Color.FromArgb(105, 255, 255, 255)), null, thumb, r - 4.5, r - 4.5);
        };
        lever.Switched += on => Edit(x =>
        {
            if (i == 0) x.On = on;
            else if (i == 5) x.Lock = on;
            else if (i == 6) x.Plan = on;
            else x.Channels[i - 1] = on;
        });
        syncs.Add(() => lever.IsChecked = Up(engine.State, i));
        gliders.Add((step, snap) =>
        {
            levers[i].To = Up(engine.State, i) ? 1 : 0;
            if (!levers[i].Step(step, snap)) return false;
            lever.InvalidateVisual();
            live.InvalidateVisual();
            return true;
        });
    }

    Dial Turner(string name, Dial dial, double x, double y, double r, string tip, Func<State, double> read, Action<State, double> write)
    {
        Keep(dial, name, x - r, y - r, 2 * r, 2 * r, tip);
        dial.ValueChanged += (s, e) => { if (!syncing) Edit(v => write(v, dial.Value)); };
        syncs.Add(() => { if (!dial.IsMouseCaptured) dial.Value = read(engine.State); });
        double all = dial.Maximum - dial.Minimum;
        var shown = shows[dial] = new Feder(0.5, 0.9, all / 2000);
        shown.Jump(dial.Value);
        gliders.Add((step, snap) =>
        {
            shown.To = dial.Value;
            if (all == 360) shown.At += 360 * Math.Round((shown.To - shown.At) / 360);
            if (!shown.Step(step, snap || dial.IsMouseCaptured)) return false;
            dial.InvalidateVisual();
            return true;
        });
        return dial;
    }

    void Small(int i, string name)
    {
        Func<State, double> read = s => i == 0 ? (second ? s.SecondSaturation : s.Saturation) : i == 1 ? s.Brightness : i == 2 ? s.Speed : i == Nap ? Math.Min(120, engine.Napping) : i < Clock ? s.Levels[i - Level] : i == Clock ? s.PlanOn : s.PlanOff;
        var dial = Turner(name, i == Nap ? new Dial(0, 120, 2.5, false) : i >= Clock ? new Dial(0, 1435, 7.5, false) : new Dial(i == 1 || i >= Level ? 0.02 : 0, 1, 0.01, false), dialX[i], DialY(i), 43, i == Nap ? "Wird langsam dunkler und geht dann aus" : null, read, (s, v) =>
        {
            int minutes = (int)Math.Round(v / 5) * 5;
            if (i == 0 && second) { s.Unpair(); s.Saturation2 = v; }
            else if (i == 0) s.Saturation = v;
            else if (i == 1) s.Brightness = v;
            else if (i == 2) s.Speed = v;
            else if (i == Clock) s.PlanOn = minutes;
            else if (i == Clock + 1) s.PlanOff = minutes;
            else if (i >= Level) s.Levels[i - Level] = v;
        });
        if (i == Nap) dial.ValueChanged += (s, e) => { if (!syncing) engine.Nap((int)Math.Round(dial.Value)); };
        dial.Paint = d =>
        {
            double v = Math.Max(dial.Minimum, Math.Min(dial.Maximum, shows[dial].At)), at = v / dial.Maximum * 270 - 135;
            int m = (int)Math.Round(v / 5) * 5;
            bool on = i >= Clock ? engine.State.Plan : i < Level || engine.State.Channels[i - Level];
            for (int k = 0; k < 28; k++)
            {
                double angle = k * 10 - 135;
                bool lit = angle <= at + 0.5 && at > -134;
                if (lit && on) Line(d, Ton.Wahl, 6.5, 43, 43, 35, 40, angle);
                Line(d, lit ? (on ? Ton.Akzent : Ton.Dim) : Ton.Bahn, 3, 43, 43, 35, 40, angle);
            }
            Stoff.Knopf(d, new Point(43, 43), 29);
            Line(d, on ? Ton.Akzent : Ton.Dim, 2.6, 43, 43, 24.5, 26.5, at);
            string value = i == Nap ? (v < 1 ? Sprache.T("Aus") : Math.Ceiling(v) + " min") : i >= Clock ? (m / 60).ToString("00") + ":" + (m % 60).ToString("00") : Percent(v);
            Write(d, value, 43, 43, 12.5, on ? Ton.Bright : Ton.Dim, 0.5, true, 41);
        };
    }

    void Corner(string name, int channel, double x, double y, double w, double h)
    {
        var pad = Hit.Place(new Pad { Focusable = false }, name, x, y, w, h);
        pad.Click += (s, e) => Edit(v => v.Channels[channel] = !v.Channels[channel]);
        canvas.Children.Add(pad);
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}

sealed class Sketch : FrameworkElement
{
    public Action<DrawingContext> Paint;
    public Sketch() { IsHitTestVisible = false; }
    protected override void OnRender(DrawingContext d) { Paint(d); }
}
