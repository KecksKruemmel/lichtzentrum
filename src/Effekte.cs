using System;
using System.Linq;

sealed class Scene
{
    public Rgb Shown, Partner;
    public double Phase, Now, Bright = 1, Saturation = 1, Loud, Heat = 0.4;
    public bool Playing;
    public Func<double, double> Tone = at => 0;
    public Func<double, double, Rgb> Picture = (x, y) => new Rgb();
    public Func<int, Rgb?> Painted = lamp => null;
    public Stroke[] Strokes = new Stroke[0];
    public int Beats;
    public double BeatAge = 9;
    public Func<double, double> Past = age => 0;
    public readonly Play Play = new Play();
}

sealed class Play
{
    public const double CueTime = 2.6;
    public double Health = 1, Fill = 1, Extra, Light = 1, Gain = 1, Flash, Burn, Hurt, Kill, Head, Rise, Bomb, Punch, CueAge = 9;
    public double Fog, Lava, Frost, Poison, Wither, Blow = 1, Fall;
    public double Calm, Slip, Stall, Landing, Fire, Heal, Spawn, Assist, Star, Portal, Boom;
    public Game Now = new Game();
    public string Kind { get { return Now.Kind; } }

    public bool Ease(Game g, double step)
    {
        bool moving = false;
        double burn = g.Alive ? g.Burn : 0;
        Burn = g.Kind == "auto" || g.Kind == "flug" || burn > Burn ? burn : Math.Max(burn, Burn - step / 1.6);
        moving |= Burn > burn;
        moving |= Near(ref Fog, g.Smoke ? 1 : 0, step) | Near(ref Lava, g.Lava ? 1 : 0, step) | Near(ref Frost, g.Frost, step) | Near(ref Poison, g.Poison ? 1 : 0, step) | Near(ref Wither, g.Wither ? 1 : 0, step);
        moving |= Near(ref Calm, g.Freeze && g.Alive ? 1 : 0, step) | Near(ref Slip, g.Slip ? 1 : 0, step) | Near(ref Stall, g.Stall ? 1 : 0, step) | Near(ref Landing, g.Landing ? 1 : 0, step);
        return moving;
    }

    static bool Near(ref double v, double goal, double step)
    {
        if (v == goal) return false;
        v = Math.Abs(goal - v) < 0.01 ? goal : v + (goal - v) * (1 - Math.Exp(-step * 5));
        return true;
    }
}

struct Stroke { public double X, Y, At; }

static class Fx
{
    public static readonly string[] Still = { "fest", "verlauf", "eigen" };
    public static readonly string[] Typing = { "tippen", "spur" };
    public static readonly string[] Hearing = { "spektrum", "bass", "takt", "echo", "tonleiter", "bassring", "disco", "funken", "doppel", "konzert" };
    const double Round = 2 * Math.PI;

    public static Rgb Lamp(string effect, Scene s, Tune tune, double x, double y, bool single, int channel, int index)
    {
        if (tune.Back) x = 1 - x;
        if (!single && tune.Size != 1) x = channel == 0 ? x * Math.Max(1, Math.Round(1 / tune.Size)) % 1.0000001 : 0.5 + (x - 0.5) / tune.Size;
        if (channel == 3 && !single) y = 0.5 + (y - 0.5) / tune.Size;
        Rgb c = Raw(effect, s, x, y, single, channel, index);
        if (tune.Floor <= 0) return c;
        return c + s.Shown * Math.Max(0, tune.Floor - c.Max);
    }

    static Rgb Raw(string effect, Scene s, double x, double y, bool single, int channel, int index)
    {
        Rgb shown = s.Shown, partner = s.Partner;
        double phase = s.Phase;
        bool keys = channel == 3;
        switch (effect)
        {
            case "glut":
                double heat = 0.6 * Noise(x * 7 + channel * 31, phase * 0.9 + y * 2) + 0.4 * Noise(x * 17 + channel * 57, phase * 3.1 + y * 3);
                heat = 0.16 + 0.9 * heat * heat * (3 - 2 * heat);
                return new Rgb(shown.R * heat, shown.G * Math.Pow(heat, 1.35), shown.B * Math.Pow(heat, 1.7));
            case "atmen":
                double breath = 0.5 - 0.5 * Math.Cos(phase * 1.2);
                return shown * (0.05 + 0.95 * breath * breath);
            case "welle":
                return Rgb.Mix(shown, partner, 0.5 - 0.5 * Math.Cos(2 * Math.PI * (x * 0.8 + y * 0.15 + channel * 0.2 - phase * 0.16)));
            case "pegel":
                double way = channel == 3 ? Math.Abs(x - 0.5) * 2 : x;
                double lit = single ? s.Loud : Math.Max(0, Math.Min(1, (s.Loud * 1.12 - way) / 0.12));
                return Rgb.Mix(shown, partner, single ? s.Loud : way) * (0.03 + 0.97 * lit);
            case "verlauf":
                return Rgb.Mix(shown, partner, single ? Math.Min(1, channel - 1) : channel == 3 ? x : 0.5 - 0.5 * Math.Cos(2 * Math.PI * x));
            case "komet":
                double head = phase * 0.42 + channel * 0.3, place = single ? 0 : channel == 3 ? x * 0.72 + y * 0.12 : x;
                double tail = head - place + y * (channel == 0 ? 0.5 : 0);
                tail -= Math.Floor(tail);
                double shine = Math.Exp(-tail * 5.5) + Math.Exp(-(1 - tail) * 60);
                return partner * 0.06 + Rgb.Mix(partner, shown, Math.Exp(-tail * 7)) * (0.94 * Math.Min(1, shine));
            case "aurora":
                double drift = Noise(x * 2.2 + channel * 9, phase * 0.22), veil = Noise(x * 5 + phase * 0.35 + channel * 17, y * 1.4 + phase * 0.5);
                veil = veil * veil * (3 - 2 * veil);
                return Rgb.Mix(shown, partner, drift * drift * (3 - 2 * drift)) * (0.10 + 0.90 * veil);
            case "bunt":
                double hue = (x * 0.8 + y * 0.12 + channel * 0.2 - phase * 0.12) * 360;
                if (channel == 0) hue = (x - phase * 0.12 + y * 0.25) * 360;
                return State.FromHsv((hue % 360 + 360) % 360, Math.Max(0.35, s.Saturation), 1) * s.Bright;
            case "sterne":
                int seed = (int)(x * 997) + (int)(y * 89) * 1009 + channel * 7919;
                double beat = phase * 0.55 + Hash(seed, 1) * 8, part = beat - Math.Floor(beat);
                bool star = Hash(seed, (int)Math.Floor(beat)) > (single ? 0.4 : 0.72);
                double spark = star ? Math.Pow(Math.Sin(Math.PI * Math.Pow(part, 0.6)), 3) : 0;
                return Rgb.Mix(partner * 0.07, shown, spark);
            case "regen":
                double wet = 0;
                for (int d = 0; d < 4; d++)
                {
                    double t = phase * 0.55 + d / 4.0 + channel * 0.37, age = t - Math.Floor(t);
                    int drop = (int)Math.Floor(t) * 4 + d + channel * 5003;
                    double dx = Math.Abs(x - Hash(drop, 11));
                    if (channel == 0) dx = Math.Min(dx, 1 - dx) * 1.6;
                    double far = single ? age : Math.Sqrt(dx * dx * 5.8 + (channel == 3 ? Math.Pow(y - Hash(drop, 23), 2) : 0));
                    double ring = (far - age * 1.5) / 0.16;
                    wet += single ? (d == 0 ? Math.Pow(1 - age, 3) : 0) : (1 - age) * Math.Exp(-ring * ring);
                }
                return Rgb.Mix(partner * 0.10, shown, Math.Min(1, wet));
            case "spektrum":
                if (single) return Rgb.Mix(shown, partner, channel == 1 ? 0 : 1) * (0.03 + 0.97 * s.Tone(channel == 1 ? 0.04 : 0.6));
                if (channel != 3) return Rgb.Mix(shown, partner, Math.Abs(x - 0.5) * 2) * (0.03 + 0.97 * s.Tone(Math.Abs(x - 0.5) * 2));
                double bar = s.Tone(x) * 1.15 - (1 - y);
                return Rgb.Mix(shown, partner, 1 - y) * (0.03 + 0.97 * Math.Max(0, Math.Min(1, bar / 0.15)));
            case "bild":
                return s.Picture(channel == 3 ? x : channel == 0 ? 0.72 + 0.28 * x : channel == 1 ? 0.12 : 0.5, channel == 3 ? 0.5 + 0.5 * y : channel == 0 ? 0.2 + 0.6 * y : channel == 1 ? 0.5 : 0.1) * s.Bright;
            case "cover":
                return s.Playing ? Rgb.Mix(shown, partner, 0.5 - 0.5 * Math.Cos(2 * Math.PI * (x * 0.5 + channel * 0.25 - phase * 0.05))) : shown;
            case "plasma":
                double field = Math.Sin(Round * x + phase * 0.9) + Math.Sin(y * 4 - phase * 1.3 + channel) + Math.Sin(Round * x + y * 5 + phase * 0.6);
                return Rgb.Mix(shown, partner, 0.5 + 0.5 * Math.Sin(field * 1.8));
            case "lava":
                double blob = Noise(x * 3 + channel * 13, y * 1.6 - phase * 0.35) * 0.7 + Noise(x * 6 + 40, y * 3 - phase * 0.6 + channel) * 0.3;
                return Rgb.Mix(partner * 0.12, shown, Soft((blob - 0.42) / 0.2));
            case "matrix":
                double lane = Math.Floor(x * (keys ? 22 : 6)), runs = phase * (0.35 + 0.4 * Hash((int)lane, 3)) + Hash((int)lane, 7) * 9;
                double wake = (runs - Math.Floor(runs)) * 1.8 - (keys ? y : single ? 0.3 : x);
                if (wake < 0) return shown * 0.02;
                double trail = Math.Exp(-wake * 4);
                return shown * (0.02 + 0.9 * trail) + new Rgb(1, 1, 1) * (0.1 * Math.Exp(-wake * 40));
            case "feuerwerk":
                var burst = new Rgb();
                for (int d = 0; d < 3; d++)
                {
                    double t = phase * 0.45 + d / 3.0 + channel * 0.29, age = t - Math.Floor(t);
                    int shot = (int)Math.Floor(t) * 3 + d + channel * 4001;
                    double dx = Math.Abs(x - 0.1 - 0.8 * Hash(shot, 5));
                    if (channel == 0) dx = Math.Min(dx, 1 - dx);
                    double away = single ? 0 : Math.Sqrt(dx * dx * 5.8 + (keys ? Math.Pow(y - 0.2 - 0.6 * Hash(shot, 9), 2) : 0)), edge = (away - Math.Sqrt(age) * 0.95) / 0.13;
                    double glow = (1 - age) * (1 - age) * (single ? (d == 0 ? 1 : 0) : Math.Exp(-edge * edge) + 0.6 * Math.Exp(-away * 9) * Math.Exp(-age * 9));
                    burst += State.FromHsv(Hash(shot, 13) * 360, 0.85, 1) * glow;
                }
                return Cap(burst) * s.Bright;
            case "herz":
                double heart = phase * 0.9 - Math.Floor(phase * 0.9);
                double beatNow = Bump(heart, 0.12, 0.06) + 0.7 * Bump(heart, 0.36, 0.08);
                return Rgb.Mix(partner * 0.06, shown, Math.Min(1, beatNow));
            case "scanner":
                double sweep = phase * 0.45 - Math.Floor(phase * 0.45), eye = 1 - Math.Abs(sweep * 2 - 1);
                return Rgb.Mix(partner * 0.06, shown, single ? Bump(eye, channel - 1.0, 0.3) : Math.Exp(-Math.Abs(x - eye) * 11));
            case "ozean":
                double swell = 0.5 + 0.5 * Math.Sin(Round * x + y * 2 - phase * 0.8 + channel), foam = Noise(x * 9 + phase * 0.7, y * 4 + channel * 5);
                return Rgb.Mix(partner * 0.35, shown, 0.75 * swell * swell + 0.25 * foam) + new Rgb(1, 1, 1) * (0.12 * Math.Pow(foam * swell, 4));
            case "strudel":
                double around = keys && !single ? Math.Atan2((y - 0.5) * 0.42, x - 0.5) * 2 + Math.Sqrt(Math.Pow((y - 0.5) * 0.42, 2) + Math.Pow(x - 0.5, 2)) * 9 : Round * x + channel;
                return Rgb.Mix(shown, partner, 0.5 + 0.5 * Math.Sin(around - phase * 1.8));
            case "bass":
                double thump = s.Tone(0.05);
                return Rgb.Mix(partner, shown, thump) * (0.05 + 0.95 * thump * thump);
            case "temperatur":
                return State.FromHsv(220 * (1 - Math.Max(0, Math.Min(1, s.Heat))), 0.9, 1) * s.Bright;
            case "eigen":
                Rgb? own = keys ? s.Painted(index) : null;
                return own.HasValue ? own.Value * s.Bright : shown;
            case "tippen":
                double wave = 0;
                foreach (var k in s.Strokes)
                {
                    double age = s.Now - k.At;
                    if (age < 0 || age > 1.6) continue;
                    double far = Math.Sqrt(Math.Pow((x - k.X) * 2.4, 2) + Math.Pow(y - k.Y, 2)), ring = (far - age * 1.9) / 0.17;
                    wave += keys && !single ? Math.Exp(-ring * ring) * (1 - age / 1.6) + Math.Exp(-far * far * 90 - age * 5) : Math.Exp(-age * 6);
                }
                return Rgb.Mix(partner * 0.10, shown, Math.Min(1, wave));
            case "spur":
                double warm = 0;
                foreach (var k in s.Strokes)
                {
                    double age = s.Now - k.At;
                    if (age < 0 || age > 3) continue;
                    double far = Math.Pow((x - k.X) * 2.4, 2) + Math.Pow(y - k.Y, 2);
                    warm = Math.Max(warm, (1 - age / 3) * (keys && !single ? Math.Exp(-far * 130) : 0.6));
                }
                return Rgb.Mix(partner * 0.08, shown, warm * warm * (3 - 2 * warm));
            case "takt":
                return State.FromHsv(s.Beats * 137.5 % 360, Math.Max(0.5, s.Saturation), 1) * (s.Bright * (0.25 + 0.75 * Math.Exp(-s.BeatAge * 2.5)));
            case "echo":
                double heard = s.Past(single ? 0 : Math.Abs(x - 0.5) * 1.8);
                return Rgb.Mix(partner, shown, heard) * (0.04 + 0.96 * heard);
            case "tonleiter":
                double note = single ? channel == 1 ? 0.1 : 0.7 : keys ? x : Math.Abs(x - 0.5) * 2;
                return State.FromHsv(note * 300, 0.9, 1) * (s.Bright * (0.04 + 0.96 * s.Tone(note)));
            case "bassring":
                double reach = Reach(x, y, keys, single);
                return Rgb.Mix(shown, partner, reach) * (0.04 + 0.96 * Soft((s.Tone(0.05) * 1.2 - reach) / 0.2));
            case "disco":
                int tile = (int)(x * (keys ? 6 : 5)) + (int)(y * 2.99) * 17 + channel * 31;
                return State.FromHsv(Hash(tile, s.Beats) * 360, 0.85, 1) * (s.Bright * (Hash(tile + 500, s.Beats) > 0.35 ? 0.2 + 0.8 * Math.Exp(-s.BeatAge * 2) : 0.06));
            case "funken":
                int dot = (int)(x * 997) + (int)(y * 89) * 1009 + channel * 7919;
                double jump = phase * 1.6 + Hash(dot, 1) * 8, flown = jump - Math.Floor(jump);
                double chip = Hash(dot, (int)Math.Floor(jump)) > 1 - 0.7 * s.Tone(0.75) ? Math.Pow(Math.Sin(Math.PI * flown), 2) : 0;
                return Rgb.Mix(partner * (0.06 + 0.3 * s.Tone(0.05)), shown, chip);
            case "doppel":
                double side = Math.Abs(x - 0.5) * 2;
                if (single) return Rgb.Mix(shown, partner, channel - 1) * (0.03 + 0.97 * s.Tone(channel == 1 ? 0.1 : 0.5));
                double loudness = s.Tone(keys ? side : 1 - side);
                return Rgb.Mix(shown, partner, side) * (0.03 + 0.97 * (keys ? Soft((loudness * 0.7 - Math.Abs(y - 0.5)) / 0.15) : loudness));
            case "konzert":
                double low = 0.2 + 0.8 * s.Tone(0.05), mid = 0.2 + 0.8 * s.Tone(0.45), swing = 0.45 * Math.Sin(phase * 0.8);
                if (single) return channel == 1 ? shown * low : partner * mid;
                return Cap(partner * 0.04 + shown * (low * Bump(x, 0.5 + swing, 0.14)) + partner * (mid * Bump(x, 0.5 - swing, 0.14)));
            case "schnee":
                double flakes = 0;
                for (int d = 0; d < 2; d++)
                {
                    int row = (int)(keys ? x * 19 : y * 7) + d * 211 + channel * 97;
                    double fall = phase * (0.16 + 0.12 * Hash(row, 3)) + Hash(row, 7) * 9;
                    flakes += Bump((fall - Math.Floor(fall)) * 1.4 - 0.2, keys ? y : x, keys ? 0.13 : 0.05) * (Hash(row, (int)Math.Floor(fall)) > 0.35 ? 1 : 0);
                }
                return Rgb.Mix(partner * 0.12, shown, Math.Min(1, flakes));
            case "gewitter":
                double slow = phase * 0.22, clap = slow - Math.Floor(slow), cloud = Noise(x * 3 + phase * 0.2 + channel * 7, y + phase * 0.1);
                double bolt = Hash((int)Math.Floor(slow), 5) > 0.35 ? Math.Exp(-clap * 22) + 0.6 * Bump(clap, 0.16, 0.03) : 0;
                bolt *= single ? 1 : 0.35 + 0.65 * Bump(x, Hash((int)Math.Floor(slow), 9), 0.3);
                return Rgb.Mix(partner * (0.05 + 0.16 * cloud), Rgb.Mix(shown, new Rgb(1, 1, 1) * s.Bright, 0.5), bolt);
            case "kerze":
                double flame = 0.62 + 0.38 * Noise(phase * 1.7 + channel * 11, x * 1.5) - 0.18 * Math.Pow(Noise(phase * 5 + 90, channel * 3), 3);
                return new Rgb(shown.R * flame, shown.G * Math.Pow(flame, 1.3), shown.B * Math.Pow(flame, 1.6));
            case "farbrad":
                return State.FromHsv(phase * 18 % 360, Math.Max(0.35, s.Saturation), 1) * s.Bright;
            case "streifen":
                double band = x * 3 + (keys ? y * 0.5 : 0) - phase * 0.3 + channel * 0.5;
                return Rgb.Mix(shown, partner, Soft((Math.Abs(band - Math.Floor(band) - 0.5) - 0.25) / 0.12 + 0.5));
            case "sonne":
                double sun = Soft(0.5 - 0.5 * Math.Cos(phase * 0.12) + (keys ? (y - 0.5) * 0.35 : 0));
                return Rgb.Mix(Rgb.Mix(new Rgb(0.09, 0.012, 0.05), new Rgb(1, 0.2, 0.03), sun * 2), new Rgb(1, 0.6, 0.3), sun * 2 - 1) * s.Bright;
            case "wolken":
                double haze = Noise(x * 2.4 + phase * 0.18 + channel * 23, y * 1.2), lift = Noise(x * 4 - phase * 0.12, y * 2 + channel * 5 + 60);
                return Rgb.Mix(shown, partner, Soft((haze - 0.25) * 2)) * (0.4 + 0.6 * lift);
            case "kamin":
                return Flames(x, y, phase, 0.85, keys, single, channel) * s.Bright;
            case "polizei":
                double siren = phase * 0.7 - Math.Floor(phase * 0.7), half = (single ? channel == 1 : x < 0.5) ? siren : (siren + 0.5) % 1;
                return new Rgb(0.01, 0.06, 1) * (s.Bright * (0.05 + 0.95 * Math.Min(1, Bump(half, 0.14, 0.07) + Bump(half, 0.36, 0.07))));
            case "neon":
                int tube = (int)(x * 2.99) + channel * 41;
                double hum = phase * 0.5 + Hash(tube, 2) * 5, moment = hum - Math.Floor(hum);
                double weak = Hash(tube, (int)Math.Floor(hum)) > 0.7 && moment < 0.4 ? 0.25 + 0.75 * Noise(moment * 14, tube) : 1;
                return Rgb.Mix(shown, partner, (int)(x * 2.99) == 1 ? 1 : 0) * weak;
            case "lichterkette":
                int bulb = (int)(x * (keys ? 12 : 16)) + (int)(y * 3.99) * 5 + channel * 3;
                double shineOn = 0.5 + 0.5 * Math.Sin(phase * 1.1 + bulb * 2.4);
                return new[] { red, gold, green, blue }[bulb & 3] * (s.Bright * (0.12 + 0.88 * shineOn * shineOn));
            case "galaxie":
                double arm = 0.5 + 0.5 * Math.Sin(Round * x * (channel == 0 ? 1 : 0.8) + y * 3 - phase * 0.35 + 2 * Noise(x * 3 + channel * 9, y * 2 + phase * 0.1));
                int spot = (int)(x * 997) + (int)(y * 89) * 1009 + channel * 7919;
                double wink = phase * 0.3 + Hash(spot, 1) * 6, glint = Hash(spot, (int)Math.Floor(wink)) > 0.82 ? Math.Pow(Math.Sin(Math.PI * (wink - Math.Floor(wink))), 4) : 0;
                return Cap(Rgb.Mix(partner * 0.12, shown * 0.6, arm * arm) + new Rgb(1, 1, 1) * (0.7 * glint * s.Bright));
            case "schimmer":
                return Rgb.Mix(shown, partner, 0.22 * Noise(x * 2 + channel * 11, phase * 0.15 + y)) * (0.86 + 0.14 * Noise(x * 1.5 - phase * 0.1, channel * 5 + y));
            case "spiel":
                return Match(s, x, y, single, channel);
            default:
                return shown;
        }
    }

    static double Reach(double x, double y, bool keys, bool single) { return single ? 0 : keys ? Math.Sqrt(Math.Pow((x - 0.5) * 2, 2) + Math.Pow((y - 0.5) * 0.8, 2)) : Math.Abs(x - 0.5) * 2; }

    static readonly Rgb red = new Rgb(1, 0.02, 0.01), orange = new Rgb(1, 0.3, 0.02), gold = new Rgb(1, 0.6, 0.08), green = new Rgb(0.15, 1, 0.3), blue = new Rgb(0.08, 0.45, 1), white = new Rgb(1, 1, 1);

    public static bool Stirs(Game g)
    {
        switch (g.Kind)
        {
            case "schuetze": return g.Alive && (g.Burn > 0 || g.Reload || g.Smoke || g.Freeze || g.Hand == "bombe" || g.Health <= Weak);
            case "panzer": return g.Alive && g.Health <= Weak;
            case "flug": return g.Burn > 0 || g.Hot || g.Reload || g.Landing || g.Stall;
            case "auto": return g.Hot || g.Shift || g.Slip || g.Fill > Rush;
            case "block": return g.Alive && (g.Burn > 0 || g.Lava || g.Frost > 0 || g.Poison || g.Wither || g.Wet || g.Fill < Hungry || g.Health <= 0.3);
            default: return false;
        }
    }

    const double Weak = 0.2;
    const double Rush = 0.73, Hungry = 0.15;

    static Rgb Wave(Rgb c, Rgb color, double left, double reach) { return left <= 0 ? c : Rgb.Mix(c, color, Soft(left * 1.6) * Soft(((1 - left) * 4 - reach) / 0.35 + 1)); }

    static double Gauge(double value, double x) { return 0.25 + 0.75 * Soft((value * 1.08 - x) / 0.08); }
    static double Throb(double now) { return 0.5 - 0.5 * Math.Cos(now * 7.5); }

    static Rgb Match(Scene s, double x, double y, bool single, int channel)
    {
        var p = s.Play;
        bool keys = channel == 3;
        Rgb own = s.Bright > 0 ? s.Shown * (1 / s.Bright) : s.Shown, other = s.Bright > 0 ? s.Partner * (1 / s.Bright) : s.Partner, c;
        switch (p.Kind)
        {
            case "auto": c = Car(p, s.Now, x, y, single, channel); break;
            case "flug": c = Plane(p, s.Now, x, y, single, channel); break;
            case "block": c = Blocks(p, s.Now, x, y, single, channel); break;
            case "bild":
                c = single ? (s.Picture(channel == 1 ? 0.2 : 0.8, 0.35) + s.Picture(channel == 1 ? 0.2 : 0.8, 0.65)) * 0.5 : s.Picture(keys ? x : Math.Abs(x * 2 - 1), keys ? 0.35 + y * 0.6 : 0.4);
                c = Cap(c * (p.Gain * (0.8 + 1.2 * p.Punch)) + own * (0.1 + 0.3 * p.Punch));
                break;
            default: c = Fight(p, own, other, s.Now, x, y, single, channel); break;
        }
        double reach = Reach(x, y, keys, single);
        c = Rgb.Mix(c, red, Math.Max(p.Bomb * 0.95, Soft(p.Hurt * 1.6) * p.Blow));
        if (p.Hurt > 0) c = Rgb.Mix(c, p.Kind == "auto" ? Rgb.Mix(orange, white, Noise(x * 23, y * 5 + s.Now * 9)) : new Rgb(1, 0.45, 0.35), 0.8 * p.Blow * p.Hurt * Bump(reach, (1 - p.Hurt) * 2.2, 0.3));
        double kill = Math.Max(p.Kill, p.Head);
        if (kill > 0)
        {
            Rgb win = p.Now.Kills >= 5 ? State.FromHsv((x * 300 + channel * 70 + s.Now * 160) % 360, 0.9, 1) : p.Head > 0 ? Rgb.Mix(gold, white, Math.Pow(Noise(x * 19 + channel * 7, y * 6 + s.Now * 5), 3)) : green;
            c = Wave(c, win, kill, reach);
        }
        c = Wave(c, new Rgb(0.05, 0.8, 1), p.Assist, reach);
        c = Wave(c, own, p.Spawn, reach);
        if (p.Star > 0) c = Wave(c, Rgb.Mix(gold * 0.5, white, Math.Pow(Noise(x * 21 + channel * 7, y * 7 + s.Now * 4), 4)), p.Star, reach);
        if (p.Heal > 0) c = Rgb.Mix(c, Rgb.Mix(new Rgb(0.1, 1, 0.35), white, Math.Pow(Noise(x * 15 + channel * 9, y * 5 + s.Now * 3), 3)), 0.75 * Soft(p.Heal * 1.6) * Soft(((1 - p.Heal) * 3 - (keys ? 1 - y : reach)) / 0.4 + 1));
        if (p.Portal > 0) c = Rgb.Mix(c, Rgb.Mix(new Rgb(0.2, 0.01, 0.5), new Rgb(0.75, 0.2, 1), Noise(x * 6 + s.Now * 1.5 + channel * 5, y * 4 - s.Now * 2)), Soft(p.Portal * 2) * Soft((reach - 1 + (1 - p.Portal) * 5) / 0.4));
        if (p.Boom > 0) c = Rgb.Mix(c, Rgb.Mix(blue, white, Bump(reach, (1 - p.Boom) * 1.6, 0.22)), single ? Soft(p.Boom) : p.Boom * Soft(((1 - p.Boom) * 1.6 + 0.25 - reach) / 0.25));
        if (p.Rise > 0) c = Rgb.Mix(c, Rgb.Mix(new Rgb(0.5, 1, 0.05), gold, 0.5 * Noise(x * 9, y * 4 + s.Now * 3)), Soft(p.Rise * 1.6) * Soft(((1 - p.Rise) * 3 - (keys ? 1 - y : reach)) / 0.4 + 1));
        if (p.CueAge < Play.CueTime)
        {
            double t = p.CueAge / Play.CueTime;
            Rgb cue = p.Now.Cue == "matchsieg" ? Rgb.Mix(State.FromHsv((x * 360 + channel * 90 + s.Now * 120) % 360, 0.9, 1), gold, Noise(x * 11, y * 5 + s.Now * 3)) : p.Now.Cue == "halbzeit" ? Rgb.Mix(blue, orange, single ? channel - 1 : x) : p.Now.Cue == "sieg" ? Rgb.Mix(green, gold, Soft(Noise(x * 9 + channel * 5, y * 4 - s.Now * 2) * 2 - 0.6)) : p.Now.Cue == "explosion" ? Rgb.Mix(white, Flames(x, y, s.Now, 1 - 0.6 * t, keys, single, channel), Soft(t * 6)) : p.Now.Cue == "entschärft" ? blue : new Rgb(0.7, 0.01, 0.01);
            c = Rgb.Mix(c, cue, single ? Math.Sin(Math.PI * Math.Sqrt(t)) : Math.Max(Bump(Reach(x, y, keys, false), t * 1.5, 0.35), 0.95 * Math.Min(1, 2 * (1 - t)) * Soft((t * 1.5 - Reach(x, y, keys, false)) / 0.2)));
        }
        return Rgb.Mix(c, Rgb.Mix(new Rgb(0.6, 0.4, 1), white, Soft(p.Flash * 1.6)), p.Flash) * s.Bright;
    }

    static Rgb Fight(Play p, Rgb own, Rgb other, double now, double x, double y, bool single, int channel)
    {
        var g = p.Now;
        Rgb life = Rgb.Mix(red, own, Soft((p.Health - 0.12) / 0.6));
        Rgb team = g.Team == "CT" ? blue : g.Team == "T" ? new Rgb(1, 0.35, 0.02) : other, c;
        if (!g.Alive) return Dying(team * 0.25, p, y, single, channel);
        if (single) c = channel == 1 ? team : life;
        else if (channel == 3 && y > 0.55)
        {
            c = (g.Kind == "schuetze" ? Rgb.Mix(red, other, Soft((p.Fill - 0.15) / 0.2)) : other) * Gauge(p.Fill, x);
            if (g.Reload) c = Rgb.Mix(other * 0.2, white, Bump(x, 0.5 - 0.5 * Math.Cos(now * 5), 0.15));
            if (g.Hand != "") c = Held(g.Hand, now, x);
        }
        else c = life * Gauge(p.Health, x);
        if (g.Health <= Weak) c = Rgb.Mix(c, red, 0.7 * Throb(now));
        if (p.Calm > 0) c = Rgb.Mix(c, team * (0.3 + 0.7 * Soft(0.5 - 0.5 * Math.Cos(now * 1.6 - x * 2))), 0.8 * p.Calm);
        if (p.Fire > 0) c = Rgb.Mix(c, new Rgb(1, 0.5, 0.12), 0.6 * p.Fire * p.Fire);
        return Elements(c, p, now, x, y, single, channel);
    }

    static Rgb Held(string hand, double now, double x)
    {
        switch (hand)
        {
            case "brand": return Rgb.Mix(orange, gold, x);
            case "blend": return white;
            case "rauch": return new Rgb(0.4, 0.44, 0.5);
            case "granate": return new Rgb(0.35, 1, 0.05);
            case "zeus": return new Rgb(0.3, 0.6, 1);
            case "bombe": return red * (0.35 + 0.65 * Throb(now * 0.6));
            default: return new Rgb(0.6, 0.75, 1) * (0.45 + 0.55 * Bump(x, 0.5, 0.3));
        }
    }

    static Rgb Elements(Rgb c, Play p, double now, double x, double y, bool single, int channel)
    {
        bool keys = channel == 3;
        double place = channel == 0 ? Math.Abs(x * 2 - 1) : x, seed = channel * 31;
        if (p.Fog > 0) c = Rgb.Mix(c, new Rgb(0.5, 0.54, 0.6) * (0.2 + 0.8 * Soft(Noise(place * 3 + now * 0.5 + seed, y * 1.6 - now * 0.35))), 0.9 * p.Fog);
        if (p.Poison > 0) c = Rgb.Mix(c, Rgb.Mix(new Rgb(0.05, 0.25, 0.01), new Rgb(0.45, 1, 0.03), Soft(Noise(place * 7 + seed, y * 3 + now * 1.6) * 1.6 - 0.3)), 0.9 * p.Poison);
        if (p.Wither > 0) c = Rgb.Mix(c, Rgb.Mix(new Rgb(0.05, 0.02, 0.07), new Rgb(0.42, 0.34, 0.5), Math.Pow(Noise(place * 5 + seed, y * 2 - now * 0.9), 2) * (0.4 + 0.6 * Throb(now * 0.7))), 0.92 * p.Wither);
        if (p.Frost > 0) c = Rgb.Mix(c, Rgb.Mix(new Rgb(0.12, 0.5, 1), white, Math.Pow(Noise(place * 17 + seed, y * 7 + now * 0.8), 2)), single ? p.Frost : 0.95 * Soft((p.Frost * 1.4 - 1 + Reach(x, y, keys, false)) / 0.35));
        if (p.Burn > 0) c = Rgb.Mix(c, Flames(x, y, now, p.Burn, keys, single, channel), Soft(p.Burn * 2.2));
        if (p.Lava > 0)
        {
            double flow = Noise(place * 4 + now * 0.35 + seed, y * 2.2 + now * 0.25), crack = 1 - Math.Abs(flow * 2 - 1);
            c = Rgb.Mix(c, Rgb.Mix(new Rgb(0.75, 0.04, 0), new Rgb(1, 0.5, 0.04), Math.Pow(crack, 3)), 0.9 * p.Lava);
        }
        return c;
    }

    static Rgb Flames(double x, double y, double now, double power, bool keys, bool single, int channel)
    {
        double place = channel == 0 ? Math.Abs(x * 2 - 1) : x, seed = channel * 31, up = 1 - y, heat;
        if (keys && !single)
        {
            double tongue = 0.6 * Noise(place * 6 + seed, now * 2.2) + 0.4 * Noise(place * 13 + 50, now * 4.1), rise = Noise(place * 9 + now * 0.4, up * 2.6 - now * 4);
            heat = 0.5 + 0.75 * tongue + 0.5 * (rise - 0.5) - 0.75 * up;
        }
        else heat = 0.15 + 0.6 * Noise(place * 5 + seed, now * 3.4) + 0.4 * Noise(place * 11 + seed, now * 6.3 + 20);
        heat = Math.Max(0, Math.Min(1, heat)) * (0.25 + 0.75 * power);
        Rgb ember = new Rgb(0.32, 0.008, 0), flame = new Rgb(1, 0.13, 0), bright = new Rgb(1, 0.36, 0.02), core = new Rgb(1, 0.72, 0.2);
        return heat < 0.35 ? Rgb.Mix(ember, flame, heat / 0.35) : heat < 0.7 ? Rgb.Mix(flame, bright, (heat - 0.35) / 0.35) : Rgb.Mix(bright, core, (heat - 0.7) / 0.3);
    }

    static Rgb Dying(Rgb rest, Play p, double y, bool single, int channel)
    {
        if (p.Fall <= 0) return rest;
        double left = channel == 3 && !single ? Soft((p.Fall * 1.5 - (1 - y)) / 0.4) : Soft(p.Fall * 1.4);
        return Rgb.Mix(rest, red * 0.85, left);
    }

    static Rgb Car(Play p, double now, double x, double y, bool single, int channel)
    {
        var g = p.Now;
        double at = single ? p.Extra : x;
        Rgb turn = at < 0.6 ? Rgb.Mix(new Rgb(0.05, 0.9, 0.25), gold, at / 0.6) : Rgb.Mix(gold, red, (at - 0.6) / 0.28), c;
        Rgb pace = Rgb.Mix(blue, new Rgb(0.8, 0.12, 1), p.Fill);
        if (!g.Alive) c = blue * 0.12;
        else if (single) c = channel == 1 ? turn * (0.4 + 0.6 * p.Extra) : g.Brake ? red : g.Reverse ? white : pace * (0.4 + 0.6 * p.Fill);
        else if (channel == 3 && y > 0.55) c = pace * Gauge(p.Fill, x);
        else c = turn * Gauge(p.Extra, x);
        if (g.Brake && channel == 0) c = Rgb.Mix(c, red, 0.85);
        if (g.Shift && channel != 2) c = Rgb.Mix(c, white, 0.7 * Throb(now * 1.7));
        if (g.Parked && (single ? channel == 2 : channel == 0 || y > 0.55)) c = Rgb.Mix(c, red, 0.8);
        if (g.HighBeam && channel == 3 && y < 0.2) c = Rgb.Mix(c, new Rgb(0.6, 0.8, 1), 0.7);
        if (p.Fill > Rush && !single) c = Rgb.Mix(c, white, 0.6 * Soft((p.Fill - Rush) / 0.15) * Math.Pow(Noise(Math.Abs(x - 0.5) * 9 - now * 5, Math.Floor(y * 5) * 7), 3));
        if (p.Slip > 0) c = Rgb.Mix(c, gold, p.Slip * (0.25 + 0.6 * Noise(x * 8 + channel * 5, now * 5)));
        if (g.Hot) c = Rgb.Mix(c, red, 0.6 * Throb(now));
        bool side = !single && (g.Left && x < 0.2 || g.Right && x > 0.8);
        return side ? new Rgb(1, 0.3, 0) : c;
    }

    static Rgb Plane(Play p, double now, double x, double y, bool single, int channel)
    {
        var g = p.Now;
        Rgb sky = Rgb.Mix(new Rgb(0.2, 0.8, 1), new Rgb(0.06, 0.1, 1), p.Extra), push = Rgb.Mix(gold, orange, p.Fill);
        bool engine = single ? channel == 2 : channel == 0 || y > 0.55;
        Rgb c = !engine ? sky * (0.55 + 0.45 * (single ? 1 : 1 - y)) : p.Burn > 0 ? Flames(x, y, now, 1, channel == 3, single, channel) : push * (single ? 0.35 + 0.65 * p.Fill : Gauge(p.Fill, x));
        if (p.Fog > 0) c = c * (1 - 0.85 * p.Fog * (single ? 0.75 : Soft((Reach(x, y, channel == 3, false) - 0.15) / 0.5)));
        if (g.Reload && !engine) c = Rgb.Mix(c, gold, 0.6 * Throb(now * 0.6));
        if (p.Landing > 0) c = Rgb.Mix(c, white, p.Landing * (single ? 0.5 * Throb(now * 0.5) : 0.85 * Bump(Reach(x, y, channel == 3, false), 1.2 - 1.4 * (now * 0.8 - Math.Floor(now * 0.8)), 0.16)));
        if (p.Stall > 0) c = Rgb.Mix(c, orange, p.Stall * (0.3 + 0.7 * Noise(x * 6 + channel * 3, now * 5)) * (single ? 0.7 : Soft(Reach(x, y, channel == 3, false) * 1.3)));
        return g.Hot ? Rgb.Mix(c, red, 0.85 * Throb(now * 1.5)) : c;
    }

    static Rgb Blocks(Play p, double now, double x, double y, bool single, int channel)
    {
        var g = p.Now;
        if (!g.Alive) return Dying(red * 0.25, p, y, single, channel);
        Rgb world = g.World == "nether" ? new Rgb(1, 0.1, 0.01) : g.World == "end" ? new Rgb(0.6, 0.08, 1) : Rgb.Mix(new Rgb(0.05, 0.1, 0.45), new Rgb(0.3, 1, 0.15), p.Light);
        if (g.Wet) world = Rgb.Mix(new Rgb(0, 0.2, 1), new Rgb(0, 0.9, 1), Noise(x * 4 + now * 0.7, y * 2 - now * 0.5));
        Rgb c = world;
        if (channel == 3 && !single)
        {
            if (y < 0.3) c = red * Gauge(p.Health, x);
            else if (y > 0.72) c = g.Wet ? new Rgb(0.2, 0.8, 1) * Gauge(p.Extra, x) : new Rgb(1, 0.3, 0.03) * (Gauge(p.Fill, x) * (g.Fill < Hungry ? 0.3 + 0.7 * Throb(now * 0.5) : 1));
        }
        else if (channel == 0) c = world * Gauge(p.Health, x);
        else if (channel == 2) c = Rgb.Mix(red, world, Soft((p.Health - 0.1) / 0.5));
        if (g.Wet && p.Extra < 0.35) c = Rgb.Mix(c, new Rgb(0, 0.03, 0.35), Soft((0.35 - p.Extra) / 0.2) * (0.5 + 0.4 * Throb(now * 0.7)));
        c = Elements(c, p, now, x, y, single, channel);
        return g.Health <= 0.3 ? Rgb.Mix(c, red, 0.7 * Throb(now)) : c;
    }

    public static Scene Demo(Rgb shown, Rgb partner, double saturation, double time)
    {
        double beat = Math.Pow(0.5 + 0.5 * Math.Sin(time * 5), 3), slot = Math.Floor(time / 1.1);
        return new Scene
        {
            Shown = shown, Partner = partner, Phase = time, Now = time, Saturation = saturation, Loud = 0.35 + 0.5 * beat, Heat = 0.5 + 0.5 * Math.Sin(time * 0.5), Playing = true,
            Tone = at => Math.Max(0, Math.Min(1, 0.2 + 0.7 * Noise(at * 7, time * 3) + 0.4 * beat * (1 - at) - 0.2)),
            Beats = (int)(time * 1.6), BeatAge = (time * 1.6 - Math.Floor(time * 1.6)) / 1.6, Past = age => Math.Pow(0.5 + 0.5 * Math.Sin((time - age) * 5), 3),
            Picture = (x, y) => State.FromHsv((x * 90 + 190 + 40 * Math.Sin(time * 0.6)) % 360, 0.7, 0.4 + 0.6 * (1 - y)),
            Painted = lamp => State.FromHsv(lamp * 47 % 360, 0.75, 1),
            Strokes = Enumerable.Range(0, 3).Select(i => new Stroke { X = Hash((int)slot - i, 1), Y = 0.5, At = (slot - i) * 1.1 }).ToArray()
        };
    }

    static double Soft(double v) { v = Math.Max(0, Math.Min(1, v)); return v * v * (3 - 2 * v); }
    static double Bump(double v, double at, double width) { double d = (v - at) / width; return Math.Exp(-d * d); }
    static Rgb Cap(Rgb c) { return c.Max > 1 ? c * (1 / c.Max) : c; }

    static double Noise(double x, double y)
    {
        int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
        double fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx);
        fy = fy * fy * (3 - 2 * fy);
        return (Hash(ix, iy) * (1 - fx) + Hash(ix + 1, iy) * fx) * (1 - fy) + (Hash(ix, iy + 1) * (1 - fx) + Hash(ix + 1, iy + 1) * fx) * fy;
    }

    static double Hash(int x, int y)
    {
        uint h = unchecked((uint)(x * 374761393 + y * 668265263));
        h = unchecked((h ^ h >> 13) * 1274126177);
        return ((h ^ h >> 16) & 0xFFFF) / 65535.0;
    }
}
