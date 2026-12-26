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
    public static Brush Bright { get { return Ton.Bright; } }
    public static Brush Soft { get { return Ton.Soft; } }
    public static Brush Dim { get { return Ton.Dim; } }

    public static bool Plain;
    static readonly Typeface easy = new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    public static double Wide(string text, double size, double gap) { return text.Sum(c => new FormattedText(c.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Bright, 1.0).WidthIncludingTrailingWhitespace + gap); }

    public static void Draw(DrawingContext d, string text, double x, double y, double size, Brush brush, double gap, double align, double room = 9999, bool strong = false)
    {
        text = Sprache.T(Plain && text == "TASTATUR" ? "Tastatur" : text);
        if (Plain)
        {
            var line = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, strong ? face : easy, size < 11 ? size + 2 : size, brush, 1.0) { MaxTextWidth = Math.Max(10, room), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
            d.DrawText(line, new Point(x - line.Width * align, y - line.Height / 2));
            return;
        }
        if (gap > 0.6) text = Sprache.Upper(text);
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
    public Func<bool> On;
    public string Detail, Sign;
    public string[] Theme, Choices;
    public bool Row, Bare, Main;
    public WriteableBitmap Image;
    public Func<Rgb[]> Colors;
    public bool Tab;
    public event Action Other;
    string shown = "";
    readonly Feder place = new Feder(0.34, 0.82, 0.004);
    bool placed;

    static Brush Fill(byte a, byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromArgb(a, r, g, b)); x.Freeze(); return x; }

    public void Refresh()
    {
        string now = Text() + "|" + (Value == null ? "" : Value()) + "|" + (On == null ? "" : On().ToString()) + "|" + Lit() + (Lit() ? Accent.ToString() : "") + (Colors == null ? "" : string.Concat(Colors().Select(State.ToHex)));
        if (now == shown) return;
        shown = now;
        InvalidateVisual();
    }

    double Goal { get { return On != null ? (On() ? 1 : 0) : Array.IndexOf(Choices, Value()); } }

    public bool Advance(double step, bool calm)
    {
        if (On == null && Choices == null) return false;
        place.To = Goal;
        if (!place.Step(step, calm)) return false;
        InvalidateVisual();
        return true;
    }

    protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); InvalidateVisual(); }
    protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); InvalidateVisual(); }
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { if (Other != null) Other(); e.Handled = true; }
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e) { base.OnIsKeyboardFocusedChanged(e); InvalidateVisual(); }

    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight;
        bool lit = Lit();
        if (Lettering.Plain) { Easy(d, w, h, lit); return; }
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

    void Easy(DrawingContext d, double w, double h, bool lit)
    {
        Rect all = new Rect(0.5, 0.5, w - 1, h - 1);
        double round = Math.Min(7, h / 4);
        if (!placed && (On != null || Choices != null)) { place.Jump(Goal); placed = true; }
        if (Theme != null) { Sample(d, w, h, lit); }
        else if (Sign != null || Bare)
        {
            d.DrawRoundedRectangle(lit ? Ton.Wahl : IsMouseOver ? Ton.Hauch : Brushes.Transparent, null, new Rect(0, 0, w, h), 7, 7);
            Brush ink = lit || IsMouseOver ? Ton.Bright : Ton.Dim;
            if (Bare) Ton.Sign(d, Sign, w / 2, h / 2, 10, ink);
            else
            {
                Ton.Sign(d, Sign, 19, h / 2, 15, ink);
                Lettering.Draw(d, Text(), 38, h / 2, 13, lit ? Ton.Bright : Ton.Soft, 0, 0, w - 44, lit);
            }
        }
        else if (Row)
        {
            d.DrawRoundedRectangle(IsMouseOver ? Ton.Hauch : Brushes.Transparent, null, new Rect(1, 1, w - 2, h - 2), 7, 7);
            Lettering.Draw(d, Text(), 12, Detail == null ? h / 2 : h / 2 - 7, 9.6, Ton.Bright, 0, 0, w - 130);
            if (Detail != null) Lettering.Draw(d, Detail, 12, h / 2 + 7, 8.4, Ton.Dim, 0, 0, w - 130);
            if (On != null) Ton.Switch(d, w - 41, h / 2, place.At, 0.81);
            else if (Choices != null)
            {
                double each = 58, from = w - 14 - each * Choices.Length;
                d.DrawRoundedRectangle(Ton.Leiste, Ton.Linie, new Rect(from - 2, h / 2 - 13, each * Choices.Length + 4, 26), 6, 6);
                var here = new Rect(from + place.At * each, h / 2 - 11, each, 22);
                d.DrawRoundedRectangle(Ton.Karte, Ton.Linie, here, 5, 5);
                d.DrawRoundedRectangle(Ton.Wahl, null, here, 5, 5);
                for (int i = 0; i < Choices.Length; i++)
                {
                    Lettering.Draw(d, Choices[i], from + (i + 0.5) * each, h / 2, 9.4, Choices[i] == Value() ? Ton.Bright : Ton.Dim, 0, 0.5, each);
                }
            }
            else if (Value != null) Pill(d, Value(), w - 12, h / 2);
        }
        else
        {
            d.DrawRoundedRectangle(Main ? Ton.Akzent : Ton.Karte, Main ? null : lit ? new Pen(Ton.Akzent, 1.5) : Ton.Linie, all, round, round);
            if (IsMouseOver) d.DrawRoundedRectangle(Ton.Hauch, null, all, round, round);
            Brush text = lit ? Ton.Bright : Ton.Soft;
            if (Image != null)
            {
                d.PushClip(new RectangleGeometry(new Rect(4, 4, w - 8, h - 23), 4, 4));
                d.DrawImage(Image, new Rect(3, 3, w - 6, h - 21));
                d.Pop();
                Lettering.Draw(d, Text(), w / 2, h - 10, 9, text, 0, 0.5, w - 8);
            }
            else if (Colors != null)
            {
                Rgb[] c = Colors();
                var strip = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
                for (int i = 0; i < c.Length; i++) strip.GradientStops.Add(new GradientStop(Panel.Screen(c[i]), c.Length == 1 ? 0 : 0.2 + 0.6 * i / (c.Length - 1)));
                d.DrawRoundedRectangle(strip, null, new Rect(6, 6, w - 12, h - 32), 4, 4);
                Lettering.Draw(d, Text(), 9, h - 13.5, w > 125 ? 13 : 9.6, text, 0, 0, w - 16);
            }
            else if (Value != null)
            {
                Lettering.Draw(d, Text(), 12, h / 2, 9.6, Ton.Bright, 0, 0, w - 90);
                if (On != null) Ton.Switch(d, w - 39, h / 2, place.At, 0.81);
                else Lettering.Draw(d, Value(), w - 12, h / 2, 9.4, lit ? Ton.Akzent : Ton.Dim, 0, 1);
            }
            else Lettering.Draw(d, Text(), w / 2, h / 2, h > 29 && Parent is Canvas && ((Canvas)Parent).Width > 800 ? 12.5 : 9.6, Main ? (Brush)Ink : text, 0, 0.5, w - 10);
        }
        if (IsKeyboardFocused && InputManager.Current.MostRecentInputDevice is KeyboardDevice) d.DrawRoundedRectangle(null, Ton.Tastatur, new Rect(0.75, 0.75, w - 1.5, h - 1.5), round, round);
    }

    static Brush Ink { get { Color c = Ton.Akzent.Color; return 0.3 * c.R + 0.59 * c.G + 0.11 * c.B > 130 ? new SolidColorBrush(Color.FromRgb(0x1e, 0x13, 0x0c)) : Brushes.White; } }

    static void Pill(DrawingContext d, string text, double right, double y)
    {
        var size = new FormattedText(Sprache.T(text), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10.4, Ton.Bright, 1.0);
        double wide = Math.Max(54, size.Width + 22);
        d.DrawRoundedRectangle(Ton.Wahl, null, new Rect(right - wide, y - 10, wide, 20), 5, 5);
        Lettering.Draw(d, text, right - wide / 2, y, 9.2, Ton.Bright, 0, 0.5, wide - 8);
    }

    void Sample(DrawingContext d, double w, double h, bool lit)
    {
        double low = h - 20;
        Func<int, Brush> ink = i => new SolidColorBrush(Ton.Hex(Theme[i]));
        d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
        d.PushClip(new RectangleGeometry(new Rect(2, 2, w - 4, low - 4), 6, 6));
        d.DrawRectangle(ink(2), null, new Rect(0, 0, w, low));
        d.DrawRectangle(ink(7), null, new Rect(0, 0, w * 0.27, low));
        for (int i = 0; i < 3; i++) d.DrawRoundedRectangle(ink(i == 0 ? 4 : 5), null, new Rect(9, 11 + i * 9, w * 0.27 - (i == 1 ? 22 : 16), 3), 1.5, 1.5);
        d.DrawRoundedRectangle(ink(3), null, new Rect(w * 0.27 + 8, 9, w * 0.73 - 18, low - 20), 4, 4);
        d.DrawRoundedRectangle(ink(4), null, new Rect(w * 0.27 + 16, 17, 42, 3), 1.5, 1.5);
        d.DrawRoundedRectangle(ink(5), null, new Rect(w * 0.27 + 16, 25, 28, 3), 1.5, 1.5);
        d.DrawRoundedRectangle(ink(6), null, new Rect(w - 42, low - 26, 24, 9), 3, 3);
        d.Pop();
        d.DrawRoundedRectangle(null, lit ? new Pen(Ton.Akzent, 2) : IsMouseOver ? new Pen(Ton.Dim, 1) : Ton.Linie, new Rect(1, 1, w - 2, low - 2), 7, 7);
        Lettering.Draw(d, Text(), 3, h - 8, 9.2, lit ? Ton.Bright : Ton.Soft, 0, 0, w - 6, lit);
    }
}

sealed class Bar : Slider
{
    public Func<double, string> Write;
    public string Label;
    public bool Slim;
    public Brush Track;

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); CaptureMouse(); Pull(e); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Pull(e); }
    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e) { ReleaseMouseCapture(); e.Handled = true; }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { Value += SmallChange * Math.Sign(e.Delta); e.Handled = true; }
    protected override void OnValueChanged(double before, double now) { base.OnValueChanged(before, now); InvalidateVisual(); }
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e) { base.OnIsKeyboardFocusedChanged(e); InvalidateVisual(); }
    double Room { get { return ActualWidth - (Slim ? 52 : 0); } }
    void Pull(MouseEventArgs e) { Value = Minimum + (Maximum - Minimum) * Math.Max(0, Math.Min(1, (e.GetPosition(this).X - 6) / (Room - 12))); }

    protected override void OnRender(DrawingContext d)
    {
        double w = Room, at = 6 + (w - 12) * (Value - Minimum) / (Maximum - Minimum), y = Slim ? ActualHeight / 2 : ActualHeight - 9;
        Brush accent = Lettering.Plain ? Ton.Akzent : new SolidColorBrush(Tile.Accent), groove = Ton.Bahn;
        Hit.Draw(d, this, 5);
        if (Slim) Lettering.Draw(d, Write(Value), ActualWidth - 4, y, 12, Ton.Soft, 0, 1);
        else
        {
            Lettering.Draw(d, Label, 6, 9, 9.5, Lettering.Soft, 1.1, 0);
            Lettering.Draw(d, Write(Value), w - 6, 9, 9.5, Lettering.Bright, 0.8, 1);
        }
        if (Track != null) d.DrawRoundedRectangle(Track, null, new Rect(6, y - 3, w - 12, 6), 3, 3);
        else d.DrawRoundedRectangle(groove, null, new Rect(6, y - 1.5, w - 12, 3), 1.5, 1.5);
        if (Track == null) d.DrawRoundedRectangle(accent, null, new Rect(6, y - 1.5, Math.Max(0, at - 6), 3), 1.5, 1.5);
        if (Lettering.Plain) d.DrawEllipse(Ton.Knauf, new Pen(new SolidColorBrush(Color.FromArgb(50, 0, 0, 0)), 1), new Point(at, y), 6.5, 6.5);
        else d.DrawEllipse(Lettering.Bright, null, new Point(at, y), 5, 5);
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
            Lettering.Draw(d, "Tastatur nicht verbunden", ActualWidth / 2, ActualHeight / 2, 11, Lettering.Dim, 1.6, 0.5);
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
            if (label != "") Lettering.Draw(d, label, r.X + r.Width / 2, r.Y + r.Height / 2, 9, 0.3 * c.R + 0.59 * c.G + 0.11 * c.B > 120 ? Brushes.Black : own || Lettering.Plain ? Brushes.White : Lettering.Soft, 0, 0.5);
        }
    }
}

sealed class Curves : Control
{
    const double Left = 190, Right = 652, Top = 34, Row = 78, Tall = 52;
    static readonly Pen retro = new Pen(new SolidColorBrush(Color.FromRgb(44, 44, 52)), 1);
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
        Pen line = Lettering.Plain ? Ton.Linie : retro;
        int end = Values.Minute, start = end - Values.Day;
        Func<int, double> at = minute => Left + (Right - Left) * (minute - start) / Values.Day;
        Lettering.Draw(d, "Jetzt", 20, 16, 10, Lettering.Soft, 1.6, 0);
        Lettering.Draw(d, "Letzte 24 Stunden", Left, 16, 10, Lettering.Soft, 1.6, 0);
        bool over = mouse >= Left && mouse <= Right && history.Length > 0;
        int[] near = over ? history.OrderBy(h => Math.Abs(at(h[0]) - mouse)).First() : null;
        if (over && Math.Abs(at(near[0]) - mouse) > 8) near = null;
        if (near != null) Lettering.Draw(d, new DateTime(1970, 1, 1).AddMinutes(near[0]).ToLocalTime().ToString("HH:mm"), Right, 16, 10, Lettering.Bright, 0.8, 1);
        Brush accent = Lettering.Plain ? Ton.Akzent : new SolidColorBrush(Tile.Accent);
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
        for (int h = 0; h <= 24; h += 6) Lettering.Draw(d, h == 24 ? "Jetzt" : "-" + (24 - h) + " H", Left + (Right - Left) * h / 24.0, H, 9, Lettering.Dim, 0.6, h / 24.0);
        if (history.Length < 2) Lettering.Draw(d, "Der Verlauf füllt sich, ein Wert je Minute", (Left + Right) / 2, Top + Tall / 2, 9.5, Lettering.Dim, 1, 0.5);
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
    readonly Canvas sheet = new Canvas { Width = W, Height = H }, carrier = new Canvas { Width = W, Height = H };
    readonly Image leaving = new Image { Width = W, Height = H, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    readonly TranslateTransform slide = new TranslateTransform(), away = new TranslateTransform();
    readonly Feder travel = new Feder(0.46, 1, 0.0006);
    int side = 1;
    bool fromRoom;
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
    double time, since;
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
        sheet.Background = back;
        carrier.RenderTransform = slide;
        leaving.RenderTransform = away;
        sheet.Children.Add(body);
        Children.Add(leaving);
        carrier.Children.Add(sheet);
        Children.Add(carrier);
        travel.Jump(1);
        reading.Tick += (s, e) => { if (!IsVisible) return; if (curves != null) curves.Read(); if (Page == GamesAt) Sync(); };
    }

    public Brush Back { set { sheet.Background = value; } }
    public double Cover { get { return Page == 0 ? 1 - travel.At : fromRoom ? travel.At : 1; } }

    ImageSource Photo()
    {
        var source = PresentationSource.FromVisual(this);
        double scale = source == null ? 1 : source.CompositionTarget.TransformToDevice.M11;
        var view = new DrawingVisual();
        using (var d = view.RenderOpen())
        {
            if (leaving.Visibility == Visibility.Visible) d.DrawImage(leaving.Source, new Rect(away.X, 0, W, H));
            if (sheet.Visibility == Visibility.Visible) d.DrawRectangle(new VisualBrush(sheet) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, W, H), Stretch = System.Windows.Media.Stretch.Fill }, null, new Rect(slide.X, 0, W, H));
        }
        var photo = new RenderTargetBitmap((int)Math.Ceiling(W * scale), (int)Math.Ceiling(H * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        photo.Render(view);
        photo.Freeze();
        return photo;
    }

    public void Go(int page, bool calm)
    {
        if (page == Page) return;
        reading.Stop();
        fromRoom = Page == 0;
        side = page > Page ? 1 : -1;
        calm |= !IsVisible && !fromRoom;
        leaving.Source = calm || Visibility != Visibility.Visible ? null : Photo();
        leaving.Visibility = leaving.Source == null ? Visibility.Collapsed : Visibility.Visible;
        Page = page;
        built = "";
        note = "";
        if (page == 5) open = Desk.Open();
        sheet.Visibility = page == 0 ? Visibility.Collapsed : Visibility.Visible;
        Visibility = page == 0 && calm ? Visibility.Collapsed : Visibility.Visible;
        travel.Jump(0);
        travel.To = 1;
        if (calm) travel.Jump(1);
        Move();
        Sync();
    }

    void Move()
    {
        slide.X = side * W * (1 - travel.At);
        away.X = -side * W * travel.At;
        if (travel.At != 1) return;
        leaving.Visibility = Visibility.Collapsed;
        leaving.Source = null;
        if (Page == 0) Visibility = Visibility.Collapsed;
    }

    public void Sync()
    {
        if (Page == 0) return;
        var s = engine.State;
        string shape = Page + Sprache.Code + "|" + (Page == 2 ? s.Effect : Page == 3 ? engine.Channels[3].X.Length.ToString() : Page == 4 ? string.Join("|", s.Extra) : Page == 5 ? string.Join("|", s.Rules.Select(r => r.Split(';')[0])) + string.Join("|", open) : Page == GamesAt ? string.Join("|", Library.Names) : "");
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
            new Action[] { null, EffectPage, ChannelPage, KeyPage, ScenePage, ProgramPage, BalancePage, ValuePage, GamePage, Lettering.Plain ? (Action)EasyMore : MorePage, LookPage }[Page]();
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
        bool moving = travel.Step(step, calm);
        if (moving) Move();
        if (Page == 0) return moving;
        foreach (var t in tiles) moving |= t.Advance(step, calm);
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

    static readonly double[] margins = { 0, 12.4, 20, 16, 20, 20, 20, 0, 20, 0, 0 };
    double Near { get { return Lettering.Plain ? margins[Page] : 0; } }
    double Rise { get { return Lettering.Plain && (Page == 2 || Page >= 4 && Page <= 6) ? 17 : 0; } }
    double Stretch { get { return W / (W - 2 * Near); } }

    T Put<T>(T control, string name, double x, double y, double w, double h, string tip = null) where T : Control
    {
        x = (x - Near) * Stretch;
        y -= Rise;
        w *= Stretch;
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
        Canvas.SetLeft(body.Children[body.Children.Count - 1], (x - Near) * Stretch);
        Canvas.SetTop(body.Children[body.Children.Count - 1], y - Rise);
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
            var tile = Put("Auswahl " + Title(effect), () => Title(effect), 12 + i % 7 * 93.2, 8 + i / 7 * 57.5, 88, 54, () => engine.Change(s => { s.Effect = effect; s.On = true; }), Panel.EffectTips[i]);
            tile.Lit = () => engine.State.Effect == effect;
            tile.Image = new WriteableBitmap(PreviewW, PreviewH, 96, 96, PixelFormats.Bgr32, null);
            RenderOptions.SetBitmapScalingMode(tile, BitmapScalingMode.Linear);
            previews.Add(new KeyValuePair<string, WriteableBitmap>(effect, tile.Image));
        }
    }

    void ChannelPage()
    {
        string[] choices = new[] { "" }.Concat(State.Effects.Where(State.IsOwn)).ToArray();
        Say("Eigener Effekt je Kanal", 20, 26);
        for (int i = 0; i < 4; i++)
        {
            int k = i;
            double y = 44 + 44 * i;
            string label = engine.Channels[k].Label;
            Action<int> roll = by => engine.Change(s => s.Own[k] = choices[(Array.IndexOf(choices, s.Own[k]) + by + choices.Length) % choices.Length]);
            Put(label + " voriger Effekt", () => "‹", 20, y, 34, 36, () => roll(-1));
            var tile = Put(label + " Effekt", () => label, 60, y, 330, 36, () => roll(1), "Klick: nächster Effekt. Rechtsklick: wieder wie alle");
            tile.Value = () => engine.State.Own[k] == "" ? "Wie alle" : Title(engine.State.Own[k]);
            tile.Lit = () => engine.State.Own[k] != "";
            tile.Other += () => engine.Change(s => s.Own[k] = "");
            Put(label + " nächster Effekt", () => "›", 396, y, 34, 36, () => roll(1));
        }
        Put("Alle Kanäle gleich", () => "Alle gleich", 450, 44, 202, 36, () => engine.Change(s => s.Own = new[] { "", "", "", "" }));
        Say("Beispiel: PC auf Fest, Tastatur auf Tippen.", 450, 100, true);
        Say("Szenen merken sich das mit.", 450, 118, true);

        string effect = engine.State.Effect;
        Say(Sprache.F("Feinschliff für {0}", Sprache.T(Title(effect))), 20, 240);
        size = Put(new Bar { Minimum = 0.3, Maximum = 3, SmallChange = 0.1, LargeChange = 0.5, Label = "Mustergröße", Write = v => Math.Round(v * 100) + " %", Value = 1 }, "Mustergröße", 20, 258, 300, 40);
        floor = Put(new Bar { Minimum = 0, Maximum = 0.6, SmallChange = 0.05, LargeChange = 0.1, Label = "Mindestlicht", Write = v => Math.Round(v * 100) + " %" }, "Mindestlicht", 352, 258, 300, 40, "Dunkle Stellen werden nie dunkler als das");
        size.ValueChanged += (s, e) => Shape((ref Tune t) => t.Size = Math.Abs(size.Value - 1) < 0.04 ? 1 : Math.Round(size.Value, 2));
        floor.ValueChanged += (s, e) => Shape((ref Tune t) => t.Floor = Math.Round(floor.Value, 2));
        var back = Put("Richtung umkehren", () => "Richtung", 20, 310, 300, 36, () => Shape((ref Tune t) => t.Back = !t.Back));
        back.Value = () => engine.State.Tuned(effect).Back ? "Umgekehrt" : "Normal";
        back.Lit = () => engine.State.Tuned(effect).Back;
        Put("Feinschliff zurücksetzen", () => "Zurücksetzen", 352, 310, 300, 36, () => Shape((ref Tune t) => t = Tune.Plain));
    }

    delegate void Edit(ref Tune tune);

    void Shape(Edit edit) { if (!syncing) engine.Change(s => edit(ref s.Tunes[Array.IndexOf(State.Effects, s.Effect)])); }

    void KeyPage()
    {
        map = Put(new KeyMap(engine.Channels[3], () => engine.State) { Focusable = false }, "Tastatur bemalen", 16, 12, 640, 268);
        map.Painted += (lamp, on) => Paint(new[] { lamp }, on);
        string[] names = { "WASD", "Pfeile", "F-Tasten", "Zahlen", "Rand" };
        int[][] groups = { KeyNumbers.Wasd, KeyNumbers.Arrows, KeyNumbers.Functions, KeyNumbers.Digits, KeyNumbers.Edge };
        for (int i = 0; i < names.Length; i++)
        {
            string name = names[i];
            int[] group = groups[i];
            var tile = Put("Bemalen " + Title(name.ToLower()), () => name, 16 + i * 91.5, 290, 86, 32, () => Paint(Lamps(group), true), "Mit der eingestellten Farbe. Rechtsklick löscht");
            tile.Other += () => Paint(Lamps(group), false);
        }
        Put("Tastenfarben löschen", () => "Alles löschen", 16 + 5 * 91.5, 290, 182, 32, () => engine.Change(s => s.Keys = new Dictionary<int, string>()));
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
        Say("Meine Szenen", 20, 26);
        Say(s0.Extra.Length + " von " + State.MaxExtra, 130, 26, true);
        for (int i = 0; i < s0.Extra.Length; i++)
        {
            string entry = s0.Extra[i], name = entry.Substring(0, entry.IndexOf(';')), scene = entry.Substring(name.Length + 1);
            string[] p = scene.Split(' ');
            double x = 20 + i % 4 * 160, y = 44 + i / 4 * 74;
            var tile = Put("Eigene Szene " + name, () => name, x, y, 122, 64, () => engine.Change(s => s.Apply(scene)), Sprache.F("{0}, {1} % hell", Sprache.T(Title(p[2])), p[4]));
            tile.Lit = () => engine.State.On && engine.State.Matches(scene);
            tile.Colors = () => p[1] == "-" ? new[] { State.Parse(p[0]) } : new[] { State.Parse(p[0]), State.Parse(p[1]) };
            Put("Szene " + name + " löschen", () => "×", x + 125, y, 27, 64, () => engine.Change(s =>
            {
                s.Extra = s.Extra.Where(e => e != entry).ToArray();
                s.Rules = s.Rules.Where(r => s.FindScene(r.Split(';')[1]) != null).ToArray();
            }));
        }
        Say("Jetziges Licht speichern", 20, 284);
        var box = new TextBox { Text = naming, MaxLength = 14, Width = 300, Height = 34, FontSize = 13 };
        if (Lettering.Plain) { Ton.Box(box); box.Background = Ton.Karte; box.FontSize = 11.5; box.Padding = new Thickness(8, 0, 8, 0); }
        else { box.Background = new SolidColorBrush(Color.FromRgb(30, 30, 35)); box.Foreground = box.CaretBrush = Lettering.Bright; box.BorderBrush = new SolidColorBrush(Color.FromRgb(70, 70, 80)); box.Padding = new Thickness(8, 7, 8, 0); }
        AutomationProperties.SetName(box, Sprache.T("Name der Szene"));
        Canvas.SetLeft(box, 20 - Near);
        box.Width *= Stretch;
        Canvas.SetTop(box, 302 - Rise);
        body.Children.Add(box);
        box.TextChanged += (s, e) => naming = box.Text;
        Action store = () =>
        {
            bool ok = false;
            string name = naming;
            naming = "";
            engine.Change(s => ok = s.AddScene(name));
            if (!ok) naming = name;
            note = ok ? "" : State.CleanName(name) == "" ? "Erst einen Namen eintippen" : engine.State.Extra.Length >= State.MaxExtra ? "Alle Plätze belegt" : "Name schon vergeben";
            if (ok) box.Text = "";
            Refresh();
        };
        box.KeyDown += (s, e) => { if (e.Key == Key.Enter) { store(); e.Handled = true; } };
        Put("Szene speichern", () => note == "" ? "Speichern" : note, 330, 302, 322, 34, store).Main = true;
    }

    void ProgramPage()
    {
        var s0 = engine.State;
        Say("Programm vorn, Szene an", 20, 26);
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
            tile.Value = () => Title(scene(engine.State));
            Put("Regel " + file + " löschen", () => "×", 347, y, 27, 33, () => engine.Change(s => s.Rules = s.Rules.Where(r => !r.StartsWith(file + ";")).ToArray()));
        }
        if (s0.Rules.Length == 0)
        {
            Say("Noch keine Regel. Rechts ein offenes Programm", 20, 56, true);
            Say("anklicken, dann hier die Szene wählen. Danach", 20, 74, true);
            Say("kommt dein altes Licht von selbst zurück.", 20, 92, true);
        }
        Say("Offene Programme", 400, 26);
        var rest = open.Where(o => !s0.Rules.Any(r => r.StartsWith(o + ";", StringComparison.OrdinalIgnoreCase))).Take(9).ToArray();
        for (int i = 0; i < rest.Length; i++)
        {
            string file = rest[i];
            Put("Regel anlegen für " + file, () => "+  " + Short(file), 400, 44 + i * 30, 252, 26, () => engine.Change(s => { if (s.Rules.Length < State.MaxRules) s.Rules = s.Rules.Concat(new[] { file + ";zocken" }).ToArray(); }));
        }
        Put("Programme neu suchen", () => "Neu suchen", 400, 314, 252, 33, () => { open = Desk.Open(); built = ""; Sync(); });
    }

    static string Short(string file)
    {
        string name = Path.GetFileNameWithoutExtension(file);
        return (name.Length > 20 ? name.Substring(0, 19) + "…" : name);
    }

    void BalancePage()
    {
        string[] colors = { "Rot", "Grün", "Blau" };
        Say("Farbabgleich je Kanal", 20, 26);
        for (int i = 0; i < 12; i++)
        {
            int slot = i;
            if (i % 3 == 0) Say(engine.Channels[i / 3].Label, 20, 72 + i / 3 * 54);
            var bar = gains[i] = Put(new Bar { Minimum = State.LeastGain, Maximum = 1, SmallChange = 0.01, LargeChange = 0.05, Label = colors[i % 3], Write = v => Math.Round(v * 100) + " %", Value = engine.State.Gains[i] }, engine.Channels[i / 3].Label + " Anteil " + Title(colors[i % 3].ToLower()), 120 + i % 3 * 180, 50 + i / 3 * 54, 170, 40);
            bar.ValueChanged += (s, e) => { if (!syncing) engine.Change(x => x.Gains[slot] = Math.Round(bar.Value, 2)); };
        }
        var white = Put("Weiß zum Abgleichen", () => kept == null ? "Weiß zeigen" : "Zurück zu meinem Licht", 20, 276, 300, 36, () =>
        {
            string old = kept;
            kept = old == null ? engine.State.Capture() : null;
            engine.Change(s => s.Apply(old ?? "FFFFFF - fest 50 100"));
        });
        white.Lit = () => kept != null;
        Put("Abgleich zurücksetzen", () => "Zurücksetzen", 352, 276, 300, 36, () => engine.Change(s => s.Gains = new State().Gains));
        Say("Weiß zeigen, dann je Kanal wegnehmen, was zu stark ist, bis alle gleich aussehen.", 20, 336, true);
    }

    void ValuePage()
    {
        if (Lettering.Plain) Karte.Place(body, 0, 0, W, H, 8);
        curves = new Curves { Width = W, Height = H };
        AutomationProperties.SetName(curves, Sprache.T("Messwerte der letzten 24 Stunden"));
        body.Children.Add(curves);
        curves.Read();
    }

    void GamePage()
    {
        string[] names = Library.Names;
        Say("Spiele-Licht, Klick schaltet ein Spiel aus", 20, 18);
        for (int i = 0; i < Math.Min(names.Length, 27); i++)
        {
            string name = names[i];
            bool live = Library.Live.Contains(name);
            var tile = Put("Spiel " + name, () => Lettering.Plain ? Ton.Game(name) : name, 20 + i % 3 * 214, 32 + i / 3 * 31, 204, 28, () => engine.Change(s => s.Mute = s.Mute.Contains(name) ? s.Mute.Where(n => n != name).ToArray() : s.Mute.Concat(new[] { name }).ToArray()), live ? tips[Array.IndexOf(Library.Live, name)] : "Farben aus dem Bild, Wucht aus dem Ton, roter Rand bei Treffern");
            tile.Value = () => !engine.State.Games || engine.State.Mute.Contains(name) ? "Aus" : engine.Gaming == name ? "Spielt" : live ? "Live" : "Bild";
            tile.Lit = () => engine.Gaming == name;
        }
        var show = Put("Vorschau", () => "Vorschau", 20, 320, 418, 32, () => { if (games != null) games.Preview(); Refresh(); }, "Zeigt zehn Sekunden lang ein Beispiel. Noch ein Klick: nächstes Spiel");
        show.Value = () => games == null || games.Sampling == "" ? "Abspielen" : games.Sampling;
        show.Lit = () => games != null && games.Sampling != "";
        var all = Put("Spiele-Licht gesamt", () => "Gesamt", 448, 320, 204, 32, () => engine.Change(s => s.Games = !s.Games));
        all.Value = () => engine.State.Games ? "An" : "Aus";
        all.Lit = () => engine.State.Games && !Lettering.Plain;
        all.On = () => engine.State.Games;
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
        Func<int, string> minutes = m => m == 0 ? "Aus" : m == 1 ? "Jede Minute" : Sprache.F("Alle {0} Min", m);
        Func<int[], int, int> next = (list, now) => list[(Array.IndexOf(list, now) + 1) % list.Length];
        Say("Automatik", 20, 26);
        Option("Wechsel", "Holt der Reihe nach Szenen oder Effekte", 20, 44, () => minutes(engine.State.Cycle), () => engine.State.Cycle > 0, () => engine.Change(s => s.Cycle = next(cycles, s.Cycle)));
        Option("Wechselt durch", null, 20, 86, () => engine.State.CycleEffects ? "Effekte" : "Szenen", () => false, () => engine.Change(s => s.CycleEffects = !s.CycleEffects));
        Option("Leerlauf dunkel", "Ohne Maus und Tastatur wird es dunkel. Videos und Spiele zählen als Benutzung", 20, 128, () => engine.State.Idle == 0 ? "Aus" : Sprache.F("Nach {0} Min", engine.State.Idle), () => engine.State.Idle > 0, () => engine.Change(s => s.Idle = next(idles, s.Idle)));
        Say("Programm", 352, 26);
        Option("Tastenkürzel", "Strg+Alt mit L, Bild auf, Bild ab, Pos1", 352, 44, () => engine.State.Hotkeys ? "An" : "Aus", () => engine.State.Hotkeys, () => engine.Change(s => s.Hotkeys = !s.Hotkeys));
        Option("Mit Windows starten", null, 352, 86, () => Startup.On ? "An" : "Aus", () => Startup.On, () => { Startup.On = !Startup.On; Refresh(); });
        Option("Spiele-Licht", "Das laufende Spiel steuert das Licht. Einzelne Spiele stehen auf der Seite Spiele", 352, 128, () => engine.Gaming != "" ? engine.Gaming : engine.State.Games ? "An" : "Aus", () => engine.State.Games, () => engine.Change(s => s.Games = !s.Games));
        Option("Stil", "Normal: schlichtes Fenster. Retro: das Gerät mit Knöpfen, Hebeln und Zimmer", 352, 170, () => engine.State.Retro ? "Retro" : "Normal", () => false, () => engine.Change(s => s.Retro = !s.Retro));
        Option("Sprache", "Klick nimmt die nächste Sprache", 20, 170, Tongue, () => false, NextTongue);
        Say("Sicherung", 20, 222);
        Put("Einstellungen sichern", () => "Alles in Datei sichern", 20, 236, 300, 36, () => Files(true));
        Put("Einstellungen laden", () => "Aus Datei laden", 352, 236, 300, 36, () => Files(false));
        Say("Tastenkürzel: Strg+Alt+L an/aus, Bild auf und ab heller und dunkler, Pos1 nächste Szene.", 20, 290, true);
        Say("Tipp-Effekte merken sich nur Ort und Zeit eines Anschlags, Ton und Bildschirm bleiben im Arbeitsspeicher.", 20, 310, true);
        Say("RAM-Licht geht nur über einen Treiber tief im System. Den hat diese App absichtlich nicht.", 20, 330, true);
    }

    void EasyMore()
    {
        Func<int, string> minutes = m => m == 0 ? "Aus" : m == 1 ? "Jede Minute" : Sprache.F("Alle {0} Min", m);
        Func<int[], int, int> next = (list, now) => list[(Array.IndexOf(list, now) + 1) % list.Length];
        Say("Automatik", 2, 8);
        Karte.Place(body, 0, 20, W, 114, 8, 38);
        Line("Wechsel", "Holt der Reihe nach Szenen oder Effekte", 20, () => engine.Change(s => s.Cycle = next(cycles, s.Cycle))).Value = () => minutes(engine.State.Cycle);
        Line("Wechselt durch", "Was beim Wechsel an die Reihe kommt", 58, () => engine.Change(s => s.CycleEffects = !s.CycleEffects)).Value = () => engine.State.CycleEffects ? "Effekte" : "Szenen";
        Line("Leerlauf dunkel", "Ohne Maus und Tastatur wird es dunkel. Videos und Spiele zählen als Benutzung", 96, () => engine.Change(s => s.Idle = next(idles, s.Idle))).Value = () => engine.State.Idle == 0 ? "Aus" : Sprache.F("Nach {0} Min", engine.State.Idle);
        Say("Programm", 2, 150);
        Karte.Place(body, 0, 162, W, 114, 8, 38);
        Line("Tastenkürzel", "Strg+Alt+L an und aus, Bild auf und ab heller und dunkler, Pos1 nächste Szene", 162, () => engine.Change(s => s.Hotkeys = !s.Hotkeys)).On = () => engine.State.Hotkeys;
        Line("Mit Windows starten", "Läuft still im Hintergrund, bis du das Fenster öffnest", 200, () => { Startup.On = !Startup.On; Refresh(); }).On = () => Startup.On;
        Line("Spiele-Licht", "Das laufende Spiel steuert das Licht. Einzelne Spiele stehen auf der Seite Spiele", 238, () => engine.Change(s => s.Games = !s.Games)).On = () => engine.State.Games;
        Put("Einstellungen sichern", () => "Alles in Datei sichern", 0, 288, 331, 30, () => Files(true));
        Put("Einstellungen laden", () => "Aus Datei laden", 341, 288, 331, 30, () => Files(false));
        Say("Tippen merkt sich nur Ort und Zeit eines Anschlags. Ton und Bildschirm verlassen den Arbeitsspeicher nie.", 2, 334, true);
        Say("RAM-Licht bräuchte einen Treiber tief im System, den hat diese App absichtlich nicht.", 2, 350, true);
    }

    Tile Line(string name, string detail, double y, Action click)
    {
        var tile = Put(name, () => name, 0, y, W, 38, click);
        tile.Row = true;
        tile.Detail = detail;
        AutomationProperties.SetHelpText(tile, Sprache.T(detail));
        return tile;
    }

    void LookPage()
    {
        Karte.Place(body, 0, 0, W, 80, 8);
        var kind = Line("Stil", "Normal ist dieses Fenster. Retro ist das Gerät mit Knöpfen, Hebeln und Zimmer", 2, () => engine.Change(s => s.Retro = !s.Retro));
        kind.Choices = new[] { "Normal", "Retro" };
        kind.Value = () => engine.State.Retro ? "Retro" : "Normal";
        Line("Sprache", "Klick nimmt die nächste Sprache", 40, NextTongue).Value = Tongue;
        Say("Theme", 2, 96);
        for (int i = 0; i < Themen.Alle.Length; i++)
        {
            string[] t = Themen.Alle[i];
            var tile = Put("Theme " + t[1], () => t[1], i % 4 * 170, 107 + i / 4 * 85, 162, 80, () => engine.Change(s => s.Theme = t[0]));
            tile.Theme = t;
            tile.Lit = () => engine.State.Theme == t[0];
        }
    }

    string Tongue() { return Sprache.Alle.First(l => l[0] == Sprache.Wahl)[1]; }
    void NextTongue() { engine.Change(s => s.Language = Sprache.Alle[(Array.FindIndex(Sprache.Alle, l => l[0] == Sprache.Wahl) + 1) % Sprache.Alle.Length][0]); }

    void Option(string name, string tip, double x, double y, Func<string> value, Func<bool> lit, Action click)
    {
        var tile = Put(name, () => name, x, y, 300, 36, click, tip);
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
            else if (new FileInfo(dialog.FileName).Length < 65536)
            {
                var loaded = State.Load(File.ReadAllText(dialog.FileName));
                loaded.Retro = engine.State.Retro;
                loaded.Theme = engine.State.Theme;
                loaded.Language = engine.State.Language;
                engine.Replace(loaded);
            }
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
