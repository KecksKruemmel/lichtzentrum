using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

sealed class Panel : Window
{
    const int W = 1280, H = 820, KnobX = 924, KnobY = 224, Levers = 5, Frames = 8, SceneX = 1164;
    const int Dials = 10, Nap = 3, Level = 4, Clock = 8, NapMax = 120, DayMax = 1435;
    static readonly int[] dialX = { 812, 924, 1036, 1164, 262, 398, 534, 670, 1036, 1164 };
    static readonly int[] leverX = { 96, 196, 332, 468, 604, 812, 924 };
    const int Jewels = 14, MainLamp = 18, Lens = 19, Memory = 20, Scene = 26, Auto = 32, Picks = 34, Lamps = 36, LampRow = 1 + Dials;
    public static readonly string[] EffectTips = { "Eine ruhige Farbe", "Farbe 1 geht in Farbe 2 über", "Glimmt wie ein Kaminfeuer", "Wird langsam heller und dunkler", "Beide Farben wandern", "Ein heller Kopf mit Schweif zieht durch", "Folgt der Lautstärke", "Farben vom Cover auf dem Plattenspieler", "Nordlicht aus beiden Farben", "Alle Farben, die Sättigung bestimmt wie kräftig", "Einzelne Lampen funkeln auf", "Tropfen ziehen Ringe", "Bass bis Höhen, die Tastatur wird zum Equalizer", "Folgt den Farben auf dem Bildschirm", "Farbfelder fließen ineinander", "Zähe Blasen steigen auf", "Zeichen fallen herab", "Raketen platzen in allen Farben", "Schlägt wie ein Herz", "Ein Lichtpunkt sucht hin und her", "Wellen mit heller Gischt", "Dreht sich um die Mitte", "Nur der Bass, kräftig", "Grafikkarte kalt ist blau, heiß ist rot", "Jeder Anschlag schickt einen Ring los", "Getippte Tasten glühen nach", "Deine eigenen Tastenfarben",
        "Jeder Schlag der Musik bringt eine neue Farbe", "Der Bass läuft von der Mitte nach außen", "Jede Tonhöhe hat ihre Farbe", "Der Bass drückt einen Kreis nach außen", "Bunte Felder wechseln im Takt", "Hohe Töne sprühen Funken", "Equalizer, von der Mitte aus gespiegelt", "Zwei Scheinwerfer schwenken, Bass und Gesang machen sie hell", "Flocken fallen langsam", "Dunkle Wolken, ab und zu ein Blitz", "Flackert sanft wie eine Kerze", "Alles in einer Farbe, die langsam wandert", "Breite Streifen ziehen durch", "Sonnenaufgang und Untergang", "Beide Farben ziehen träge vorbei" };
    public static readonly string[] effectNames = { "Fest", "Verlauf", "Glut", "Atmen", "Welle", "Komet", "Pegel", "Cover", "Aurora", "Bunt", "Sterne", "Regen", "Spektrum", "Bild" };
    static readonly string[] foreign = { "takt", "tonleiter", "disco", "farbrad", "sonne" };
    public static readonly string[] sceneNames = { "Alltag", "Fokus", "Film", "Zocken", "Party", "Nacht" };

    readonly Engine engine;
    readonly Canvas canvas = new Canvas { Width = W, Height = H };
    readonly WriteableBitmap plate = new WriteableBitmap(Art.Load("platte")), mark = new WriteableBitmap(Art.Load("platte_licht"));
    readonly Sheet knobs = new Sheet("knopf"), dials = new Sheet("regler"), lowDials = new Sheet("regler_unten"), levers = new Sheet("schalter");
    readonly Table lamps = new Table(256, 16);
    readonly Room room;
    readonly Pages pages;
    readonly Tile[] tabs = new Tile[Pages.Names.Length];
    readonly bool hidden;
    readonly Digits digits = new Digits();
    readonly HexField hex;
    readonly Dial hue;
    readonly Dial[] small = new Dial[Dials];
    readonly Lever[] switches = new Lever[7];
    readonly Choice[] effects = new Choice[14];
    readonly Control[] owners = new Control[Lamps];
    readonly Pointer bigPointer = new Pointer(true);
    readonly Pointer[] pointers = Enumerable.Range(0, Dials).Select(i => new Pointer(false)).ToArray();
    readonly double[] angles = new double[1 + Dials], leverAt = new double[7], flash = new double[Lamps], warm = new double[Lamps];
    readonly int[] knobFrame = Enumerable.Repeat(-1, 1 + Dials).ToArray(), leverFrame = Enumerable.Repeat(-1, 7).ToArray();
    readonly Rgb[] wheel = Enumerable.Range(0, 256).Select(i => State.FromHsv(i / 256.0 * 360, 0.8, 1)).ToArray();
    readonly Stopwatch clock = new Stopwatch();
    double last, power, sayFor;
    string say, spoken;
    int seen = -1, calm;
    bool running, syncing, second;

    public Panel(Engine engine, bool hidden = false, Games games = null)
    {
        this.engine = engine;
        this.hidden = hidden;
        Title = "Lichtzentrum";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanMinimize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = hidden ? WindowStartupLocation.Manual : WindowStartupLocation.CenterScreen;
        if (hidden) { Left = -4000; ShowActivated = false; }
        Background = Brushes.Black;
        UseLayoutRounding = true;
        Icon = Art.Load("symbol", true);
        Content = canvas;

        Picture(plate, 0, 0, new Glow(mark, lamps, null, new Point4D(2.6 * 1.7, 0, 0, 1)));
        canvas.Children.Add(room = new Room(engine));
        canvas.Children.Add(bigPointer.At(KnobX, KnobY));
        for (int i = 0; i < Dials; i++) canvas.Children.Add(pointers[i].At(dialX[i], DialY(i)));
        Canvas.SetLeft(digits, 787);
        Canvas.SetTop(digits, 394);
        canvas.Children.Add(digits);

        for (int i = 0; i < effects.Length; i++)
        {
            string effect = State.Effects[i];
            effects[i] = Add(new Choice { GroupName = "effekt" }, "Effekt " + effectNames[i], 92.5 + 583 / 6.0 * (i % 7) - 44.5, 455 + i / 7 * 70, 89, 62, EffectTips[i]);
            effects[i].Checked += (s, e) => Edit(x => x.Effect = effect);
            Own(i, effects[i]);
        }
        string[] leverNames = { "Licht", "Kanal PC", "Kanal 12 V · 1", "Kanal 12 V · 2", "Kanal TASTATUR", "Sperre", "Zeitplan" };
        for (int i = 0; i < switches.Length; i++)
        {
            int which = i;
            switches[i] = Add(new Lever(), leverNames[i], leverX[i] - 30, 634, i == 0 ? 60 : 53, 150, i == 5 ? "Dunkel, solange der PC gesperrt ist" : i == 6 ? "Schaltet zu den Uhrzeiten rechts an und aus" : null);
            switches[i].Switched += on => Edit(x =>
            {
                if (which == 0) x.On = on;
                else if (which == 5) x.Lock = on;
                else if (which == 6) x.Plan = on;
                else x.Channels[which - 1] = on;
            });
        }
        hue = Add(new Dial(0, 360, 1, true), "Farbton", KnobX - 126, KnobY - 126, 252, 252);
        hue.ValueChanged += (s, e) => Edit(x =>
        {
            if (second) { x.Unpair(); x.Hue2 = hue.Value % 360; } else x.Hue = hue.Value;
            Reveal(x);
        });
        string[] dialNames = { "Sättigung", "Helligkeit", "Tempo", "Schlummer in Minuten", "Stärke PC", "Stärke 12 V · 1", "Stärke 12 V · 2", "Stärke TASTATUR", "Zeitplan an um", "Zeitplan aus um" };
        for (int i = 0; i < Dials; i++)
        {
            int which = i;
            var dial = i == Nap ? new Dial(0, NapMax, 2.5, false) : i >= Clock ? new Dial(0, DayMax, 7.5, false) : new Dial(i == 1 || i >= Level ? 0.02 : 0, 1, 0.01, false);
            small[i] = Add(dial, dialNames[i], dialX[i] - 43, DialY(i) - 43, 86, 86, i == Nap ? "Wird langsam dunkler und geht dann aus" : null);
            small[i].ValueChanged += (s, e) => Turned(which, small[which].Value);
        }
        for (int i = 0; i < 6; i++)
        {
            int slot = i;
            var pad = Add(new Pad(), "Farbspeicher " + (i + 1), (int)(812 + 44.8 * i) - 18, 604, 36, 36, "Klick: Farbe holen. Lang drücken: Farbe speichern");
            pad.Click += (s, e) => Edit(x => { Choose(x, x.Memory[slot]); x.On = true; });
            pad.Long += () => { flash[Memory + slot] = 1; Edit(x => x.Memory[slot] = Chosen(x)); };
            Own(Memory + i, pad);
            var scene = Add(new Pad { Corner = 8 }, "Szene " + sceneNames[i], SceneX - 53, 73 + 68 * i, 106, 62, "Klick: Szene holen. Lang drücken: jetziges Licht als Szene speichern");
            scene.Click += (s, e) => { second = false; Edit(x => x.Apply(x.Scenes[slot])); };
            scene.Long += () => { flash[Scene + slot] = 1; Edit(x => x.Scenes[slot] = x.Capture()); };
            Own(Scene + i, scene);
        }
        for (int i = 0; i < 2; i++)
        {
            bool other = i == 1;
            var pick = Add(new Pad { Corner = 8 }, "Farbe " + (i + 1) + " einstellen", (i == 0 ? 800 : 1048) - 26, 328, 52, 48, other ? "Zweite Farbe einstellen. Lang drücken: wieder passend zur ersten" : "Erste Farbe einstellen");
            pick.Click += (s, e) => { second = other; Sync(); };
            if (other) pick.Long += () => { flash[Picks + 1] = 1; Edit(x => x.Hue2 = -1); };
            Own(Picks + i, pick);
        }
        hex = Add(new HexField(digits), "Farbwert", 784, 390, 282, 66);
        hex.Fill();
        hex.Entered += v => Edit(x => { Choose(x, v); x.On = true; });
        hex.Rolled += (i, by) => Edit(x =>
        {
            char[] c = Chosen(x).ToCharArray();
            c[i] = "0123456789ABCDEF"[("0123456789ABCDEF".IndexOf(c[i]) + by + 16) % 16];
            Choose(x, new string(c));
        });
        Add(new Pad(), "Minimieren", 1184, 20, 24, 24).Click += (s, e) => WindowState = WindowState.Minimized;
        Add(new Pad(), "Schließen, Licht bleibt an", 1212, 20, 24, 24).Click += (s, e) => Hide();
        Corner("PC im Zimmer", 1, 540, 160, 126, 232);
        Corner("Tastatur im Zimmer", 4, 214, 372, 196, 52);
        Corner("Wandlicht im Zimmer", 2, 52, 236, 60, 90);
        Corner("Regal im Zimmer", 3, 52, 76, 180, 56);

        pages = new Pages(engine, () => Chosen(engine.State, 1), games);
        Canvas.SetLeft(pages, 48);
        Canvas.SetTop(pages, 72);
        canvas.Children.Add(pages);
        for (int i = 0; i < tabs.Length; i++)
        {
            int page = i;
            tabs[i] = Add(new Tile { Tab = true, Text = () => Sprache.Upper(Sprache.T(Pages.Names[page])), Lit = () => pages.Page == page }, "Seite " + Pages.Names[i], 228, 24, 40, 30);
            tabs[i].Click += (s, e) => { pages.Go(page, Calm); foreach (var t in tabs) t.Refresh(); Wake(); };
        }
        Speak();

        engine.Changed += () => Dispatcher.BeginInvoke(new Action(Sync));
        engine.Painted += () => { if (!running) Dispatcher.BeginInvoke(new Action(Wake)); };
        MouseLeftButtonDown += (s, e) => { System.Windows.Input.Keyboard.ClearFocus(); DragMove(); };
        KeyDown += (s, e) => { if (e.Key == Key.Escape && !(e.OriginalSource is TextBox)) Hide(); };
        Closing += (s, e) => { e.Cancel = true; Hide(); };
        IsVisibleChanged += (s, e) => Wake();
        StateChanged += (s, e) => Wake();
        SourceInitialized += (s, e) =>
        {
            int round = 2;
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref round, 4);
        };
        Sync();
    }

    public void Open()
    {
        if (!IsVisible) power = Calm ? 1 : 0;
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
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

    static bool Calm { get { return !SystemParameters.ClientAreaAnimation; } }

    T Add<T>(T control, string name, double x, double y, double width, double height, string tip = null) where T : Control
    {
        canvas.Children.Add(Hit.Place(control, name, x, y, width, height, tip));
        return control;
    }

    static int DialY(int i) { return i < Level ? 526 : 718; }

    void Own(int lamp, Control control)
    {
        owners[lamp] = control;
        control.MouseEnter += (s, e) => Wake();
        control.MouseLeave += (s, e) => Wake();
    }

    string Chosen(State s) { return second ? s.SecondHex : s.Hex; }
    string Chosen(State s, double value) { return State.ToHex(second ? State.FromHsv(s.SecondHue, s.SecondSaturation, value) : State.FromHsv(s.Hue, s.Saturation, value)); }

    void Choose(State s, string hex) { Choose(s, hex, second); }

    public static void Choose(State s, string hex, bool second)
    {
        if (second) s.PickSecond(hex); else s.Pick(hex);
        Reveal(s, second);
    }

    void Reveal(State s) { Reveal(s, second); }

    public static void Reveal(State s, bool second)
    {
        if (s.Effect == "cover" || s.Effect == "bild" || s.Effect == "bunt" || s.Effect == "feuerwerk" || s.Effect == "temperatur" || foreign.Contains(s.Effect)) s.Effect = "fest";
        if (second && s.Effect == "fest") s.Effect = "verlauf";
    }

    void Speak()
    {
        spoken = Sprache.Code;
        var words = Art.Load("schrift_" + spoken, true);
        int[] over = new int[W * H], under = new int[W * H];
        words.CopyPixels(over, W * 4, 0);
        plate.CopyPixels(under, W * 4, 0);
        for (int i = 0; i < over.Length; i++) if (over[i] != 0) under[i] = over[i];
        plate.WritePixels(new Int32Rect(0, 0, W, H), under, W * 4, 0);
        double left = 228, air = (438 - tabs.Sum(t => Lettering.Wide(t.Text(), 9.5, 0.5))) / tabs.Length;
        foreach (var t in tabs)
        {
            t.Width = air + Lettering.Wide(t.Text(), 9.5, 0.5);
            Canvas.SetLeft(t, left);
            left += t.Width;
            t.Refresh();
        }
    }

    void Turned(int which, double value)
    {
        if (syncing) return;
        int minutes = (int)Math.Round(value / 5) * 5;
        if (which == Nap)
        {
            minutes = (int)Math.Round(value);
            engine.Nap(minutes);
            say = minutes.ToString().PadLeft(3) + "MIN";
        }
        else if (which >= Clock) say = " " + (minutes / 60).ToString("00") + ":" + (minutes % 60).ToString("00");
        else say = Math.Round(value * 100).ToString().PadLeft(4) + "% ";
        sayFor = 1.3;
        Edit(x =>
        {
            if (which == 0 && second) { x.Unpair(); x.Saturation2 = value; }
            else if (which == 0) x.Saturation = value;
            else if (which == 1) x.Brightness = value;
            else if (which == 2) x.Speed = value;
            else if (which == Clock) x.PlanOn = minutes;
            else if (which == Clock + 1) x.PlanOff = minutes;
            else if (which >= Level) x.Levels[which - Level] = value;
        });
    }

    double[] Values(State s)
    {
        return new[] { second ? s.SecondSaturation : s.Saturation, s.Brightness, s.Speed, Math.Min(NapMax, engine.Napping), s.Levels[0], s.Levels[1], s.Levels[2], s.Levels[3], s.PlanOn, s.PlanOff };
    }

    static bool Up(State s, int lever) { return lever == 0 ? s.On : lever == 5 ? s.Lock : lever == 6 ? s.Plan : s.Channels[lever - 1]; }

    void Corner(string name, int lever, double x, double y, double width, double height)
    {
        var pad = Add(new Pad { Focusable = false }, name, x, y, width, height);
        pad.Click += (s, e) => Edit(v => v.Channels[lever - 1] = !v.Channels[lever - 1]);
    }

    void Picture(BitmapSource source, double x, double y, Glow glow)
    {
        var image = new Image { Source = source, Width = source.PixelWidth, Height = source.PixelHeight, Effect = glow, Stretch = Stretch.Fill };
        Canvas.SetLeft(image, x);
        Canvas.SetTop(image, y);
        canvas.Children.Add(image);
    }

    void Edit(Action<State> change) { if (!syncing) engine.Change(change); }

    void Sync()
    {
        if (spoken != Sprache.Code) Speak();
        var s = engine.State;
        syncing = true;
        if (!hue.IsMouseCaptured) hue.Value = second ? s.SecondHue : s.Hue;
        double[] values = Values(s);
        for (int i = 0; i < Dials; i++) if (!small[i].IsMouseCaptured) small[i].Value = values[i];
        for (int i = 0; i < effects.Length; i++) effects[i].IsChecked = State.Effects[i] == s.Effect;
        for (int i = 0; i < switches.Length; i++) switches[i].IsChecked = Up(s, i);
        syncing = false;
        pages.Sync();
        Wake();
    }

    void Wake()
    {
        bool wanted = IsVisible && WindowState != WindowState.Minimized;
        calm = 0;
        if (wanted == running) return;
        running = wanted;
        if (wanted)
        {
            clock.Restart();
            last = 0;
            seen = -1;
            CompositionTarget.Rendering += Tick;
        }
        else CompositionTarget.Rendering -= Tick;
    }

    void Tick(object sender, EventArgs e)
    {
        double now = clock.Elapsed.TotalSeconds;
        if (Advance(Math.Min(0.05, now - last))) calm = 0;
        last = now;
        if (++calm < 12) return;
        running = false;
        CompositionTarget.Rendering -= Tick;
    }

    public bool Advance(double step)
    {
        var s = engine.State;
        bool jump = Calm, moving = power < 1 || engine.Frame != seen;
        seen = engine.Frame;
        power = jump ? 1 : Math.Min(1, power + step / 1.1);
        if (!small[Nap].IsMouseCaptured && Math.Abs(small[Nap].Value - engine.Napping) > 0.01)
        {
            syncing = true;
            small[Nap].Value = engine.Napping;
            syncing = false;
        }
        double[] goals = new[] { second ? s.SecondHue : s.Hue }.Concat(Values(s).Select((v, i) => v / (i == Nap ? NapMax : i >= Clock ? DayMax : 1) * 270 - 135)).ToArray();
        double pull = jump ? 1 : 1 - Math.Exp(-step / 0.055);
        for (int i = 0; i < goals.Length; i++)
        {
            double way = goals[i] - angles[i];
            if (i == 0) way = (way % 360 + 540) % 360 - 180;
            if (Math.Abs(way) > 0.02) moving = true;
            angles[i] += Math.Abs(way) > 0.02 ? way * pull : way;
            Turn(i);
        }
        for (int i = 0; i < leverAt.Length; i++)
        {
            double goal = Up(s, i) ? 0 : Levers - 1;
            if (leverAt[i] != goal) moving = true;
            leverAt[i] += Math.Max(-step * 45, Math.Min(step * 45, goal - leverAt[i]));
            if (jump) leverAt[i] = goal;
            Throw(i, (int)Math.Round(leverAt[i]));
        }
        for (int i = 0; i < Lamps; i++)
        {
            double want = owners[i] != null && owners[i].IsMouseOver ? 1 : 0;
            if (flash[i] > 0 || warm[i] != want) moving = true;
            flash[i] = Math.Max(0, flash[i] - step * 2.2);
            warm[i] = jump ? want : Math.Max(0, Math.Min(1, warm[i] + Math.Sign(want - warm[i]) * step * 7));
            if (Math.Abs(warm[i] - want) < 0.001) warm[i] = want;
        }
        if (sayFor > 0) moving = true;
        sayFor -= step;
        bool talking = sayFor > 0 && !hex.IsKeyboardFocusWithin;
        digits.Hex = hex.Wanted ?? (power < 0.12 || !s.On ? "000000" : Chosen(s));
        digits.Aim(talking ? say : digits.Hex, talking);
        if (jump) digits.Jump(); else moving |= digits.Advance(step);
        Light(s);
        moving |= pages.Advance(step, jump);
        for (int c = 0; c < 4; c++) if (!engine.Ready(c)) moving = true;
        return moving;
    }

    void Turn(int i)
    {
        double tooth = i == 0 ? 5 : 9;
        int frame = (int)Math.Floor((angles[i] % tooth + tooth) % tooth / tooth * Frames) % Frames;
        (i == 0 ? bigPointer : pointers[i - 1]).Turn(angles[i]);
        if (knobFrame[i] == frame) return;
        knobFrame[i] = frame;
        if (i == 0) knobs.Stamp(plate, mark, new Int32Rect(0, frame * 200, 200, 200), KnobX - 100, KnobY - 100);
        else
        {
            bool low = i > Level;
            int left = dialX[i - 1] - 32;
            (low ? lowDials : dials).Stamp(plate, mark, new Int32Rect(left - (low ? 230 : 780), frame * 64, 64, 64), left, DialY(i - 1) - 32);
        }
    }

    void Throw(int i, int frame)
    {
        if (leverFrame[i] == frame) return;
        leverFrame[i] = frame;
        int left = leverX[i] - 32;
        levers.Stamp(plate, mark, new Int32Rect(left - 56, frame * 120 + 38, 64, 80), left, 671);
    }

    void Light(State s)
    {
        double ring = Rise(0, 0.75), arcs = Rise(0.25, 0.8), rest = Rise(0.45, 1);
        Rgb main = engine.Main * rest, idle = new Rgb(0.030, 0.026, 0.024) * rest;
        double tone = second ? s.SecondHue : s.Hue, strong = second ? s.SecondSaturation : s.Saturation;
        Rgb pure = State.FromHsv(tone, strong, 1), dark = idle * 0.9;
        for (int i = 0; i < 256; i++)
        {
            double off = Math.Abs((i / 256.0 * 360 - angles[0] + 900) % 360 - 180);
            double glow = (s.On ? 0.10 + 0.90 * Math.Exp(-off * off / 1444) : 0.05) * Soft((ring * 1.1 - i / 256.0) / 0.1);
            lamps.Set(i, 0, wheel[i] * glow);
            double at = i / 255.0;
            for (int d = 0; d < Dials; d++)
            {
                Rgb lit = d == 0 ? State.FromHsv(tone, at, 1) : d == 1 ? State.FromHsv(tone, strong, 0.25 + 0.75 * at) : pure;
                double full = d >= Clock ? (s.Plan ? 1 : 0.04) : d >= Level ? (s.Channels[d - Level] ? 0.8 : 0.04) : d == Nap && engine.Napping == 0 ? 0 : 1;
                lamps.Set(i, 1 + d, Rgb.Mix(dark, lit, Reach(angles[1 + d], at, arcs) * full));
            }
        }
        Rgb live = Mean(engine.Channels[0]);
        if (live.Max == 0) live = Mean(engine.Channels[3]);
        for (int i = 0; i < effects.Length; i++) Lamp(i, State.Effects[i] == s.Effect ? (s.On ? Lift(live) * rest : idle * 4) : idle + pure * (0.22 * warm[i]));
        for (int i = 0; i < 4; i++)
        {
            bool ready = engine.Ready(i);
            double blink = 0.5 + 0.5 * Math.Sin(clock.Elapsed.TotalSeconds * 5);
            Lamp(Jewels + i, ready ? Lift(Mean(engine.Channels[i])) * rest : new Rgb(0.8, 0.02, 0.02) * (blink * rest));
        }
        Rgb held = second ? s.Second * rest : main;
        Lamp(MainLamp, s.On ? Lift(main) : new Rgb());
        Lamp(Lens, s.On ? held * 1.1 : idle);
        for (int i = 0; i < 6; i++)
        {
            Lamp(Memory + i, State.Parse(s.Memory[i]) * ((s.Memory[i] == Chosen(s) ? 1.0 : 0.42 + 0.25 * warm[Memory + i]) * rest));
            Lamp(Scene + i, State.Parse(s.Scenes[i].Substring(0, 6)) * ((s.On && s.Matches(s.Scenes[i]) ? 1.0 : 0.09 + 0.25 * warm[Scene + i]) * rest));
        }
        Lamp(Auto, s.Lock ? pure * rest : idle);
        Lamp(Auto + 1, s.Plan ? pure * rest : idle);
        Lamp(Picks, State.FromHsv(s.Hue, s.Saturation, 1) * ((second ? 0.10 + 0.25 * warm[Picks] : 1) * rest));
        Lamp(Picks + 1, State.FromHsv(s.SecondHue, s.SecondSaturation, 1) * ((second ? 1 : 0.10 + 0.25 * warm[Picks + 1]) * rest));
        lamps.Show();

        room.Paint(rest);
        Brush tint = new SolidColorBrush(Screen(Lift(s.On ? held : idle)));
        bigPointer.Tint(tint);
        Color accent = Screen(Lift(held.Max > 0.02 ? held : pure));
        if (accent == Tile.Accent) return;
        Tile.Accent = accent;
        foreach (var t in tabs) t.Refresh();
    }

    double Rise(double from, double to) { return Soft((power - from) / (to - from)); }
    static double Soft(double v) { v = Math.Max(0, Math.Min(1, v)); return v * v * (3 - 2 * v); }
    static double Reach(double angle, double at, double arcs) { return Soft(((angle + 135) / 270 * arcs - at) / 0.08 + 0.5) * arcs; }
    public static Color Screen(Rgb c) { return Color.FromRgb(Rgb.Byte(Rgb.Screen(c.R)), Rgb.Byte(Rgb.Screen(c.G)), Rgb.Byte(Rgb.Screen(c.B))); }

    public static Rgb Lift(Rgb c) { return c.Max > 0 ? c * (Math.Sqrt(c.Max) / c.Max) : c; }

    public static Rgb Mean(Channel channel)
    {
        var colors = channel.Colors;
        var sum = new Rgb();
        foreach (var c in colors) sum += c;
        return sum * (1.0 / colors.Length);
    }

    void Lamp(int index, Rgb c)
    {
        c += new Rgb(1, 1, 1) * flash[index];
        for (int x = 0; x < 14; x++) lamps.Set(index % 18 * 14 + x, LampRow + index / 18, c);
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}

sealed class Pointer : FrameworkElement
{
    static readonly Brush slot = new SolidColorBrush(Color.FromArgb(210, 4, 4, 5)), white = new SolidColorBrush(Color.FromRgb(236, 236, 240));
    readonly RotateTransform turn = new RotateTransform();
    readonly bool big;
    Brush tint = white;

    public Pointer(bool big)
    {
        this.big = big;
        RenderTransform = turn;
        IsHitTestVisible = false;
    }

    public Pointer At(double x, double y)
    {
        Canvas.SetLeft(this, x);
        Canvas.SetTop(this, y);
        return this;
    }

    public void Turn(double angle) { if (turn.Angle != angle) turn.Angle = angle; }

    public void Tint(Brush brush)
    {
        if (((SolidColorBrush)brush).Color == ((SolidColorBrush)tint).Color) return;
        tint = brush;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext d)
    {
        if (big)
        {
            Color c = ((SolidColorBrush)tint).Color;
            var halo = new RadialGradientBrush(Color.FromArgb(110, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B));
            d.DrawEllipse(halo, null, new Point(0, -58), 13, 20);
            d.DrawRoundedRectangle(slot, null, new Rect(-3, -69, 6, 22), 3, 3);
            d.DrawRoundedRectangle(tint, null, new Rect(-1.6, -67.4, 3.2, 18.8), 1.6, 1.6);
        }
        else
        {
            d.DrawRoundedRectangle(slot, null, new Rect(-2, -20, 4, 13), 2, 2);
            d.DrawRoundedRectangle(tint, null, new Rect(-1, -19, 2, 11), 1, 1);
        }
    }
}

sealed class Room : Image
{
    readonly Engine engine;
    readonly Table lamps = new Table(64, 32);
    readonly Glow glow;
    int[] nearest;

    public Room(Engine engine)
    {
        this.engine = engine;
        Source = Art.Load("zimmer");
        Width = ((BitmapSource)Source).PixelWidth;
        Height = ((BitmapSource)Source).PixelHeight;
        Stretch = Stretch.Fill;
        Effect = glow = new Glow(Art.Load("zimmer_tasten"), lamps, Art.Load("zimmer_licht"), new Point4D(1.5 * 9.8746, 1.5 * 9.2562, 0.8216, 1 / (0.3559 - 0.8216)));
        Canvas.SetLeft(this, 48);
        Canvas.SetTop(this, 72);
    }

    public void Paint(double rest)
    {
        Rgb[] pc = engine.Channels[0].Colors, keys = engine.Channels[3].Colors;
        for (int x = 0; x < 64; x++)
        {
            Rgb c = pc[x * (pc.Length / 2 - 1) / 63] * rest;
            for (int y = 26; y < 32; y++) lamps.Set(x, y, c);
        }
        if (nearest == null || nearest.Max() >= keys.Length || nearest.Max() == 0 && keys.Length > 1) nearest = Map(engine.Channels[3]);
        for (int i = 0; i < nearest.Length; i++) lamps.Set(i % 64, i / 64, keys[Math.Min(nearest[i], keys.Length - 1)] * rest);
        lamps.Show();
        glow.SetValue(Glow.SecondProperty, Point(engine.Channels[1].Colors[0] * rest, 1.5 * 1.5025));
        glow.SetValue(Glow.ThirdProperty, Point(engine.Channels[2].Colors[0] * rest, 1.5 * 2.3153));
    }

    static Point3D Point(Rgb c, double power) { return new Point3D(c.R * power, c.G * power, c.B * power); }

    static int[] Map(Channel keys)
    {
        float[] px = keys.X, py = keys.Y;
        return Enumerable.Range(0, 64 * 23).Select(i =>
        {
            double x = i % 64 / 63.0, y = i / 64 / 22.0, best = double.MaxValue;
            int found = 0;
            for (int k = 0; k < Math.Min(px.Length, py.Length); k++)
            {
                double d = Math.Pow((px[k] - x) * 2.4, 2) + Math.Pow(py[k] - y, 2);
                if (d >= best) continue;
                best = d;
                found = k;
            }
            return found;
        }).ToArray();
    }
}
