using System;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

static class Panel
{
    public static readonly string[] EffectTips = { "Eine ruhige Farbe", "Farbe 1 geht in Farbe 2 über", "Glimmt wie ein Kaminfeuer", "Wird langsam heller und dunkler", "Beide Farben wandern", "Ein heller Kopf mit Schweif zieht durch", "Folgt der Lautstärke", "Farben vom Cover auf dem Plattenspieler", "Nordlicht aus beiden Farben", "Alle Farben, die Sättigung bestimmt wie kräftig", "Einzelne Lampen funkeln auf", "Tropfen ziehen Ringe", "Bass bis Höhen, die Tastatur wird zum Equalizer", "Folgt den Farben auf dem Bildschirm", "Farbfelder fließen ineinander", "Zähe Blasen steigen auf", "Zeichen fallen herab", "Raketen platzen in allen Farben", "Schlägt wie ein Herz", "Ein Lichtpunkt sucht hin und her", "Wellen mit heller Gischt", "Dreht sich um die Mitte", "Nur der Bass, kräftig", "Grafikkarte kalt ist blau, heiß ist rot", "Jeder Anschlag schickt einen Ring los", "Getippte Tasten glühen nach", "Deine eigenen Tastenfarben",
        "Jeder Schlag der Musik bringt eine neue Farbe", "Der Bass läuft von der Mitte nach außen", "Jede Tonhöhe hat ihre Farbe", "Der Bass drückt einen Kreis nach außen", "Bunte Felder wechseln im Takt", "Hohe Töne sprühen Funken", "Equalizer, von der Mitte aus gespiegelt", "Zwei Scheinwerfer schwenken, Bass und Gesang machen sie hell", "Flocken fallen langsam", "Dunkle Wolken, ab und zu ein Blitz", "Flackert sanft wie eine Kerze", "Alles in einer Farbe, die langsam wandert", "Breite Streifen ziehen durch", "Sonnenaufgang und Untergang", "Beide Farben ziehen träge vorbei", "Echte Flammen in Orange und Gelb", "Blaulicht links und rechts im Wechsel", "Leuchtreklame, ein Stück flackert manchmal", "Bunte Lämpchen gehen sanft an und aus", "Langsamer Sternennebel mit Funkeln", "Fast still, für nebenbei" };
    public static readonly string[] effectNames = { "Fest", "Verlauf", "Glut", "Atmen", "Welle", "Komet", "Pegel", "Cover", "Aurora", "Bunt", "Sterne", "Regen", "Spektrum", "Bild" };
    static readonly string[] foreign = { "takt", "tonleiter", "disco", "farbrad", "sonne", "kamin", "polizei", "lichterkette" };
    public static readonly string[] sceneNames = { "Alltag", "Fokus", "Film", "Zocken", "Party", "Nacht" };

    public static void Choose(State s, string hex, bool second)
    {
        if (second) s.PickSecond(hex); else s.Pick(hex);
        Reveal(s, second);
    }

    public static void Reveal(State s, bool second)
    {
        if (s.Effect == "cover" || s.Effect == "bild" || s.Effect == "bunt" || s.Effect == "feuerwerk" || s.Effect == "temperatur" || foreign.Contains(s.Effect)) s.Effect = "fest";
        if (second && s.Effect == "fest") s.Effect = "verlauf";
    }

    public static Color Screen(Rgb c) { return Color.FromRgb(Rgb.Byte(Rgb.Screen(c.R)), Rgb.Byte(Rgb.Screen(c.G)), Rgb.Byte(Rgb.Screen(c.B))); }

    public static Rgb Lift(Rgb c) { return c.Max > 0 ? c * (Math.Sqrt(c.Max) / c.Max) : c; }

    public static Rgb Mean(Channel channel)
    {
        var colors = channel.Colors;
        var sum = new Rgb();
        foreach (var c in colors) sum += c;
        return sum * (1.0 / colors.Length);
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
