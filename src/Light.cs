using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

sealed class State
{
    public static readonly string[] Effects = { "fest", "verlauf", "glut", "atmen", "welle", "komet", "pegel", "cover", "aurora", "bunt", "sterne", "regen", "spektrum", "bild",
        "plasma", "lava", "matrix", "feuerwerk", "herz", "scanner", "ozean", "strudel", "bass", "temperatur", "tippen", "spur", "eigen",
        "takt", "echo", "tonleiter", "bassring", "disco", "funken", "doppel", "konzert", "schnee", "gewitter", "kerze", "farbrad", "streifen", "sonne", "wolken",
        "kamin", "polizei", "neon", "lichterkette", "galaxie", "schimmer" };
    public static readonly string[] SceneNames = { "alltag", "fokus", "film", "zocken", "party", "nacht" };
    static readonly string[] timeless = { "fest", "verlauf" };

    public double Hue = 21.3, Saturation = 0.431, Brightness = 1, Speed = 0.5;
    public double Hue2 = -1, Saturation2;
    public string Effect = "fest";
    public bool On = true;
    public bool[] Channels = { true, true, true, true };
    public double[] Levels = { 1, 1, 1, 1 };
    public string[] Memory = { "FFB891", "FFFFFF", "D9A0FF", "5C9DFF", "3CE0B4", "FF5A3C" };
    public string[] Scenes = { "FFB891 - fest 50 100", "FFF1E0 - fest 50 100", "FF7A3C 3A1CFF verlauf 50 40", "5C3CFF FF2E6A komet 60 100", "FF3CA0 3CE0FF spektrum 70 100", "FF5A1E - glut 25 30" };
    public bool Lock;
    public bool Plan;
    public int PlanOn = 8 * 60, PlanOff = 23 * 60;
    public string[] Own = { "", "", "", "" };
    public Tune[] Tunes = Effects.Select(e => Tune.Plain).ToArray();
    public Dictionary<int, string> Keys = new Dictionary<int, string>();
    public string[] Extra = { }, Rules = { };
    public int Cycle, Idle;
    public bool CycleEffects, Hotkeys = true;
    public bool Games = true;
    public string[] Mute = { };
    public string Language = "auto";
    public string Theme = "dunkel";
    public double[] Gains = Enumerable.Repeat(1.0, 12).ToArray();
    public const double LeastGain = 0.4;
    public const int MaxExtra = 12, MaxRules = 8;

    public bool Paired { get { return Hue2 < 0; } }
    public double SecondHue { get { return Paired ? (Hue + 290) % 360 : Hue2; } }
    public double SecondSaturation { get { return Paired ? Saturation : Saturation2; } }
    public Rgb Color { get { return FromHsv(Hue, Saturation, Brightness); } }
    public Rgb Second { get { return FromHsv(SecondHue, SecondSaturation, Paired ? Brightness * 0.8 : Brightness); } }
    public string Hex { get { return ToHex(Color); } }
    public string SecondHex { get { return ToHex(FromHsv(SecondHue, SecondSaturation, Brightness)); } }

    public State Copy()
    {
        var s = (State)MemberwiseClone();
        s.Channels = (bool[])Channels.Clone();
        s.Levels = (double[])Levels.Clone();
        s.Memory = (string[])Memory.Clone();
        s.Scenes = (string[])Scenes.Clone();
        s.Own = (string[])Own.Clone();
        s.Gains = (double[])Gains.Clone();
        s.Tunes = (Tune[])Tunes.Clone();
        return s;
    }

    public void Unpair()
    {
        if (!Paired) return;
        Saturation2 = SecondSaturation;
        Hue2 = SecondHue;
    }

    public void PickSecond(string hex)
    {
        double hue = Hue, saturation = Saturation;
        Hue = SecondHue;
        Saturation = SecondSaturation;
        Pick(hex);
        Hue2 = Hue;
        Saturation2 = Saturation;
        Hue = hue;
        Saturation = saturation;
    }

    public string Capture()
    {
        return string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3:0} {4:0}", ToHex(FromHsv(Hue, Saturation, 1)), Paired ? "-" : ToHex(FromHsv(Hue2, Saturation2, 1)), Effect, Speed * 100, Brightness * 100) + (Own.Any(o => o != "") ? " " + string.Join("/", Own.Select(o => o == "" ? "-" : o)) : "");
    }

    public Tune Tuned(string effect) { int i = Array.IndexOf(Effects, effect); return i < 0 ? Tune.Plain : Tunes[i]; }

    public IEnumerable<KeyValuePair<string, string>> AllScenes
    {
        get
        {
            return SceneNames.Select((n, i) => new KeyValuePair<string, string>(n, Scenes[i])).Concat(Extra.Select(e => { int cut = e.IndexOf(';'); return new KeyValuePair<string, string>(e.Substring(0, cut), e.Substring(cut + 1)); }));
        }
    }

    public string FindScene(string name) { return AllScenes.Where(p => string.Equals(p.Key, name, StringComparison.OrdinalIgnoreCase)).Select(p => p.Value).FirstOrDefault(); }

    public static string CleanName(string name)
    {
        string clean = new string(name.Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-').ToArray()).Trim();
        return clean.Length > 14 ? clean.Substring(0, 14).Trim() : clean;
    }

    public bool AddScene(string name)
    {
        name = CleanName(name);
        if (name == "" || SceneNames.Contains(name.ToLowerInvariant())) return false;
        var others = Extra.Where(e => !e.StartsWith(name + ";", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (others.Length >= MaxExtra) return false;
        Extra = others.Concat(new[] { name + ";" + Capture() }).ToArray();
        return true;
    }

    static bool IsExtra(string entry)
    {
        int cut = entry.IndexOf(';');
        return cut > 0 && CleanName(entry.Substring(0, cut)) == entry.Substring(0, cut) && IsScene(entry.Substring(cut + 1));
    }

    public static bool IsRule(string entry)
    {
        string[] p = entry.Split(';');
        return p.Length == 2 && p[0] != "" && p[0].Length < 80 && p[0].IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) < 0 && p[0].IndexOf('=') < 0 && p[1] != "" && CleanName(p[1]) == p[1];
    }

    public void Apply(string scene)
    {
        string[] p = scene.Split(' ');
        Pick(p[0]);
        if (p[1] == "-") Hue2 = -1; else PickSecond(p[1]);
        Effect = p[2];
        Speed = int.Parse(p[3]) / 100.0;
        Brightness = int.Parse(p[4]) / 100.0;
        Own = p.Length > 5 ? p[5].Split('/').Select(o => o == "-" ? "" : o).ToArray() : new[] { "", "", "", "" };
        On = true;
    }

    public void Return(string scene, string old, bool on)
    {
        if (scene == null || !Matches(scene, false)) return;
        on &= On;
        Apply(old);
        On = on;
    }

    public bool Matches(string scene) { return Matches(scene, true); }

    public bool Matches(string scene, bool bright)
    {
        string[] a = Capture().Split(' '), b = scene.Split(' ');
        return string.Join(" ", a.Skip(5)) == string.Join(" ", b.Skip(5)) && a[0] == b[0] && a[2] == b[2] && (!bright || a[4] == b[4]) && (a[2] == "fest" || a[1] == b[1]) && (timeless.Contains(a[2]) || a[3] == b[3]);
    }

    public static bool IsOwn(string effect) { return Effects.Contains(effect) && effect != "cover"; }

    public static bool IsScene(string scene)
    {
        string[] p = scene.Split(' ');
        int number;
        if (p.Length == 6 && (p[5].Split('/').Length != 4 || !p[5].Split('/').All(o => o == "-" || IsOwn(o)))) return false;
        return (p.Length == 5 || p.Length == 6) && IsHex(p[0]) && (p[1] == "-" || IsHex(p[1])) && Effects.Contains(p[2]) && p.Skip(3).Take(2).All(n => n.Length < 4 && n.All(char.IsDigit) && int.TryParse(n, out number) && number <= 100);
    }

    public bool? Due(DateTime from, DateTime to)
    {
        if (!Plan || PlanOn == PlanOff || to <= from) return null;
        DateTime on = to.Date.AddMinutes(PlanOn), off = to.Date.AddMinutes(PlanOff);
        if (on > to) on = on.AddDays(-1);
        if (off > to) off = off.AddDays(-1);
        if (on <= from && off <= from) return null;
        return on > off;
    }

    public void Pick(string hex)
    {
        int v = Convert.ToInt32(hex, 16);
        double r = (v >> 16) / 255.0, g = (v >> 8 & 255) / 255.0, b = (v & 255) / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), span = max - Math.Min(r, Math.Min(g, b));
        Brightness = max;
        if (max > 0) Saturation = span / max;
        if (span > 0) Hue = (60 * (max == r ? (g - b) / span : max == g ? 2 + (b - r) / span : 4 + (r - g) / span) + 360) % 360;
    }

    public static Rgb FromHsv(double hue, double saturation, double value)
    {
        Func<int, double> part = n =>
        {
            double k = (n + hue / 60 + 6) % 6;
            return Rgb.Linear(value - value * saturation * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k))));
        };
        return new Rgb(part(5), part(3), part(1));
    }

    public static bool IsHex(string s) { return s.Length == 6 && s.All(Uri.IsHexDigit); }

    public static Rgb Parse(string hex)
    {
        int v = Convert.ToInt32(hex, 16);
        return new Rgb(Rgb.Linear((v >> 16) / 255.0), Rgb.Linear((v >> 8 & 255) / 255.0), Rgb.Linear((v & 255) / 255.0));
    }

    public static string ToHex(Rgb c) { return string.Format("{0:X2}{1:X2}{2:X2}", Rgb.Byte(Rgb.Screen(c.R)), Rgb.Byte(Rgb.Screen(c.G)), Rgb.Byte(Rgb.Screen(c.B))); }

    public string Save()
    {
        return string.Format(CultureInfo.InvariantCulture, "farbton={0:0.##}\r\nsaettigung={1:0.###}\r\nhelligkeit={2:0.###}\r\ntempo={3:0.###}\r\neffekt={4}\r\nan={5}\r\nkanaele={6}\r\nspeicher={7}\r\nfarbton2={8:0.##}\r\nsaettigung2={9:0.###}\r\nstaerke={10}\r\nszenen={11}\r\nsperre={12}\r\nzeitplan={13}\r\nan_um={14}\r\naus_um={15}\r\n",
            Hue, Saturation, Brightness, Speed, Effect, On ? 1 : 0, string.Join(",", Channels.Select(c => c ? "1" : "0")), string.Join(",", Memory),
            Hue2, Saturation2, string.Join(",", Levels.Select(v => v.ToString("0.##", CultureInfo.InvariantCulture))), string.Join(",", Scenes), Lock ? 1 : 0, Plan ? 1 : 0, PlanOn, PlanOff)
            + "eigene=" + string.Join(",", Own) + "\r\nfeinschliff=" + string.Join(",", Effects.Where(e => !Tuned(e).IsPlain).Select(e => e + ":" + Tuned(e).Save()))
            + "\r\ntasten=" + string.Join(",", Keys.OrderBy(k => k.Key).Select(k => k.Key + ":" + k.Value)) + "\r\nmeine_szenen=" + string.Join("|", Extra) + "\r\nprogramme=" + string.Join("|", Rules)
            + "\r\nwechsel=" + Cycle + "\r\nwechsel_effekte=" + (CycleEffects ? 1 : 0) + "\r\nleerlauf=" + Idle + "\r\ntastenkuerzel=" + (Hotkeys ? 1 : 0)
            + "\r\nspiele=" + (Games ? 1 : 0) + "\r\nstumm=" + string.Join("|", Mute) + "\r\nabgleich=" + string.Join(",", Gains.Select(v => v.ToString("0.##", CultureInfo.InvariantCulture))) + "\r\nthema=" + Theme + "\r\nsprache=" + Language + "\r\n";
    }

    public static bool IsBackup(string text) { return text.EndsWith("\n", StringComparison.Ordinal) && new[] { "farbton=", "effekt=", "szenen=" }.All(k => ("\n" + text).Contains("\n" + k)); }

    public static State Load(string text)
    {
        var s = new State();
        foreach (string line in text.Split('\n'))
        {
            int cut = line.IndexOf('=');
            if (cut < 0) continue;
            string value = line.Substring(cut + 1).Trim();
            string[] list = value.Split(',');
            double number;
            bool ok = double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && number >= 0;
            switch (line.Substring(0, cut).Trim())
            {
                case "farbton": if (ok) s.Hue = number % 360; break;
                case "saettigung": if (ok) s.Saturation = Math.Min(1, number); break;
                case "helligkeit": if (ok) s.Brightness = Math.Min(1, number); break;
                case "tempo": if (ok) s.Speed = Math.Min(1, number); break;
                case "effekt": if (Effects.Contains(value)) s.Effect = value; break;
                case "thema": if (value.Length > 0 && value.All(char.IsLetter)) s.Theme = value; break;
                case "sprache": if (value.Length > 1 && value.Length < 5 && value.All(char.IsLetter)) s.Language = value; break;
                case "an": s.On = value != "0"; break;
                case "kanaele": if (list.Length == s.Channels.Length) s.Channels = list.Select(c => c != "0").ToArray(); break;
                case "eigene": if (list.Length == s.Own.Length && list.All(v => v == "" || IsOwn(v))) s.Own = list; break;
                case "feinschliff":
                    foreach (string[] pair in list.Select(v => v.Split(':')))
                    {
                        Tune tune;
                        if (pair.Length == 2 && Effects.Contains(pair[0]) && Tune.TryLoad(pair[1], out tune)) s.Tunes[Array.IndexOf(Effects, pair[0])] = tune;
                    }
                    break;
                case "tasten":
                    foreach (string[] pair in list.Take(512).Select(v => v.Split(':')))
                    {
                        int lamp;
                        if (pair.Length == 2 && int.TryParse(pair[0], out lamp) && lamp >= 0 && lamp < 512 && IsHex(pair[1])) s.Keys[lamp] = pair[1];
                    }
                    break;
                case "meine_szenen": s.Extra = value.Split('|').Where(IsExtra).Take(MaxExtra).ToArray(); break;
                case "programme": s.Rules = value.Split('|').Where(IsRule).Take(MaxRules).ToArray(); break;
                case "wechsel": if (ok && number <= 240) s.Cycle = (int)number; break;
                case "wechsel_effekte": s.CycleEffects = value == "1"; break;
                case "leerlauf": if (ok && number <= 240) s.Idle = (int)number; break;
                case "tastenkuerzel": s.Hotkeys = value != "0"; break;
                case "spiele": s.Games = value != "0"; break;
                case "stumm": s.Mute = value.Split('|').Where(n => n != "" && Library.Clean(n) == n).Distinct().Take(64).ToArray(); break;
                case "abgleich":
                    double gain = 0;
                    if (list.Length == s.Gains.Length && list.All(v => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out gain) && gain >= LeastGain && gain <= 1)) s.Gains = list.Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                    break;
                case "farbton2": if (ok) s.Hue2 = number % 360; break;
                case "saettigung2": if (ok) s.Saturation2 = Math.Min(1, number); break;
                case "staerke":
                    double level = 0;
                    if (list.Length == s.Levels.Length && list.All(v => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out level) && level >= 0 && level <= 1)) s.Levels = list.Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                    break;
                case "szenen": if (list.Length == s.Scenes.Length && list.All(IsScene)) s.Scenes = list; break;
                case "sperre": s.Lock = value == "1"; break;
                case "zeitplan": s.Plan = value == "1"; break;
                case "an_um": if (ok && number < 1440) s.PlanOn = (int)number; break;
                case "aus_um": if (ok && number < 1440) s.PlanOff = (int)number; break;
                case "speicher": if (list.Length == s.Memory.Length && list.All(IsHex)) s.Memory = list; break;
            }
        }
        return s;
    }
}

struct Tune
{
    public double Size, Floor;
    public bool Back;
    public static readonly Tune Plain = new Tune { Size = 1 };
    public bool IsPlain { get { return Size == 1 && Floor == 0 && !Back; } }
    public string Save() { return string.Format("{0:0}/{1:0}/{2}", Size * 100, Floor * 100, Back ? 1 : 0); }

    public static bool TryLoad(string text, out Tune tune)
    {
        int size = 0, floor = 0;
        string[] p = text.Split('/');
        bool ok = p.Length == 3 && int.TryParse(p[0], out size) && int.TryParse(p[1], out floor) && size >= 30 && size <= 300 && floor >= 0 && floor <= 60;
        tune = ok ? new Tune { Size = size / 100.0, Floor = floor / 100.0, Back = p[2] == "1" } : Plain;
        return ok;
    }
}

sealed class Engine
{
    public readonly Channel[] Channels = { new Channel("PC", 60, 2), new Channel("12 V · 1", 1), new Channel("12 V · 2", 1), new Channel("TASTATUR", 1) };
    readonly Device[] devices;
    readonly AutoResetEvent wake = new AutoResetEvent(false);
    readonly object edits = new object();
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly Thread thread;
    readonly double[] fade = new double[4];
    readonly Meter meter = new Meter();
    readonly Spectrum spectrum = new Spectrum();
    readonly Screen screen = new Screen();
    const double BlendTime = 0.45, FlashTime = 1.4;
    volatile State state;
    volatile string[] cover;
    volatile bool quiet, stopping, away, idle;
    volatile string flashing;
    Rgb shown, partner, flash;
    double phase, level, flashAt = FlashTime;
    readonly double[] blend = { 1, 1, 1, 1 };
    readonly string[] running = new string[4], before = new string[4];
    readonly Scene scene = new Scene();
    readonly Heat heat = new Heat();
    readonly object plays = new object();
    Game game;
    double hurtAt = -9, killAt = -9, headAt = -9, levelAt = -9, cueAt = -9, punchAt = -9, diedAt = -9, blow = 1, plantedAt;
    double shotAt = -9, healAt = -9, bornAt = -9, assistAt = -9, starAt = -9, portalAt = -9, boomAt = -9;
    int punches;
    volatile Stroke[] strokes = new Stroke[0];
    readonly object naps = new object();
    double napFrom, napTo;

    public volatile int Frame;
    public event Action Changed, Painted;
    public State State { get { return state; } }
    public bool Quiet { get { return quiet; } }

    public Engine(State state, bool connected = true)
    {
        this.state = state;
        devices = connected ? new Device[] { new Board(Channels[0], Channels[1], Channels[2]), new Keyboard(Channels[3]) } : new Device[0];
        shown = state.Color;
        partner = state.Second;
        for (int k = 0; k < 4; k++) running[k] = before[k] = state.Effect;
        scene.Tone = spectrum.At;
        scene.Past = spectrum.Past;
        scene.Picture = screen.At;
        scene.Painted = lamp =>
        {
            string hex;
            return this.state.Keys.TryGetValue(lamp, out hex) ? State.Parse(hex) : (Rgb?)null;
        };
        foreach (var d in devices) d.Start();
        thread = new Thread(Loop) { IsBackground = true, Name = "Licht" };
        thread.Start();
    }

    public bool Ready(int channel) { return devices.Length == 0 || devices[channel < 3 ? 0 : 1].Ready; }
    public Rgb Main { get { return shown; } }

    public void Change(Action<State> edit)
    {
        lock (edits)
        {
            var next = state.Copy();
            edit(next);
            state = next;
        }
        wake.Set();
        if (Changed != null) Changed();
    }

    public void Replace(State next)
    {
        lock (edits) state = next;
        wake.Set();
        if (Changed != null) Changed();
    }

    public void Rest(bool on) { quiet = on; wake.Set(); if (Changed != null) Changed(); }

    public void Play(Game next)
    {
        lock (plays)
        {
            double now = clock.Elapsed.TotalSeconds;
            if (next != null && game != null && next.Name == game.Name && next.Kind == game.Kind)
            {
                if (game.Alive && next.Health < game.Health - 0.001 || next.Hits > game.Hits)
                {
                    hurtAt = now;
                    blow = next.Hits > game.Hits ? 1 : Math.Min(1, 0.4 + (game.Health - next.Health) * 1.5);
                }
                if (game.Alive && !next.Alive) diedAt = now;
                if (!game.Alive && next.Alive) bornAt = now;
                if (game.Alive && next.Kind != "schuetze" && next.Health > game.Health + 0.09) healAt = now;
                if (game.Own && next.Own)
                {
                    if (next.Gun == game.Gun && next.Clip < game.Clip && !next.Reload) shotAt = now;
                    if (next.Assists > game.Assists) assistAt = now;
                    if (next.Stars > game.Stars) starAt = now;
                }
                if (next.Kind == "block" && next.World != game.World) portalAt = now;
                if (next.Mach >= 1 && game.Mach < 1 && now - boomAt > 8) boomAt = now;
                if (next.Kills > game.Kills) killAt = now;
                if (next.Heads > game.Heads) headAt = now;
                if (next.Level > game.Level) levelAt = now;
                if (next.Cue != "" && next.Cue != game.Cue) cueAt = now;
            }
            if (next != null && next.Planted && (game == null || !game.Planted)) plantedAt = now;
            game = next;
        }
        wake.Set();
    }

    public string Report()
    {
        var s = state;
        Game g;
        lock (plays) g = s.Games ? game : null;
        var scenes = s.AllScenes.Where(p => s.Matches(p.Value)).Select(p => p.Key).FirstOrDefault() ?? "";
        var data = new Dictionary<string, object>
        {
            { "an", s.On }, { "hell", (int)Math.Round(s.Brightness * 100) }, { "effekt", s.Effect }, { "farbe", ToHex(s) }, { "szene", scenes }, { "spiele", s.Games },
            { "farben", Channels.Select(c => { var sum = new Rgb(); foreach (var x in c.Colors) sum += x; return State.ToHex(sum * (1.0 / Math.Max(1, c.Colors.Length))); }).ToArray() },
            { "spiel", g == null ? "" : g.Name }
        };
        if (g != null)
        {
            data["art"] = g.Kind;
            data["lebt"] = g.Alive;
            data["leben"] = (int)Math.Round(g.Health * 100);
            data["voll"] = (int)Math.Round(g.Fill * 100);
            data["extra"] = (int)Math.Round(g.Extra * 100);
            data["kills"] = g.Kills;
            data["kopf"] = g.Heads;
            data["level"] = g.Level;
            data["team"] = g.Team;
            data["bombe"] = g.Planted;
            data["ereignis"] = g.Cue;
            data["kmh"] = (int)Math.Round(g.Raw * 3.6);
        }
        return new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(data);
    }

    static string ToHex(State s) { return State.ToHex(State.FromHsv(s.Hue, s.Saturation, 1)); }

    public string Gaming { get { lock (plays) return state.Games && game != null ? game.Name : ""; } }

    public void Away(bool on) { away = on; wake.Set(); }

    public void Doze(bool on) { if (idle == on) return; idle = on; wake.Set(); }
    public bool Dozing { get { return idle; } }

    public bool Listening { get { var s = state; return s.On && !quiet && !away && (Fx.Typing.Contains(s.Effect) || s.Own.Any(Fx.Typing.Contains)); } }

    public void Press(int key)
    {
        var keys = Channels[3];
        int lamp = Array.IndexOf(keys.Keys, key);
        if (lamp < 0) return;
        double now = clock.Elapsed.TotalSeconds;
        strokes = strokes.Where(k => now - k.At < 3).Concat(new[] { new Stroke { X = keys.X[lamp], Y = keys.Y[lamp], At = now } }).Reverse().Take(24).Reverse().ToArray();
        wake.Set();
    }

    public void Flash(string hex) { flashing = hex; wake.Set(); }

    public void Nap(double minutes)
    {
        lock (naps)
        {
            napFrom = clock.Elapsed.TotalSeconds;
            napTo = minutes > 0 ? napFrom + minutes * 60 : 0;
        }
        wake.Set();
    }

    public double Napping { get { lock (naps) return napTo > 0 ? Math.Max(0, (napTo - clock.Elapsed.TotalSeconds) / 60) : 0; } }

    int Nodding { get { lock (naps) return napTo > 0 ? Math.Max(33, (int)Math.Min(1000, (napTo - napFrom) * 3)) : Timeout.Infinite; } }

    double Dusk()
    {
        bool over;
        double left = 1;
        lock (naps)
        {
            if (napTo == 0) return 1;
            double now = clock.Elapsed.TotalSeconds;
            over = now >= napTo;
            if (!over) left = Math.Min(1, (napTo - now) / (napTo - napFrom) * 3);
            else napTo = 0;
        }
        if (!over) return left;
        Change(s => s.On = false);
        return 0;
    }

    public void Cover(string[] colors) { cover = colors; wake.Set(); }

    public void Reconnect() { foreach (var d in devices) d.Reconnect(); }

    public void Stop(bool dark)
    {
        if (dark) Change(s => s.On = false);
        stopping = true;
        wake.Set();
        thread.Join(500);
        foreach (var d in devices) d.Stop();
        spectrum.Close();
        screen.Close();
        heat.Close();
    }

    void Loop()
    {
        double last = clock.Elapsed.TotalSeconds;
        bool fine = false;
        while (true)
        {
            double now = clock.Elapsed.TotalSeconds, step = Math.Min(0.1, now - last);
            last = now;
            double dusk = Dusk();
            bool gaming = Gaming != "", moving = Paint(state, stopping ? 10 : step, dusk);
            foreach (var d in devices) d.Show(quiet && !gaming);
            Frame++;
            if (Painted != null) Painted();
            if (stopping) break;
            bool smooth = moving && !gaming;
            if (smooth != fine) fine = (smooth ? timeBeginPeriod(1) : timeEndPeriod(1)) == 0 && smooth;
            wake.WaitOne(moving ? Math.Max(1, (gaming ? 66 : 33) - (int)((clock.Elapsed.TotalSeconds - now) * 1000)) : Nodding);
        }
    }

    bool Paint(State s, double step, double dusk)
    {
        bool busy, gaming = Follow(s, step, out busy), looking = gaming && scene.Play.Kind == "bild";
        if (looking) gaming = Look(step);
        string effect = gaming ? "spiel" : quiet ? "fest" : s.Effect;
        string[] colors = cover;
        Rgb main = s.Color, second = s.Second;
        bool playing = effect == "cover" && colors != null;
        if (playing)
        {
            double dim = Rgb.Linear(s.Brightness);
            main = State.Parse(colors[0]) * dim;
            second = State.Parse(colors[1]) * dim;
        }
        bool moving = busy | Glide(ref shown, main, step, playing ? 0.6 : 0.09) | Glide(ref partner, second, step, playing ? 0.6 : 0.09);
        for (int k = 0; k < Channels.Length; k++)
        {
            string wanted = gaming || quiet || s.Own[k] == "" ? effect : s.Own[k];
            if (wanted != running[k])
            {
                before[k] = running[k];
                running[k] = wanted;
                blend[k] = 0;
            }
            if (blend[k] < 1) moving = true;
            blend[k] = Math.Min(1, blend[k] + step / BlendTime);
        }
        double speed = Math.Pow(4, s.Speed * 2 - 1);
        phase += step * speed;
        Func<string, bool> uses = name => running.Contains(name) || !quiet && Enumerable.Range(0, 4).Any(k => blend[k] < 1 && before[k] == name);
        if (uses("pegel"))
        {
            double peak = meter.Peak();
            level = peak > level ? peak : Math.Max(peak, level - step * 1.6 * speed);
        }
        if (Fx.Hearing.Any(uses)) spectrum.Read(step, speed); else if (!looking) spectrum.Close();
        if (looking) busy = true;
        else if (uses("bild")) screen.Read(step, speed); else screen.Close();
        if (uses("temperatur")) heat.Read(step); else heat.Close();
        scene.Shown = shown;
        scene.Partner = partner;
        scene.Phase = phase;
        scene.Now = clock.Elapsed.TotalSeconds;
        scene.Bright = Rgb.Linear(s.Brightness);
        scene.Saturation = s.Saturation;
        scene.Loud = level;
        scene.Beats = spectrum.Beats;
        scene.BeatAge = spectrum.BeatAge;
        scene.Heat = heat.Level;
        scene.Playing = playing;
        scene.Strokes = strokes;
        double pulse = Pulse(step);
        moving |= pulse > 0;
        for (int k = 0; k < Channels.Length; k++)
        {
            double target = s.On && s.Channels[k] && !(away && s.Lock) && !idle ? 1 : 0;
            fade[k] += Math.Max(-step * 3.2, Math.Min(step * 3.2, target - fade[k]));
            if (fade[k] != target) moving = true;
            var c = Channels[k];
            c.Gain = new Rgb(s.Gains[k * 3], s.Gains[k * 3 + 1], s.Gains[k * 3 + 2]);
            double soft = fade[k] * fade[k] * (3 - 2 * fade[k]), power = soft * Rgb.Linear(s.Levels[k]) * Rgb.Linear(dusk), turn = blend[k] * blend[k] * (3 - 2 * blend[k]);
            Tune tune = quiet ? Tune.Plain : s.Tuned(running[k]), old = s.Tuned(before[k]);
            for (int i = 0; i < c.Colors.Length; i++)
            {
                if (soft == 0) { c.Colors[i] = new Rgb(); continue; }
                bool single = c.Colors.Length == 1;
                Rgb lamp = Fx.Lamp(running[k], scene, tune, c.X[i], c.Y[i], single, k, i);
                if (turn < 1) lamp = Rgb.Mix(Fx.Lamp(before[k], scene, old, c.X[i], c.Y[i], single, k, i), lamp, turn);
                c.Colors[i] = Rgb.Mix(lamp * power, flash * soft, pulse);
            }
        }
        bool lit = false;
        for (int k = 0; k < Channels.Length; k++) lit |= fade[k] > 0;
        return moving || lit && (playing || running.Any(e => e != "cover" && e != "spiel" && !Fx.Still.Contains(e)));
    }

    bool Follow(State s, double step, out bool busy)
    {
        busy = false;
        lock (plays)
        {
            if (!s.Games || game == null) return false;
            var p = scene.Play;
            double now = clock.Elapsed.TotalSeconds, pull = 1 - Math.Exp(-step * 9);
            busy = Math.Abs(game.Health - p.Health) + Math.Abs(game.Fill - p.Fill) + Math.Abs(game.Extra - p.Extra) + Math.Abs(game.Light - p.Light) > 0.004;
            p.Extra += (game.Extra - p.Extra) * pull;
            p.Light += (game.Light - p.Light) * (1 - Math.Exp(-step * 3));
            p.Health = busy ? p.Health + (game.Health - p.Health) * pull : game.Health;
            p.Fill = busy ? p.Fill + (game.Fill - p.Fill) * pull : game.Fill;
            p.Flash = Math.Max(game.Flash, p.Flash - step * 2.5);
            busy |= p.Ease(game, step);
            p.Now = game;
            p.Blow = blow;
            p.Fall = Math.Max(0, 1 - (now - diedAt) / 1.3);
            p.Hurt = Math.Max(0, 1 - (now - hurtAt) / 1.0);
            p.Kill = Math.Max(0, 1 - (now - killAt) / 1.4);
            p.Head = Math.Max(0, 1 - (now - headAt) / 1.6);
            p.Rise = Math.Max(0, 1 - (now - levelAt) / 1.8);
            p.CueAge = now - cueAt;
            p.Fire = Math.Max(0, 1 - (now - shotAt) / 0.5);
            p.Heal = Math.Max(0, 1 - (now - healAt) / 1.5);
            p.Spawn = Math.Max(0, 1 - (now - bornAt) / 1.4);
            p.Assist = Math.Max(0, 1 - (now - assistAt) / 1.2);
            p.Star = Math.Max(0, 1 - (now - starAt) / 2.4);
            p.Portal = Math.Max(0, 1 - (now - portalAt) / 2.2);
            p.Boom = Math.Max(0, 1 - (now - boomAt) / 1.4);
            double since = Math.Min(40, now - plantedAt);
            p.Bomb = game.Planted ? 0.5 - 0.5 * Math.Cos(2 * Math.PI * (since + since * since * 0.0175)) : 0;
            busy |= p.Flash > game.Flash || p.Fall > 0 || p.Hurt > 0 || p.Kill > 0 || p.Head > 0 || p.Rise > 0 || p.Fire + p.Heal + p.Spawn + p.Assist + p.Star + p.Portal + p.Boom > 0 || p.CueAge < global::Play.CueTime || game.Planted && since < 40 || Fx.Stirs(game);
            return true;
        }
    }

    bool Look(double step)
    {
        var p = scene.Play;
        double now = clock.Elapsed.TotalSeconds;
        screen.Watch(p.Now.Window, step);
        spectrum.Read(step, 1);
        if (spectrum.Beats != punches && spectrum.Low > 0.02 && now - punchAt > 0.5) punchAt = now;
        punches = spectrum.Beats;
        p.Punch = Math.Exp(-(now - punchAt) * 4);
        p.Hurt = screen.Hurt;
        p.Gain = screen.Gain;
        return !screen.Blind;
    }

    double Pulse(double step)
    {
        string hex = flashing;
        if (hex != null)
        {
            flashing = null;
            if (!quiet)
            {
                flash = State.Parse(hex);
                flashAt = 0;
            }
        }
        if (flashAt >= FlashTime) return 0;
        flashAt += step;
        if (flashAt >= FlashTime) return 0;
        double wave = Math.Sin(flashAt / FlashTime * 2 * Math.PI);
        return wave * wave;
    }

    static bool Glide(ref Rgb now, Rgb target, double step, double time)
    {
        now = Rgb.Mix(now, target, 1 - Math.Exp(-step / time));
        if (Math.Max(Math.Abs(now.R - target.R), Math.Max(Math.Abs(now.G - target.G), Math.Abs(now.B - target.B))) > 0.002) return true;
        now = target;
        return false;
    }

    [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
    [DllImport("winmm.dll")] static extern int timeEndPeriod(int ms);

}

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    [PreserveSig] int EnumAudioEndpoints(int flow, int state, out IntPtr devices);
    [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    [PreserveSig] int Activate(ref Guid id, int context, IntPtr options, [MarshalAs(UnmanagedType.IUnknown)] out object result);
}

sealed class Meter
{
    IAudioMeterInformation meter;
    int age;

    public double Peak()
    {
        float peak;
        if (meter == null || ++age > 150) meter = Open();
        if (meter == null) return 0;
        if (meter.GetPeakValue(out peak) == 0) return Math.Sqrt(peak);
        meter = null;
        return 0;
    }

    IAudioMeterInformation Open()
    {
        age = 0;
        IMMDevice device;
        object found;
        Guid id = typeof(IAudioMeterInformation).GUID;
        var all = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        if (all.GetDefaultAudioEndpoint(0, 1, out device) != 0) return null;
        return device.Activate(ref id, 23, IntPtr.Zero, out found) == 0 ? (IAudioMeterInformation)found : null;
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation
    {
        [PreserveSig] int GetPeakValue(out float peak);
    }
}
