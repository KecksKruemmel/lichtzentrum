using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

static class Ton
{
    public static readonly SolidColorBrush Bright = new SolidColorBrush(), Soft = new SolidColorBrush(), Dim = new SolidColorBrush(), Grund = new SolidColorBrush(), Karte = new SolidColorBrush(), Leiste = new SolidColorBrush(),
        Akzent = new SolidColorBrush(), Rand = new SolidColorBrush(), Bahn = new SolidColorBrush(), Hauch = new SolidColorBrush(), Wahl = new SolidColorBrush(), Knauf = new SolidColorBrush(), Fokus = new SolidColorBrush();
    public static readonly Pen Linie = new Pen(Rand, 1), Tastatur = new Pen(Fokus, 1.5);
    static readonly FontFamily signs = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
    static string shown = "";

    static Ton() { Set(false, "dunkel"); }

    public static string[] Find(string id) { return Themen.Alle.FirstOrDefault(t => t[0] == id) ?? Themen.Alle[0]; }
    public static Color Hex(string hex) { return (Color)ColorConverter.ConvertFromString("#" + hex); }
    public static Color Veil(Color c, double part) { return Color.FromArgb((byte)Math.Round(255 * part), c.R, c.G, c.B); }
    static Color Mix(Color a, Color b, double part) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * part), (byte)(a.G + (b.G - a.G) * part), (byte)(a.B + (b.B - a.B) * part)); }

    public static void Set(bool plain, string id)
    {
        Lettering.Plain = plain;
        string now = plain + id;
        if (now == shown) return;
        shown = now;
        if (!plain)
        {
            Bright.Color = Color.FromRgb(236, 236, 240);
            Soft.Color = Color.FromRgb(168, 168, 178);
            Dim.Color = Color.FromRgb(112, 112, 122);
            Karte.Color = Color.FromRgb(24, 24, 28);
            Rand.Color = Color.FromRgb(66, 66, 74);
            Bahn.Color = Color.FromRgb(52, 52, 60);
            Knauf.Color = Bright.Color;
            Fokus.Color = Color.FromArgb(200, 255, 200, 170);
            return;
        }
        string[] t = Find(id);
        bool dark = t[8] == "1";
        Color text = Hex(t[4]), muted = Hex(t[5]);
        Grund.Color = Hex(t[2]);
        Karte.Color = Hex(t[3]);
        Bright.Color = text;
        Soft.Color = Mix(muted, text, 0.45);
        Dim.Color = muted;
        Akzent.Color = Fokus.Color = Hex(t[6]);
        Leiste.Color = Hex(t[7]);
        Rand.Color = dark ? Color.FromArgb(20, 255, 255, 255) : Color.FromArgb(28, 0, 0, 0);
        Bahn.Color = Veil(text, 0.16);
        Hauch.Color = Veil(text, 0.05);
        Wahl.Color = Veil(text, 0.09);
        Knauf.Color = Colors.White;
    }

    public static void Sign(DrawingContext d, string sign, double x, double y, double size, Brush brush)
    {
        var t = new FormattedText(sign, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(signs, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, brush, 1.0);
        d.DrawText(t, new Point(x - t.Width / 2, y - t.Height / 2));
    }

    public static void Switch(DrawingContext d, double x, double y, double on, double zoom = 1)
    {
        var at = new Rect(x, y - 10 * zoom, 36 * zoom, 20 * zoom);
        d.DrawRoundedRectangle(Bahn, null, at, 10 * zoom, 10 * zoom);
        d.PushOpacity(Math.Max(0, Math.Min(1, on)));
        d.DrawRoundedRectangle(Akzent, null, at, 10 * zoom, 10 * zoom);
        d.Pop();
        d.DrawEllipse(Knauf, null, new Point(x + (10 + 16 * on) * zoom, y), 7 * zoom, 7 * zoom);
    }

    static ControlTemplate box;

    public static TextBox Box(TextBox b)
    {
        if (box == null) box = (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TextBox'><Border CornerRadius='6' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1'><ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' VerticalAlignment='Center'/></Border></ControlTemplate>");
        b.Template = box;
        b.FocusVisualStyle = null;
        b.Background = Leiste;
        b.Foreground = b.CaretBrush = Bright;
        b.BorderBrush = Rand;
        b.SelectionBrush = Akzent;
        b.IsKeyboardFocusedChanged += (s, e) => b.BorderBrush = b.IsKeyboardFocused ? Akzent : Rand;
        return b;
    }

    static readonly Dictionary<string, string> known = new Dictionary<string, string> { { "BEAMNG", "BeamNG" }, { "DAYZ", "DayZ" } };

    public static string Game(string name)
    {
        if (known.ContainsKey(name)) return known[name];
        return string.Join(" ", name.Split(' ').Select(w => w.Any(char.IsDigit) || w.All(c => "IVX".IndexOf(c) >= 0) || !w.Any(c => "AEIOUYÄÖÜ".IndexOf(c) >= 0) || w == "GTA" || w == "FIFA" || w == "PUBG" ? w : w.Substring(0, 1) + w.Substring(1).ToLowerInvariant()));
    }
}

sealed class Karte : FrameworkElement
{
    public Brush Fill = Ton.Karte;
    public double Round = 10, Row;
    public bool Line = true;

    public static Karte Place(Canvas on, double x, double y, double w, double h, double round, double row = 0, Brush fill = null, bool line = true)
    {
        var s = new Karte { Width = w, Height = h, Round = round, Row = row, Fill = fill ?? Ton.Karte, Line = line, IsHitTestVisible = false };
        Canvas.SetLeft(s, x);
        Canvas.SetTop(s, y);
        on.Children.Add(s);
        return s;
    }

    protected override void OnRender(DrawingContext d)
    {
        d.DrawRoundedRectangle(Fill, Line ? Ton.Linie : null, new Rect(0.5, 0.5, ActualWidth - 1, ActualHeight - 1), Round, Round);
        if (Row > 0) for (double y = Row; y < ActualHeight - 2; y += Row) d.DrawRectangle(Ton.Rand, null, new Rect(12, y, ActualWidth - 24, 1));
    }
}
