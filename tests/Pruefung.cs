using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

static class Pruefung
{
    static int failed;
    static readonly Dictionary<string, object> reference = Json<Dictionary<string, object>>("referenz.json");

    static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Cold();
        Springs();
        Warm();
        Colors();
        Keys();
        Eyes();
        Guard();
        Settings();
        Scenes();
        Pro();
        Rules();
        Backups();
        Clock();
        Tones();
        Beats();
        Matches();
        Rides();
        Looks();
        BeamFile();
        Balance();
        Day();
        System.Threading.Tasks.Parallel.Invoke(Effects, Extras, Playing, Server, Radio, () => Ranges(0), () => Ranges(1), () => Ranges(2));
        Console.WriteLine(failed == 0 ? "alles ok" : failed + " Fehler");
        return failed;
    }

    static void Springs()
    {
        var f = new Feder(0.46, 1, 0.0006);
        f.To = 1;
        int steps = 0;
        double top = 0;
        while (f.Step(0.05, false) && steps < 100) { steps++; top = Math.Max(top, f.At); }
        bool there = f.At == 1 && steps < 25 && top <= 1.0001;
        f.To = 0;
        f.Step(0.05, false);
        f.To = 1;
        double before = f.At;
        f.Step(0.001, false);
        bool smooth = Math.Abs(f.At - before) < 0.02;
        f.To = 3;
        f.Step(0, true);
        Console.WriteLine((there && smooth && f.At == 3 ? "ok     " : "FEHLER ") + "Feder kommt an, kehrt weich um und springt ohne Animationen");
        if (!(there && smooth && f.At == 3)) failed++;
    }

    static void Cold()
    {
        var board = new FakeBoard(false);
        board.TryConnect();
        Same("Kaltstart wie SignalRGB", board.Log, Reference("start").Skip(2).Take(5));
    }

    static void Warm()
    {
        var board = new FakeBoard(true);
        board.TryConnect();
        Same("Modus steht schon: nichts senden", board.Log, new string[0]);
    }

    static void Colors()
    {
        var board = new FakeBoard(true);
        board.TryConnect();
        foreach (string hex in new[] { "ff6644", "0a64c8", "000000" })
        {
            board.Log.Clear();
            board.Fill(hex);
            board.Update(0);
            Same("Farbe " + hex, board.Log, Reference(hex == "000000" ? "ende" : "bild_" + hex));
        }
        board.Log.Clear();
        board.Fill("ff6644", "0a64c8");
        board.Update(0);
        Same("jeder ARGB-Anschluss bekommt seine eigenen Farben", board.Log, Reference("bild_zwei"));
        board.Fill("000000");
        board.Update(0);
        board.Log.Clear();
        board.Update(1.5);
        Same("gleiche Farbe nicht doppelt", board.Log, new string[0]);
        board.Update(2.1);
        Check("Auffrischung nach zwei Sekunden", board.Log.Count == 6);
    }

    static void Keys()
    {
        var lamps = Json<ArrayList>("lampen.json").Cast<Dictionary<string, object>>().ToList();
        var channel = new Channel("TASTATUR", 1);
        var keys = new FakeKeyboard(channel, lamps);
        keys.TryConnect();
        Check("152 Lampen mit Platz", channel.Colors.Length == 152 && channel.X.Max() <= 1 && channel.Y.Max() <= 1 && channel.X.Min() >= 0 && channel.X.Max() > 0.95 && channel.Y.Max() > 0.95);
        Func<int, int> at = scan => Array.IndexOf(channel.Keys, KeyNumbers.FromScan(scan));
        int w = at(0x11), a = at(0x1E), d = at(0x20), down = at(0x1F);
        Check("Lampen kennen ihre Tasten", w >= 0 && a >= 0 && channel.Y[w] < channel.Y[down] && channel.X[a] < channel.X[down] && channel.X[down] < channel.X[d]);
        var raw = new byte[64];
        raw[24] = 0x48; raw[26] = 3;
        bool up;
        Check("Anschlag lesen: Pfeil hoch losgelassen", Strokes.Read(raw, out up) == KeyNumbers.Arrows[1] && up);
        Check("Beschriftung passt zur Nummer", KeyNumbers.Label(17) == "W" && KeyNumbers.Label(41) == "↵" && KeyNumbers.Label(69) == "▸" && KeyNumbers.Label(87) == "Esc" && KeyNumbers.Label(99) == "F12" && KeyNumbers.Label(105) == "<" && KeyNumbers.Label(150) == "");
        Check("Pfeile, F-Tasten und Rand liegen richtig", channel.X[at(0xE04B)] < channel.X[at(0xE04D)] && channel.Y[at(0xE048)] < channel.Y[at(0xE050)] && KeyNumbers.Functions.Select(k => channel.Y[Array.IndexOf(channel.Keys, k)]).Distinct().Count() == 1 && at(0x3B) >= 0 && KeyNumbers.FromScan(0xE04B) == KeyNumbers.Arrows[0]);
        Check("Steuerung übernommen", keys.Log.Last() == "feature 0600");
        keys.Log.Clear();
        for (int i = 0; i < 152; i++) channel.Colors[i] = FakeBoard.Wire(1, 0.4, 0.2667, Keyboard.White);
        keys.Update(0);
        Check("eine Farbe, ein Paket", keys.Log.Count == 1 && keys.Log[0].StartsWith("feature 050100009700ff"));
        keys.Log.Clear();
        for (int i = 0; i < 152; i++) channel.Colors[i] = new Rgb(i / 151.0, 0, 0);
        keys.Update(1);
        var seen = new List<int>();
        foreach (string packet in keys.Log)
        {
            byte[] p = Bytes(packet.Substring(8));
            for (int i = 0; i < p[1]; i++)
            {
                int id = p[3 + i * 2] | p[4 + i * 2] << 8;
                seen.Add(id);
                if (p[19 + i * 3] != Rgb.Byte(id / 151.0)) seen.Add(-1);
            }
        }
        Check("jede Lampe genau einmal", seen.SequenceEqual(Enumerable.Range(0, 152)));
        Check("erst das letzte Paket schaltet um", keys.Log.Count == 19 && keys.Log.Take(18).All(p => p.Substring(12, 2) == "00") && keys.Log.Last().Substring(12, 2) == "01");
    }

    static void Eyes()
    {
        Rgb white = State.Parse("FFFFFF"), peach = State.Parse("FFB891");
        Check("PC weiß", Near(white.Balance(Board.White), 0xFFD6F0));
        Check("PC Pfirsich", Near(peach.Balance(Board.White), 0xFF6644));
        Check("Tastatur weiß", Near(white.Balance(Keyboard.White), 0xBE7DFF));
        Check("Tastatur Pfirsich", Near(peach.Balance(Keyboard.White), 0xFF5060));
    }

    static bool Near(Rgb c, int hex)
    {
        return Math.Abs(Rgb.Byte(c.R) - (hex >> 16)) <= 1 && Math.Abs(Rgb.Byte(c.G) - (hex >> 8 & 255)) <= 1 && Math.Abs(Rgb.Byte(c.B) - (hex & 255)) <= 1;
    }

    static void Guard()
    {
        var line = new HidLine(new SafeFileHandle(IntPtr.Zero, false), new Dictionary<int, int> { { 0x52, 185 }, { 0x53, 725 } });
        Check("fremde Nummer gesperrt", Throws<InvalidOperationException>(() => line.Feature(new byte[] { 0x54, 0 })));
        Check("falsche Länge gesperrt", Throws<InvalidOperationException>(() => line.Feature(new byte[184])));
        Check("Ausgabe mit falscher Länge gesperrt", Throws<InvalidOperationException>(() => line.Output(new byte[63])));
    }

    static void Settings()
    {
        var random = new Random(4);
        bool same = true;
        for (int i = 0; i < 3000; i++)
        {
            string hex = random.Next(0x1000000).ToString("X6");
            var picked = new State();
            picked.Pick(hex);
            same &= picked.Hex == hex && State.ToHex(State.Parse(hex)) == hex;
        }
        Check("jeder Farbwert kommt genau zurück", same);
        var s = new State();
        Check("Start ist die gewohnte Farbe", s.Hex == "FFB891");
        s.Pick("808080");
        Check("Grau lässt den Farbton stehen", s.Hue == 21.3 && s.Saturation == 0);
        s.Pick("000000");
        Check("Schwarz lässt Farbton und Sättigung stehen", s.Hue == 21.3 && s.Brightness == 0);
        s.Pick("5C9DFF");
        s.Effect = "welle";
        s.On = false;
        s.Channels[2] = false;
        s.Memory[5] = "123456";
        Check("Speichern und Laden", State.Load(s.Save()).Save() == s.Save());
        var broken = State.Load("farbton=abc\nsaettigung=-1\nhelligkeit=7\neffekt=boese\nkanaele=1,0\nspeicher=x,y\n=\nmist\ntempo=NaN");
        Check("kaputte Datei schadet nicht", broken.Hue == 21.3 && broken.Saturation == 0.431 && broken.Brightness == 1 && broken.Effect == "fest" && broken.Speed == 0.5 && broken.Memory[0] == "FFB891");
    }

    static void Scenes()
    {
        var s = new State();
        Check("alle Szenen lesbar", s.Scenes.All(State.IsScene) && s.Scenes.Length == State.SceneNames.Length);
        Check("Alltag ist die gewohnte Farbe", s.Matches(s.Scenes[0]));
        double full = s.Brightness; s.Brightness = 0.4;
        Check("nur dunkler ist noch dieselbe Szene", !s.Matches(s.Scenes[0]) && s.Matches(s.Scenes[0], false));
        s.Brightness = full;
        bool same = true;
        foreach (string scene in s.Scenes)
        {
            s.Apply(scene);
            same &= s.Capture() == scene && s.Scenes.Count(s.Matches) == 1;
        }
        Check("jede Szene kommt genau zurück", same);
        Check("Unsinn ist keine Szene", !new[] { "", "FFB891", "FFB891 - quatsch 50 50", "FFB891 - fest 500 50", "FFB891 - fest -5 50", "XXXXXX - fest 5 50" }.Any(State.IsScene));
        s = new State();
        string pair = s.SecondHex;
        s.Unpair();
        Check("zweite Farbe löst sich ohne Sprung", s.SecondHex == pair && !s.Paired);
        s.PickSecond("5C9DFF");
        Check("zweite Farbe lässt die erste stehen", s.SecondHex == "5C9DFF" && s.Hex == "FFB891");
        s.Levels[1] = 0.25;
        s.Lock = s.Plan = true;
        s.PlanOn = 370;
        s.Scenes[2] = "00FF00 0000FF regen 10 20";
        var back = State.Load(s.Save());
        Check("neue Werte speichern und laden", back.Save() == s.Save() && back.Levels[1] == 0.25 && back.Plan && back.PlanOn == 370 && back.Scenes[2] == s.Scenes[2] && back.SecondHex == "5C9DFF");
        var old = State.Load("farbton=21.27\nsaettigung=0.431\nhelligkeit=1\ntempo=0.575\neffekt=fest\nan=1\nkanaele=1,1,1,1\nspeicher=FFB891,FFFFFF,D9A0FF,5C9DFF,3CE0B4,FF5A3C");
        Check("alte Datei gilt weiter", old.Paired && !old.Plan && !old.Lock && old.Levels.All(v => v == 1) && old.Hex == "FFB891");
        var broken = State.Load("staerke=1,2,3,4\nszenen=a,b\nan_um=9999\nfarbton2=NaN\nsperre=ja");
        Check("kaputte neue Werte schaden nicht", broken.Levels.All(v => v == 1) && broken.Scenes.All(State.IsScene) && broken.PlanOn == 480 && broken.Paired && !broken.Lock);
    }

    static void Pro()
    {
        var s = new State();
        s.Own[3] = "tippen";
        s.Effect = "ozean";
        string scene = s.Capture();
        Check("Szene merkt sich Kanaleffekte", State.IsScene(scene) && scene.EndsWith("-/-/-/tippen"));
        s.Apply(s.Scenes[1]);
        bool cleared = s.Own.All(o => o == "");
        s.Apply(scene);
        Check("und stellt sie wieder her", cleared && s.Own[3] == "tippen" && s.Matches(scene));
        Check("Cover gilt nie nur für einen Kanal", !State.IsScene("FFB891 - fest 50 100 cover/-/-/-") && !State.IsScene("FFB891 - fest 50 100 fest/fest"));
        Check("eigene Szene speichern", s.AddScene(" Mein; Ab|end= ") && s.FindScene("mein abend") == scene && s.AddScene("Mein Abend") && s.Extra.Length == 1);
        Check("feste Namen und leere Namen gesperrt", !s.AddScene("Party") && !s.AddScene(";|"));
        for (int i = 0; i < 20; i++) s.AddScene("Nr " + i);
        Check("Platz für zwölf", s.Extra.Length == State.MaxExtra);
        s.Rules = new[] { "cs2.exe;zocken", "aces.exe;Mein Abend" };
        s.Tunes[Array.IndexOf(State.Effects, "plasma")] = new Tune { Size = 1.5, Floor = 0.2, Back = true };
        s.Keys = new Dictionary<int, string> { { 30, "FF0000" }, { 7, "00FF00" } };
        s.Cycle = 15; s.CycleEffects = true; s.Idle = 10; s.Hotkeys = false;
        var back = State.Load(s.Save());
        Check("Pro-Werte speichern und laden", back.Save() == s.Save() && back.Keys[30] == "FF0000" && back.Tuned("plasma").Back && back.Rules.Length == 2 && back.Extra.Length == 12 && !back.Hotkeys && back.Idle == 10);
        var bad = State.Load("eigene=quatsch,,,\nfeinschliff=plasma:9999/0/0,fest:1,x\ntasten=a:b,-1:FF0000,99999:FF0000,3:FF00\nmeine_szenen=;x|A;FFB891 - quatsch 1 1|ohne\nprogramme=..\\x.exe;zocken|a.exe;|b\nwechsel=9999\nleerlauf=-4");
        Check("kaputte Pro-Werte schaden nicht", bad.Save() == new State().Save());
    }

    static void Rules()
    {
        var s = new State();
        s.Apply("5C9DFF - welle 40 70");
        string mine = s.Capture(), rule = s.Scenes[4];
        s.Apply(rule);
        s.Brightness = 0.3;
        var off = s.Copy();
        off.On = false;
        s.Return(rule, mine, true);
        off.Return(rule, mine, true);
        Check("nach der Programmregel altes Licht", s.Capture() == mine && s.On);
        Check("währenddessen ausgeschaltet: altes Licht, aber aus", off.Capture() == mine && !off.On);
        s.Apply(rule);
        s.Return(rule, mine, false);
        Check("war es vorher aus, ist es wieder aus", s.Capture() == mine && !s.On);
        s.Apply("00FF00 - fest 50 100");
        s.Return(rule, mine, true);
        s.Return(null, mine, true);
        Check("selbst Eingestelltes bleibt", s.Capture() == "00FF00 - fest 50 100");
    }

    static void Backups()
    {
        string good = new State().Save();
        Check("eigene Sicherung gilt", State.IsBackup(good));
        Check("leere, abgeschnittene und fremde Dateien gelten nicht", !new[] { "", new string('\0', 900), "quatsch\n", "meine_szenen=\n", good.TrimEnd() }.Any(State.IsBackup));
        var heat = new Heat { Level = 1, Degrees = 80, Load = 99 };
        heat.Fail();
        heat.Read(99);
        Check("GPU nicht lesbar: keine alten Werte", heat.Degrees == 0 && heat.Load == Values.Missing && heat.Level == 0.5);
    }

    static void Clock()
    {
        var s = new State { Plan = true, PlanOn = 8 * 60, PlanOff = 23 * 60 };
        var day = new DateTime(2026, 12, 25);
        Func<double, double, bool?> due = (from, to) => s.Due(day.AddHours(from), day.AddHours(to));
        Check("Zeitplan schaltet genau einmal", due(7.99, 8) == true && due(8, 8.01) == null && due(22.99, 23.01) == false && due(12, 13) == null);
        Check("Zeitplan nach Standby über Nacht: der letzte Punkt gilt", due(22, 31) == false && due(22, 33) == true);
        s.Plan = false;
        Check("Zeitplan aus: nichts", due(0, 24) == null);
    }

    static void Tones()
    {
        foreach (int tone in new[] { 80, 1000, 6000 })
        {
            var spectrum = new Spectrum();
            for (int k = 0; k < 20; k++) spectrum.Feed(Enumerable.Range(0, 1600).Select(i => (float)(0.3 * Math.Sin(2 * Math.PI * tone * (k * 1600 + i) / 48000))).ToArray(), 48000);
            double want = Math.Log(tone / 45.0) / Math.Log(12000 / 45.0), best = Enumerable.Range(0, 101).Select(i => i / 100.0).OrderByDescending(spectrum.At).First();
            Check("Ton " + tone + " Hz steht an seinem Platz", Math.Abs(best - want) < 0.09 && spectrum.At(best) > 0.8);
        }
    }

    static void Beats()
    {
        var spectrum = new Spectrum();
        int at = 0;
        Func<double, float[]> piece = hold => Enumerable.Range(0, 1584).Select(i => { double t = at++ / 48000.0; return (float)(0.4 * Math.Sin(2 * Math.PI * 60 * t) * (hold > 0 ? 1 : Math.Exp(-(t % 0.5) * 14))); }).ToArray();
        for (int i = 0; i < 303; i++) spectrum.Feed(piece(0), 48000);
        int beats = spectrum.Beats;
        Check("Schläge gezählt (" + beats + " von 20)", beats >= 18 && beats <= 21);
        for (int i = 0; i < 60; i++) spectrum.Feed(piece(1), 48000);
        beats = spectrum.Beats;
        for (int i = 0; i < 150; i++) spectrum.Feed(piece(1), 48000);
        Check("Dauerton ist kein Takt", spectrum.Beats == beats && spectrum.Past(1) > 0.5);
    }

    const string Shooter = "{\"provider\":{\"steamid\":\"7\"},\"map\":{\"phase\":\"live\"},\"round\":{\"phase\":\"live\"BOMB},\"player\":{\"steamid\":\"WHO\",\"team\":\"CT\",\"activity\":\"playing\",\"state\":{\"health\":HP,\"flashed\":0,\"burning\":0,\"round_kills\":KILLS},\"weapons\":{\"weapon_0\":{\"state\":\"holstered\",\"ammo_clip\":1,\"ammo_clip_max\":20},\"weapon_1\":{\"state\":\"active\",\"ammo_clip\":15,\"ammo_clip_max\":30}}}}";
    static string Shot(int hp, int kills = 0, bool bomb = false, string who = "7") { return Shooter.Replace("HP", hp.ToString()).Replace("KILLS", kills.ToString()).Replace("BOMB", bomb ? ",\"bomb\":\"planted\"" : "").Replace("WHO", who); }

    static void Matches()
    {
        var g = Game.Cs2(Shot(40, 2, true));
        Check("CS2: Leben, Magazin, Bombe", g.Alive && Math.Abs(g.Health - 0.4) < 0.001 && g.Fill == 0.5 && g.Kills == 2 && g.Planted && g.Team == "CT");
        Check("CS2: beim Zusehen zählt fremdes Leben nicht", !Game.Cs2(Shot(90, 0, false, "8")).Alive);
        Check("CS2: Menü und Unsinn sind kein Spiel", new[] { "", "{", "[]", "5", "{\"player\":{\"activity\":\"menu\"},\"map\":{}}", "{\"player\":5,\"map\":\"x\"}", new string('[', 5000), "{\"a\":\"\\uZZZZ\"}" }.All(t => Game.Cs2(t) == null));
        var tank = Game.WarThunder("{\"valid\": true, \"army\": \"tank\", \"speed\": 12.0, \"crew_total\": 3.0, \"crew_current\": 1.0}", "");
        Check("War Thunder: Panzer", tank.Alive && Math.Abs(tank.Health - 1 / 3.0) < 0.001 && Math.Abs(tank.Fill - 0.2) < 0.001);
        Check("War Thunder: Flugzeug und Hangar", Game.WarThunder("{\"valid\":true,\"army\":\"air\"}", "{\"valid\":true,\"throttle 1, %\":80}").Fill == 0.8 && Game.WarThunder("{ \"valid\": false }", "") == null);
    }

    static byte[] Dash(double speed, double rpm, int lights = 0, double brake = 0, int gear = 3, int length = 96)
    {
        var p = new byte[length];
        System.Text.Encoding.ASCII.GetBytes("beam").CopyTo(p, 4);
        p[10] = (byte)gear;
        BitConverter.GetBytes((float)speed).CopyTo(p, 12);
        BitConverter.GetBytes((float)rpm).CopyTo(p, 16);
        BitConverter.GetBytes((float)90).CopyTo(p, 24);
        BitConverter.GetBytes(lights).CopyTo(p, 44);
        BitConverter.GetBytes((float)brake).CopyTo(p, 52);
        return p;
    }

    static void Rides()
    {
        var car = Game.Beam(Dash(30, 7000, 32 | 1), null, 9);
        Check("BeamNG: Drehzahl, Blinker, Schaltlicht", car.Alive && car.Extra == 1 && car.Left && !car.Right && car.Shift && Math.Abs(car.Fill - 30 / 69.0) < 0.001);
        Check("BeamNG: Aufprall zählt, Bremsen nicht", Game.Beam(Dash(10, 3000), car, 0.05).Hits == 1 && Game.Beam(Dash(28, 3000, 0, 1), car, 0.05).Hits == 0 && Game.Beam(Dash(0, 0), car, 3).Hits == 0);
        Check("BeamNG: Rückwärtsgang, Motor aus", Game.Beam(Dash(-3, 900, 0, 0, 0), car, 0.05).Reverse && !Game.Beam(Dash(0, 0, 512), car, 0.05).Alive);
        Check("BeamNG: fremde und kaputte Pakete", Game.Beam(new byte[0], null, 9) == null && Game.Beam(new byte[96], null, 9) == null && Game.Beam(Dash(double.NaN, double.PositiveInfinity), null, 9).Fill == 0);
        var m = Game.Minecraft("{\"spiel\":\"minecraft\",\"leben\":0.35,\"hunger\":0.8,\"luft\":1,\"licht\":0.2,\"level\":7,\"welt\":\"nether\",\"feuer\":true,\"wasser\":false}");
        Check("Minecraft: Leben, Welt, Feuer", m.Alive && m.Health == 0.35 && m.Fill == 0.8 && m.Level == 7 && m.World == "nether" && m.Burn == 1 && !m.Wet);
        Check("Minecraft: Menü und Unsinn", new[] { "{\"spiel\":\"minecraft\"}", "{", "{}", "{\"leben\":1}" }.All(t => Game.Minecraft(t) == null));
        string sky = "{\"valid\":true,\"throttle 1, %\":110,\"H, m\":100,\"Vy, m/s\":-40,\"Mfuel, kg\":5,\"Mfuel0, kg\":100,\"Ny\":8}";
        var plane = Game.WarThunder("{\"valid\":true,\"army\":\"air\"}", sky);
        Check("War Thunder: Nachbrenner, Boden, Sprit, Belastung", plane.Kind == "flug" && plane.Burn == 1 && plane.Hot && plane.Reload && plane.Smoke);
        Check("War Thunder: Ausgang", Game.Outcome("{\"status\":\"success\"}") == "sieg" && Game.Outcome("{\"status\":\"fail\"}") == "niederlage" && Game.Outcome("{\"status\":\"running\"}") == "" && Game.Outcome("x") == "");
        Check("CS2: Rundenende", Game.Cs2(Shot(50).Replace("\"phase\":\"live\"}", "\"phase\":\"over\",\"win_team\":\"CT\"}")).Cue == "sieg" && Game.Cs2(Shot(50).Replace("\"round\":{", "\"round\":{\"bomb\":\"exploded\",")).Cue == "explosion");
        string fight = Shot(50).Replace("\"phase\":\"live\"}", "\"phase\":\"freezetime\"}").Replace("\"state\":\"active\",", "\"state\":\"active\",\"name\":\"weapon_molotov\",\"type\":\"Grenade\",").Replace("\"weapons\":", "\"match_stats\":{\"assists\":3,\"mvps\":2},\"weapons\":");
        var buy = Game.Cs2(fight);
        Check("CS2: Waffe in der Hand, Vorlagen, Sterne", buy.Own && buy.Hand == "brand" && buy.Clip == 15 && buy.Assists == 3 && buy.Stars == 2);
        Check("CS2: Zuschauer schießt und punktet nicht", !Game.Cs2(Shot(90, 0, false, "8")).Own);
        Func<string, int, int, string> end = (phase, ct, t) => Game.Cs2(Shot(50).Replace("\"map\":{\"phase\":\"live\"}", "\"map\":{\"phase\":\"" + phase + "\",\"team_ct\":{\"score\":" + ct + "},\"team_t\":{\"score\":" + t + "}}")).Cue;
        Check("CS2: Spielende und Halbzeit", end("gameover", 13, 5) == "matchsieg" && end("gameover", 5, 13) == "matchniederlage" && end("gameover", 12, 12) == "" && end("intermission", 6, 6) == "halbzeit" && end("live", 6, 6) == "");
        var landing = Game.WarThunder("{\"valid\":true,\"army\":\"air\"}", "{\"valid\":true,\"TAS, km/h\":250,\"gear, %\":100,\"AoA, deg\":25,\"M\":1.02}");
        Check("War Thunder: Landung, Abriss, Mach", landing.Landing && landing.Stall && landing.Mach == 1.02 && !Game.WarThunder("{\"valid\":true,\"army\":\"air\"}", "{\"valid\":true,\"TAS, km/h\":0,\"gear, %\":100}").Landing);
        var skid = Game.Beam(Dash(20, 3000, 1024 | 4 | 2), null, 9);
        Check("BeamNG: Regelung, Handbremse, Fernlicht", skid.Slip && skid.Parked && skid.HighBeam && !car.Slip && !car.Parked && !car.HighBeam);
        bool fine = true;
        for (int k = 0; k < Game.Samples.Length; k++)
            for (double t = 0; t < Game.SampleTime(k); t += 0.1)
                foreach (double strong in new[] { 0, 0.5, 1 })
                {
                    var scene = Fx.Demo(new Rgb(1, 0.5, 0.3), new Rgb(0.2, 0.1, 0.9), 0.8, t);
                    scene.Bright = strong;
                    scene.Shown *= strong;
                    scene.Partner *= strong;
                    var g = scene.Play.Now = Game.Sample(k, t);
                    scene.Play.Health = g.Health; scene.Play.Fill = g.Fill; scene.Play.Extra = g.Extra; scene.Play.Light = g.Light; scene.Play.Ease(g, 99);
                    scene.Play.CueAge = t % 2; scene.Play.Hurt = t % 1; scene.Play.Punch = t % 0.7; scene.Play.Head = t % 0.9; scene.Play.Fall = t % 0.8;
                    scene.Play.Fire = t % 0.6; scene.Play.Heal = t % 0.5; scene.Play.Spawn = t % 0.4; scene.Play.Assist = t % 0.3; scene.Play.Star = t % 1; scene.Play.Portal = t % 0.9; scene.Play.Boom = t % 0.8;
                    for (int i = 0; i < 44; i++)
                    {
                        var c = Fx.Lamp("spiel", scene, Tune.Plain, i % 8 / 7.0, i / 8 / 5.0, i > 40, i > 40 ? 1 + i % 2 : i % 2 * 3, i);
                        fine &= c.R >= 0 && c.G >= 0 && c.B >= 0 && c.Max <= Math.Max(strong * 1.6, 0.0001) && !float.IsNaN(c.R + c.G + c.B);
                    }
                }
        Check("alle Spielarten im Rahmen", fine);
        Action<string, Game, Func<Rgb, bool>> covers = (name, state, right) =>
        {
            int good = 0, all = 0;
            for (double t = 0; t < 4; t += 0.07)
            {
                var scene = Fx.Demo(new Rgb(0.2, 0.4, 1), new Rgb(0.1, 1, 0.3), 0.8, t);
                scene.Play.Now = state;
                scene.Play.Ease(state, 99);
                for (int k = 0; k < 4; k++)
                    for (int i = 0; i < (k == 1 || k == 2 ? 1 : 24); i++, all++)
                        if (right(Fx.Lamp("spiel", scene, Tune.Plain, i % 8 / 7.0, i / 8 / 2.0, k == 1 || k == 2, k, i))) good++;
            }
            Check(name + " auf allen Lampen (" + good + " von " + all + ")", good == all);
        };
        foreach (string kind in new[] { "schuetze", "block" })
            covers("Feuer in " + kind, new Game { Kind = kind, Alive = true, Health = 1, Fill = 1, Burn = 1 }, c => c.R > 0.25 && c.R > c.G * 1.2 && c.R > c.B * 3);
        covers("Lava", new Game { Kind = "block", Alive = true, Health = 1, Burn = 1, Lava = true }, c => c.R > 0.6 && c.B < 0.1);
        covers("Frost", new Game { Kind = "block", Alive = true, Health = 1, Frost = 1 }, c => c.B > 0.7 && c.B > c.R);
        covers("Gift", new Game { Kind = "block", Alive = true, Health = 1, Poison = true }, c => c.G > c.R && c.G > c.B * 2);
        covers("Verdorren", new Game { Kind = "block", Alive = true, Health = 1, Wither = true }, c => c.Max < 0.6);
        var ember = new Play();
        var burning = new Game { Alive = true, Burn = 1 };
        ember.Ease(burning, 0.03);
        bool lit = ember.Burn == 1, glows = ember.Ease(new Game { Alive = true }, 0.4) && ember.Burn > 0.5;
        for (int i = 0; i < 30; i++) ember.Ease(new Game { Alive = true }, 0.066);
        Check("Feuer fängt sofort, glüht nach und geht aus", lit && glows && ember.Burn == 0 && !ember.Ease(new Game { Alive = true }, 0.066));
        var sick = Game.Minecraft("{\"spiel\":\"minecraft\",\"leben\":1,\"lava\":true,\"gift\":true,\"wither\":true,\"frost\":0.5}");
        Check("Minecraft: Lava, Gift, Verdorren, Frost", sick.Lava && sick.Poison && sick.Wither && sick.Frost == 0.5);
    }

    static void Looks()
    {
        var screen = new Screen();
        var grey = new Rgb(0.2, 0.2, 0.2);
        Func<int, int, bool> rim = (x, y) => x == 0 || x == 15 || y == 0 || y == 8;
        for (int i = 0; i < 20; i++) screen.Feed((x, y) => grey, 0.1);
        Check("ruhiges Bild ist kein Treffer", screen.Hurt == 0 && !screen.Blind);
        screen.Feed((x, y) => new Rgb(0.8, 0.1, 0.05), 0.1);
        Check("alles rot ist kein Treffer", screen.Hurt == 0);
        screen.Feed((x, y) => rim(x, y) ? new Rgb(0.7, 0.05, 0.05) : grey, 0.1);
        Check("roter Rand ist ein Treffer", screen.Hurt > 0.9);
        for (int i = 0; i < 60; i++) screen.Feed((x, y) => rim(x, y) ? new Rgb(0.7, 0.05, 0.05) : grey, 0.1);
        Check("roter Rand als Dauerzustand klingt ab", screen.Hurt == 0);
        for (int i = 0; i < 50; i++) screen.Feed((x, y) => new Rgb(), 0.1);
        Check("lange schwarz: nichts zu sehen", screen.Blind);
        screen.Feed((x, y) => grey, 0.1);
        Check("Bild wieder da", !screen.Blind);
        for (int i = 0; i < 80; i++) screen.Feed((x, y) => new Rgb(0.1, 0.1, 0.1), 0.1);
        double night = screen.Gain;
        for (int i = 0; i < 10; i++) screen.Feed((x, y) => new Rgb(1, 1, 1), 0.1);
        Check("dunkles Spiel wird heller, helles nicht", night > 3.5 && night <= 4 && screen.Gain < 1.1);
    }

    static void BeamFile()
    {
        foreach (string text in new[] { "{\n  \"a\":1,\n  \"b\":\"x, }\"\n}\n", "{\n  \"a\":{\"c\":2}\n}", "{\n}\n" })
        {
            string on = Games.BeamSettings(text, true);
            var read = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(on);
            Check("BeamNG-Datei an und zurück", (bool)read["protocols_outgauge_enabled"] && (int)read["protocols_outgauge_port"] == Games.Port && Games.BeamSettings(on, true) == on && Games.BeamSettings(on, false) == text);
        }
        string theirs = "{\"protocols_outgauge_enabled\":true,\"protocols_outgauge_port\":4444}";
        Check("fremder Empfänger bleibt", Games.BeamSettings(theirs, true) == theirs && Games.BeamSettings(theirs, false) == theirs);
        string sorted = "{\n  \"a\":1,\n  \"protocols_outgauge_address\":\"127.0.0.1\",\n  \"protocols_outgauge_enabled\":true,\n  \"protocols_outgauge_port\":" + Games.Port + "\n}\n";
        Check("BeamNG-Datei umsortiert zurück", new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(Games.BeamSettings(sorted, false)).Count == 1);
    }

    static void Radio()
    {
        Game got = null;
        var games = new Games(g => got = g, "http://127.0.0.1:12778/", 12777);
        games.Listen(true, false);
        using (var udp = new System.Net.Sockets.UdpClient())
        {
            Action<byte[]> send = p => { udp.Send(p, p.Length, "127.0.0.1", 12777); System.Threading.Thread.Sleep(250); };
            send(new byte[] { 1, 2, 3 });
            Check("fremde Pakete zählen nicht", got == null);
            send(Dash(30, 3000));
            Check("BeamNG-Paket kommt an", got != null && got.Name == "BEAMNG");
            games.Mute(new[] { "BEAMNG" });
            Check("stummes Spiel gibt das Licht ab", got == null);
            games.Mute(new string[0]);
            System.Threading.Thread.Sleep(5500);
            Check("meldet sich nichts mehr, ist das Spiel zu", got == null);
            send(System.Text.Encoding.UTF8.GetBytes("{\"spiel\":\"minecraft\",\"leben\":1}"));
            Check("Minecraft-Paket kommt an", got != null && got.Name == "MINECRAFT");
        }
        games.Preview();
        System.Threading.Thread.Sleep(300);
        Check("Vorschau hat Vorrang", got != null && got.Name == "VORSCHAU" && games.Sampling == "CS2");
        games.Listen(false, false);
        System.Threading.Thread.Sleep(200);
        Check("aus beendet auch die Vorschau", got == null && games.Sampling == "");
        Check("Spiele gefunden (" + Library.Names.Length + ")", Library.Names.Contains("ROBLOX") && !Library.Names.Any(n => n.Contains("OBS") || n.Contains("SOUNDPAD")) && Library.Find("javaw", "Editor") == "" && Library.Find("javaw", "Minecraft 1.21.11") == "MINECRAFT");
        Console.WriteLine("      " + string.Join(", ", Library.Names));
    }

    static void Balance()
    {
        var board = new FakeBoard(true);
        board.TryConnect();
        board.Fill("ff6644");
        board.Update(0);
        string plain = board.Log.Last(l => l.StartsWith("feature"));
        board.Log.Clear();
        board.Left.Gain = new Rgb(1, 0.5, 1);
        board.Update(0.1);
        string tinted = board.Log.Last(l => l.StartsWith("feature"));
        Check("Farbabgleich trifft nur seinen Kanal", plain != tinted && tinted.Contains("ff3344ff6644") && plain.Contains("ff6644ff6644"));
        var s = new State();
        s.Gains[4] = 0.75;
        s.Games = false;
        s.Mute = new[] { "RUST", "THE ESCAPISTS 2" };
        var back = State.Load(s.Save());
        Check("Abgleich und Spiele-Schalter gespeichert", back.Gains[4] == 0.75 && !back.Games && back.Mute.Length == 2 && back.Save() == s.Save());
        Check("kaputter Abgleich schadet nicht", State.Load("abgleich=0,1,1,1,1,1,1,1,1,1,1,1").Gains.All(v => v == 1) && State.Load("abgleich=NaN,x").Gains.All(v => v == 1));
    }

    static void Day()
    {
        Values.Load(new[] { "1;1;1;1;1", "9000;50;-1;40;30", "quatsch", "9001;999;1;1;1", "8999;1;1;1;1", "9100;10;20;30;40", "20000;1;1;1;1" }, 9200);
        Check("Verlauf liest nur Brauchbares der letzten 24 Stunden", Values.History.Length == 2 && Values.History[0][2] == Values.Missing);
        Values.Add(9200 + 1300, new[] { 1, 2, 3, 4 });
        Check("Altes fällt heraus", Values.History.Length == 2 && Values.History[1][4] == 4);
        Values.Now();
        System.Threading.Thread.Sleep(300);
        int[] now = Values.Now();
        Check("Messwerte lesbar (" + string.Join(", ", now) + ")", now[0] >= 0 && now[0] <= 100 && now[3] > 0 && now[3] <= 100);
    }

    static void Playing()
    {
        var engine = new Engine(new State(), false);
        Action<int> wait = System.Threading.Thread.Sleep;
        Func<int, Rgb> lamp = k => engine.Channels[k].Colors[0];
        engine.Rest(true);
        engine.Play(Game.Cs2(Shot(100)));
        wait(1500);
        Check("Spiel-Licht läuft trotz Ruhe", engine.Gaming == "CS2" && lamp(1).B > lamp(1).R * 3 && Math.Abs(lamp(2).R - 1) < 0.02);
        int frames = engine.Frame;
        wait(300);
        Check("passiert nichts, wird nichts gerechnet", engine.Frame == frames);
        engine.Play(Game.Cs2(Shot(10)));
        wait(1600);
        var told = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(engine.Report());
        Check("Stand nennt Spiel, Leben und Farben", (string)told["spiel"] == "CS2" && Convert.ToInt32(told["leben"]) == 10 && ((ArrayList)told["farben"]).Count == 4 && (string)told["effekt"] == "fest");
        Check("wenig Leben ist rot", lamp(2).R > 0.9 && lamp(2).G < 0.1);
        engine.Play(Game.Cs2(Shot(100, 0, true)));
        wait(500);
        float high = 0, low = 9;
        for (int i = 0; i < 30; i++) { wait(50); high = Math.Max(high, lamp(2).G); low = Math.Min(low, lamp(2).G); }
        Check("Bombe pocht", high > low + 0.15);
        string burst = Shot(100);
        engine.Play(Game.Cs2(burst));
        wait(1500);
        float calm = lamp(1).R;
        engine.Play(Game.Cs2(burst.Replace("\"ammo_clip\":15", "\"ammo_clip\":14")));
        wait(90);
        Check("Schuss leuchtet auf", lamp(1).R > calm + 0.1);
        wait(1200);
        Check("und klingt ab", Math.Abs(lamp(1).R - calm) < 0.02);
        engine.Play(Game.Cs2(burst));
        wait(90);
        Check("volles Magazin ist kein Schuss", Math.Abs(lamp(1).R - calm) < 0.02);
        engine.Play(Game.Cs2(Shot(0)));
        wait(1500);
        Check("nach dem Tod fast dunkel", lamp(0).Max < 0.3);
        engine.Play(null);
        wait(1200);
        Check("Spiel zu: altes Licht", engine.Gaming == "" && Math.Abs(lamp(1).R - 1) < 0.02 && Math.Abs(lamp(0).R - 1) < 0.02);
        engine.Change(s => s.Games = false);
        engine.Play(Game.Cs2(Shot(10)));
        wait(600);
        Check("Schalter aus: Spiel ändert nichts", engine.Gaming == "" && Math.Abs(lamp(2).R - 1) < 0.02 && lamp(2).G > 0.3);
        engine.Stop(false);
    }

    static void Server()
    {
        const string address = "http://127.0.0.1:12779/";
        Game got = null;
        int calls = 0;
        var games = new Games(g => { got = g; calls++; }, address, 12776);
        games.Listen(true, false);
        using (var web = new System.Net.WebClient { Proxy = null })
        {
            web.UploadString(address, Shot(55));
            System.Threading.Thread.Sleep(200);
            Check("CS2-Meldung kommt an", got != null && Math.Abs(got.Health - 0.55) < 0.001);
            int before = calls;
            web.DownloadString(address);
            web.UploadString(address, new string('x', 100000));
            System.Threading.Thread.Sleep(200);
            Check("zu Großes und Leeres wird ignoriert", calls == before);
            games.Report = () => "{\"an\":true}";
            Check("Stand für das Stream Deck", web.DownloadString(address + "stand") == "{\"an\":true}" && web.DownloadString(address) == "");
        }
        games.Listen(false, false);
        using (var web = new System.Net.WebClient { Proxy = null })
        {
            web.UploadString(address, Shot(20));
            System.Threading.Thread.Sleep(200);
            Check("aus bekommt kein Spiel das Licht, der Stand bleibt lesbar", got == null && web.DownloadString(address + "stand") == "{\"an\":true}");
        }
        games.Listen(true, false);
        using (var web = new System.Net.WebClient { Proxy = null }) web.UploadString(address, Shot(20));
        System.Threading.Thread.Sleep(200);
        Check("wieder an geht", got != null);
        games.Listen(false, false);
    }

    static void Ranges(int part)
    {
        var engine = new Engine(new State(), false);
        System.Threading.Thread.Sleep(700);
        foreach (string effect in State.Effects.Where((e, i) => i % 3 == part))
        {
            engine.Change(s => s.Effect = effect);
            bool legal = true;
            float low = 9, high = 0;
            for (int i = 0; i < 25; i++)
            {
                System.Threading.Thread.Sleep(20);
                foreach (var x in engine.Channels.SelectMany(c => c.Colors))
                {
                    legal &= x.R >= 0 && x.G >= 0 && x.B >= 0 && x.Max <= 1.06 && !float.IsNaN(x.R + x.G + x.B);
                    low = Math.Min(low, x.Max);
                    high = Math.Max(high, x.Max);
                }
            }
            Check(effect + ": Werte im Rahmen (" + low.ToString("0.00") + " bis " + high.ToString("0.00") + ")", legal);
        }
        engine.Stop(false);
    }

    static void Extras()
    {
        var engine = new Engine(new State(), false);
        Func<int, float> top = k => engine.Channels[k].Colors.Max(x => x.Max);
        Action<int> wait = System.Threading.Thread.Sleep;
        engine.Change(s => s.Levels[3] = 0.5);
        wait(700);
        Check("Kanalstärke dimmt nur ihren Kanal", Math.Abs(top(3) - Rgb.Linear(0.5)) < 0.01 && top(0) > 0.99);
        engine.Change(s => { s.Effect = "verlauf"; s.PickSecond("0000FF"); });
        wait(900);
        var pc = engine.Channels[0].Colors;
        Check("Verlauf: Ring ohne Kante", Math.Abs(pc[0].R - pc[59].R) < 0.02 && pc[30].R < 0.05 && pc[0].R > 0.95);
        int frames = engine.Frame;
        wait(200);
        Check("Verlauf: danach wird nichts mehr gerechnet", engine.Frame == frames);
        engine.Away(true);
        wait(500);
        Check("Sperre ohne Schalter: Licht bleibt", top(0) > 0.9);
        engine.Change(s => s.Lock = true);
        wait(600);
        Check("Sperre mit Schalter: dunkel, aber nicht ausgeschaltet", top(0) == 0 && engine.State.On);
        engine.Away(false);
        wait(600);
        Check("entsperrt: wieder hell", top(0) > 0.9);
        engine.Doze(true);
        wait(600);
        Check("Leerlauf: dunkel", top(0) == 0);
        engine.Doze(false);
        engine.Change(s => { s.Effect = "fest"; s.Own[0] = "welle"; });
        wait(900);
        var ring = engine.Channels[0].Colors;
        Check("Kanal mit eigenem Effekt, der Rest bleibt fest", ring.Any(c => c.B > 0.3) && Math.Abs(engine.Channels[1].Colors[0].R - 1) < 0.01);
        engine.Change(s => { s.Own[0] = ""; s.Own[3] = "tippen"; });
        engine.Channels[3].Keys = new[] { 4 };
        wait(900);
        float before = top(3);
        bool listening = engine.Listening;
        engine.Press(4);
        wait(120);
        Check("Tastendruck leuchtet auf", listening && top(3) > before * 2);
        engine.Rest(true);
        Check("im Spiel hört niemand auf Tasten", !engine.Listening);
        engine.Rest(false);
        engine.Change(s => s.Own[3] = "");
        wait(900);
        engine.Flash("0000FF");
        wait(350);
        Check("Meldung leuchtet auf", engine.Channels[0].Colors[0].B > 0.7 && engine.Channels[0].Colors[0].R < 0.5);
        wait(1400);
        Check("danach alte Farbe", Math.Abs(engine.Channels[0].Colors[0].R - 1) < 0.01);
        engine.Nap(0.05);
        wait(2600);
        float dim = top(0);
        Check("Schlummer dimmt (" + dim.ToString("0.00") + ")", dim > 0 && dim < 0.8);
        wait(1900);
        Check("Schlummer schaltet aus und ist vorbei", top(0) == 0 && !engine.State.On && engine.Napping == 0);
        engine.Change(s => s.On = true);
        wait(600);
        Check("nach dem Schlummer wieder volle Helligkeit", top(0) > 0.99);
        engine.Nap(30);
        engine.Nap(0);
        Check("Schlummer lässt sich abbrechen", engine.Napping == 0);
        engine.Stop(false);
    }

    static void Effects()
    {
        var engine = new Engine(new State(), false);
        Func<Channel, float> top = c => c.Colors.Max(x => x.Max);
        System.Threading.Thread.Sleep(700);
        var want = State.Parse("FFB891");
        Check("fest: überall dieselbe Farbe", engine.Channels.All(c => c.Colors.All(x => Math.Abs(x.R - want.R) < 0.01 && Math.Abs(x.G - want.G) < 0.01 && Math.Abs(x.B - want.B) < 0.01)));
        int frames = engine.Frame;
        System.Threading.Thread.Sleep(300);
        Check("fest: danach wird nichts mehr gerechnet", engine.Frame == frames);
        bool fine = true;
        foreach (string effect in State.Effects)
            foreach (var tune in new[] { Tune.Plain, new Tune { Size = 0.3, Back = true }, new Tune { Size = 3, Floor = 0.6 } })
                for (int t = 0; t < 40; t++)
                {
                    var demo = Fx.Demo(want, new Rgb(0.2, 0.1, 0.9), 0.8, t * 0.37);
                    for (int i = 0; i < 40; i++)
                    {
                        var c = Fx.Lamp(effect, demo, tune, i % 8 / 7.0, i / 8 / 4.0, false, i % 2 * 3, i);
                        if (c.R >= 0 && c.G >= 0 && c.B >= 0 && c.Max <= 1.2 && !float.IsNaN(c.R + c.G + c.B)) continue;
                        if (fine) Console.WriteLine("      " + effect + " " + tune.Save() + " " + c.R + " " + c.G + " " + c.B);
                        fine = false;
                    }
                }
        Check("alle Effekte mit Feinschliff im Rahmen", fine);
        engine.Change(s => { s.Effect = "welle"; s.Channels[0] = false; });
        System.Threading.Thread.Sleep(500);
        Check("Kanal aus, die anderen bleiben an", top(engine.Channels[0]) == 0 && top(engine.Channels[3]) > 0.2);
        frames = engine.Frame;
        engine.Rest(true);
        System.Threading.Thread.Sleep(800);
        int resting = engine.Frame;
        System.Threading.Thread.Sleep(300);
        Check("Ruhe im Spiel: Licht steht, nichts wird gerechnet", engine.Frame == resting && top(engine.Channels[3]) > 0.2);
        engine.Rest(false);
        System.Threading.Thread.Sleep(200);
        Check("danach geht es weiter", engine.Frame > resting + 2);
        engine.Stop(true);
        Check("Windows fährt herunter: alles dunkel", engine.Channels.All(c => top(c) == 0));
    }

    static bool Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return true; }
        return false;
    }

    static IEnumerable<string> Reference(string name)
    {
        foreach (Dictionary<string, object> p in (ArrayList)reference[name])
        {
            if ((string)p["art"] == "pause") { yield return "pause " + p["ms"]; continue; }
            if ((string)p["art"] == "read") continue;
            var data = new byte[(int)p["laenge"]];
            Bytes((string)p["daten"]).CopyTo(data, 0);
            yield return p["art"] + " " + Hex(data);
        }
    }

    static void Same(string name, IEnumerable<string> have, IEnumerable<string> want)
    {
        bool ok = have.SequenceEqual(want);
        Check(name, ok);
        if (ok) return;
        foreach (string s in have) Console.WriteLine("      ist  " + s.Substring(0, Math.Min(120, s.Length)));
        foreach (string s in want) Console.WriteLine("      soll " + s.Substring(0, Math.Min(120, s.Length)));
    }

    static void Check(string name, bool ok)
    {
        Console.WriteLine((ok ? "ok    " : "FEHLT ") + name);
        if (!ok) System.Threading.Interlocked.Increment(ref failed);
    }

    static T Json<T>(string file)
    {
        return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<T>(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\tests", file)));
    }

    public static string Hex(byte[] data) { return BitConverter.ToString(data).Replace("-", "").ToLowerInvariant(); }

    static byte[] Bytes(string hex) { return Enumerable.Range(0, hex.Length / 2).Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16)).ToArray(); }
}

class FakeLine : ILine
{
    public readonly List<string> Log;
    readonly Action<byte[]> read;
    public FakeLine(List<string> log, Action<byte[]> read) { Log = log; this.read = read; }
    public void Feature(byte[] report) { Log.Add("feature " + Pruefung.Hex(report)); }
    public void Output(byte[] report) { Log.Add("output " + Pruefung.Hex(report)); }
    public void Read(byte[] report) { read(report); }
    public void Dispose() { }
}

class FakeBoard : Board
{
    public readonly List<string> Log = new List<string>();
    readonly bool active;
    readonly Channel[] channels;
    public Channel Left { get { return channels[1]; } }

    public FakeBoard(bool active) : this(active, new[] { new Channel("", 60, 2), new Channel("", 1), new Channel("", 1) }) { }
    FakeBoard(bool active, Channel[] c) : base(c[0], c[1], c[2]) { this.active = active; channels = c; }

    public void Fill(string hex, string second = null)
    {
        foreach (var c in channels)
            for (int i = 0; i < c.Colors.Length; i++)
            {
                int v = Convert.ToInt32(second != null && i >= 60 ? second : hex, 16);
                c.Colors[i] = Wire((v >> 16) / 255.0, (v >> 8 & 255) / 255.0, (v & 255) / 255.0, Board.White);
            }
    }

    public static Rgb Wire(double r, double g, double b, Rgb white)
    {
        var c = new Rgb(r / white.R, g / white.G, b / white.B);
        double max = Math.Max(r, Math.Max(g, b));
        return c.Max > 0 ? c * (max / c.Max) : c;
    }

    protected override ILine Connect() { return new FakeLine(Log, r => { if (active) r[31] = r[42] = r[74] = 0x25; }); }
    protected override void Pause(int ms) { Log.Add("pause " + ms); }
}

class FakeKeyboard : Keyboard
{
    public readonly List<string> Log = new List<string>();
    readonly List<Dictionary<string, object>> lamps;
    int next;

    public FakeKeyboard(Channel channel, List<Dictionary<string, object>> lamps) : base(channel) { this.lamps = lamps; }

    protected override ILine Connect()
    {
        return new FakeLine(Log, r =>
        {
            if (r[0] == 1)
            {
                BitConverter.GetBytes((ushort)lamps.Count).CopyTo(r, 1);
                BitConverter.GetBytes(340000).CopyTo(r, 3);
                BitConverter.GetBytes(140000).CopyTo(r, 7);
                return;
            }
            var lamp = lamps[next++];
            BitConverter.GetBytes((ushort)(int)lamp["id"]).CopyTo(r, 1);
            BitConverter.GetBytes((int)lamp["x"]).CopyTo(r, 3);
            BitConverter.GetBytes((int)lamp["y"]).CopyTo(r, 7);
            r[27] = (byte)(int)((ArrayList)lamp["stufen"])[4];
        });
    }
}
