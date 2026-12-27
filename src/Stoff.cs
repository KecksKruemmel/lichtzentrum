using System;
using System.Windows;
using System.Windows.Media;

static class Stoff
{
    public static readonly LinearGradientBrush Fläche = Down(2), Metall = Down(3), Druck = Down(2), Kante = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0.7, 1) };
    public static readonly SolidColorBrush Tief = new SolidColorBrush(), Licht = new SolidColorBrush();
    static readonly Pen edge = new Pen(Kante, 1.5), thick = new Pen(Kante, 2.5), gleam = new Pen(Licht, 1), thin = new Pen(Kante, 1), low = new Pen(new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), 1);
    static readonly Brush[] shade = { Black(26), Black(30), Black(40) };

    static Stoff() { for (int i = 0; i < 4; i++) Kante.GradientStops.Add(new GradientStop(Colors.Gray, new[] { 0, 0.22, 0.6, 1 }[i])); }

    static LinearGradientBrush Down(int stops)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0.35, 0), EndPoint = new Point(0.65, 1) };
        for (int i = 0; i < stops; i++) b.GradientStops.Add(new GradientStop(Colors.Gray, i / (stops - 1.0)));
        return b;
    }

    static Brush Black(byte alpha) { var b = new SolidColorBrush(Color.FromArgb(alpha, 0, 0, 0)); b.Freeze(); return b; }
    public static double Bright(Color c) { return (0.3 * c.R + 0.6 * c.G + 0.1 * c.B) / 255; }
    public static bool Hell { get { return Bright(Ton.Grund.Color) > 0.6; } }

    static Color Mix(Color a, Color b, double t) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }

    static void Fill(GradientBrush b, params Color[] colors) { for (int i = 0; i < colors.Length; i++) b.GradientStops[i].Color = colors[i]; }

    public static void Set()
    {
        Color g = Ton.Grund.Color, k = Ton.Karte.Color, d = Ton.Dim.Color, w = Colors.White, b = Colors.Black;
        if (Hell)
        {
            Fill(Fläche, w, Mix(g, b, 0.045));
            Fill(Metall, w, Mix(g, b, 0.06), Mix(g, b, 0.16));
            Fill(Kante, Mix(g, b, 0.12), Mix(d, w, 0.35), Mix(g, b, 0.14), Mix(d, w, 0.2));
            Fill(Druck, Mix(g, b, 0.16), Mix(g, b, 0.05));
            Tief.Color = Mix(g, b, 0.2);
            Licht.Color = Color.FromArgb(230, 255, 255, 255);
        }
        else
        {
            Fill(Fläche, Mix(k, w, 0.085), Mix(k, b, 0.22));
            Fill(Metall, Mix(k, w, 0.3), Mix(k, w, 0.1), Mix(k, b, 0.3));
            Fill(Kante, Mix(k, w, 0.68), Mix(k, w, 0.24), Mix(k, w, 0.07), Mix(k, w, 0.44));
            Fill(Druck, Mix(k, b, 0.62), Mix(k, b, 0.32));
            Tief.Color = Mix(g, b, 0.62);
            Licht.Color = Color.FromArgb(34, 255, 255, 255);
        }
    }

    static Rect Grow(Rect r, double by) { r.Inflate(by, by); return r; }

    public static void Platte(DrawingContext d, Rect at, double round, bool breit = false)
    {
        for (int i = 0; i < 3; i++) d.DrawRoundedRectangle(shade[i], null, Grow(new Rect(at.X, at.Y + 3 - i * 0.5, at.Width, at.Height), 3 - i * 1.5), round + 3, round + 3);
        d.DrawRoundedRectangle(Fläche, breit ? thick : edge, at, round, round);
        d.DrawLine(gleam, new Point(at.X + round, at.Y + 2.2), new Point(at.Right - round, at.Y + 2.2));
    }

    public static void Reiter(DrawingContext d, Rect at, double round)
    {
        d.DrawRoundedRectangle(Druck, null, at, round, round);
        d.DrawLine(low, new Point(at.X + round, at.Y + 1), new Point(at.Right - round, at.Y + 1));
        d.DrawLine(gleam, new Point(at.X + round, at.Bottom - 0.5), new Point(at.Right - round, at.Bottom - 0.5));
    }

    public static void Taste(DrawingContext d, Rect at, double round)
    {
        d.DrawRoundedRectangle(shade[2], null, new Rect(at.X, at.Y + 1.5, at.Width, at.Height), round, round);
        d.DrawRoundedRectangle(Fläche, thin, at, round, round);
    }

    public static void Griff(DrawingContext d, Rect at, double round, bool quer)
    {
        d.DrawRoundedRectangle(shade[2], null, new Rect(at.X, at.Y + 1.5, at.Width, at.Height), round, round);
        d.DrawRoundedRectangle(Metall, thin, at, round, round);
        double x = at.X + at.Width / 2, y = at.Y + at.Height / 2, far = (quer ? at.Width : at.Height) * 0.24;
        d.DrawLine(low, quer ? new Point(x - far, y) : new Point(x, y - far), quer ? new Point(x + far, y) : new Point(x, y + far));
    }

    public static void Skala(DrawingContext d, double from, double to, double y, double at, double high)
    {
        int n = (int)((to - from) / 6);
        for (int i = 0; i <= n; i++)
        {
            double x = from + (to - from) * i / n;
            d.DrawRectangle(x <= at ? Ton.Akzent : Ton.Bahn, null, new Rect(x - 0.75, y - high / 2, 1.5, high));
        }
    }

    public static void Mulde(DrawingContext d, Rect at, double round)
    {
        d.DrawRoundedRectangle(null, gleam, new Rect(at.X, at.Y + 1, at.Width, at.Height), round, round);
        d.DrawRoundedRectangle(Tief, null, at, round, round);
    }

    public static void Knopf(DrawingContext d, Point at, double r)
    {
        for (int i = 0; i < 3; i++) d.DrawEllipse(shade[i], null, new Point(at.X, at.Y + r * 0.13 + 1), r + 4 - i * 1.6, r + 4 - i * 1.6);
        d.DrawEllipse(Metall, r > 40 ? thick : edge, at, r, r);
    }
}
