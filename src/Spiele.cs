using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

sealed class Game
{
    public string Name = "", Kind = "schuetze", Team = "";
    public bool Alive, Planted, Reload, Smoke, Left, Right, Brake, Reverse, Hot, Wet, Shift;
    public double Health, Fill, Extra, Flash, Burn;
    public bool Lava, Poison, Wither;
    public double Frost;
    public double Light = 1;
    public string World = "";
    public int Kills, Heads, Hits, Level, Assists, Stars;
    public bool Own, Freeze;
    public string Hand = "", Gun = "";
    public int Clip;
    public bool Slip, Parked, HighBeam, Landing, Stall;
    public double Mach;
    public string Cue = "";
    public IntPtr Window;

    public static Game Cs2(string json)
    {
        var root = Read(json);
        var player = Part(root, "player");
        if (Part(root, "map") == null || player == null || Text(player, "activity") == "menu") return null;
        var state = Part(player, "state");
        var round = Part(root, "round");
        bool own = Text(player, "steamid") != "" && Text(player, "steamid") == Text(Part(root, "provider"), "steamid");
        string bomb = Text(round, "bomb"), winner = Text(round, "win_team");
        var g = new Game { Name = "CS2", Team = Text(player, "team"), Planted = bomb == "planted" };
        g.Freeze = Text(round, "phase") == "freezetime";
        var map = Part(root, "map");
        string phase = Text(map, "phase");
        double ours = Number(Part(map, g.Team == "CT" ? "team_ct" : "team_t"), "score"), theirs = Number(Part(map, g.Team == "CT" ? "team_t" : "team_ct"), "score");
        if (phase == "gameover") g.Cue = g.Team == "" || ours == theirs ? "" : ours > theirs ? "matchsieg" : "matchniederlage";
        else if (phase == "intermission") g.Cue = "halbzeit";
        else if (bomb == "exploded") g.Cue = "explosion";
        else if (bomb == "defused") g.Cue = "entschärft";
        else if (winner != "" && g.Team != "") g.Cue = winner == g.Team ? "sieg" : "niederlage";
        if (!own || state == null) return g;
        g.Health = Unit(Number(state, "health") / 100);
        g.Alive = g.Health > 0;
        g.Flash = Unit(Number(state, "flashed") / 255);
        g.Burn = Unit(Number(state, "burning") / 255);
        g.Smoke = Number(state, "smoked") > 100;
        g.Own = true;
        var stats = Part(player, "match_stats");
        g.Assists = (int)Number(stats, "assists");
        g.Stars = (int)Number(stats, "mvps");
        g.Kills = (int)Number(state, "round_kills");
        g.Heads = (int)Number(state, "round_killhs");
        g.Fill = 1;
        var weapons = Part(player, "weapons");
        if (weapons != null)
        {
            var active = weapons.Values.OfType<Dictionary<string, object>>().FirstOrDefault(w => Text(w, "state") != "holstered");
            g.Gun = Text(active, "name");
            g.Clip = (int)Number(active, "ammo_clip");
            g.Hand = Held(g.Gun, Text(active, "type"));
            foreach (var w in weapons.Values.OfType<Dictionary<string, object>>().Where(w => Text(w, "state") != "holstered" && Number(w, "ammo_clip_max") > 0))
            {
                g.Fill = Unit(Number(w, "ammo_clip") / Number(w, "ammo_clip_max"));
                g.Reload = Text(w, "state") == "reloading";
            }
        }
        return g;
    }

    static string Held(string name, string type)
    {
        switch (name)
        {
            case "weapon_molotov": case "weapon_incgrenade": return "brand";
            case "weapon_flashbang": return "blend";
            case "weapon_smokegrenade": return "rauch";
            case "weapon_hegrenade": case "weapon_decoy": return "granate";
            case "weapon_c4": return "bombe";
            case "weapon_taser": return "zeus";
            default: return type == "Knife" ? "messer" : "";
        }
    }

    public static Game WarThunder(string indicators, string flight)
    {
        var i = Read(indicators);
        if (Text(i, "valid") != "True") return null;
        var g = new Game { Name = "WAR THUNDER", Kind = "panzer", Alive = true, Health = 1 };
        if (Text(i, "army") == "tank")
        {
            if (Number(i, "crew_total") > 0) g.Health = Unit(Number(i, "crew_current") / Number(i, "crew_total"));
            g.Alive = g.Health > 0;
            g.Fill = Unit(Math.Abs(Number(i, "speed")) / 60);
            return g;
        }
        var f = Read(flight);
        double throttle = Number(f, "throttle 1, %"), height = Number(f, "H, m"), sink = Number(f, "Vy, m/s");
        g.Kind = "flug";
        g.Fill = Unit(throttle / 100);
        g.Burn = throttle > 100 ? 1 : 0;
        g.Extra = Unit(height / 8000);
        g.Reload = Number(f, "Mfuel0, kg") > 0 && Number(f, "Mfuel, kg") / Number(f, "Mfuel0, kg") < 0.1;
        g.Hot = Get(f, "H, m") != null && sink < -15 && height < -sink * 7;
        g.Smoke = Number(f, "Ny") > 7;
        g.Mach = Number(f, "M");
        bool fast = Number(f, "TAS, km/h") > 60;
        g.Landing = fast && Number(f, "gear, %") > 50;
        g.Stall = fast && Number(f, "AoA, deg") > 20;
        return g;
    }

    public static string Outcome(string mission)
    {
        string status = Text(Read(mission), "status");
        return status == "success" ? "sieg" : status == "fail" ? "niederlage" : "";
    }

    public static Game Beam(byte[] p, Game before, double seconds)
    {
        if (p.Length < 92 || p.Length > 96 || Encoding.ASCII.GetString(p, 4, 4) != "beam") return null;
        Func<int, double> number = at => { float v = BitConverter.ToSingle(p, at); return float.IsNaN(v) || float.IsInfinity(v) ? 0 : v; };
        int lights = BitConverter.ToInt32(p, 44);
        double speed = Math.Abs(number(12)), rpm = Math.Max(0, number(16)), brake = number(52);
        bool off = (lights & 512) != 0;
        var g = new Game { Name = "BEAMNG", Kind = "auto", Health = 1, Raw = speed, Top = Math.Max(before == null ? 5500 : Math.Max(5500, before.Top * 0.9999), Math.Min(20000, rpm)) };
        g.Alive = !off;
        g.Fill = Unit(speed / 69);
        g.Extra = off ? 0 : Unit(rpm / g.Top);
        g.Burn = Unit(number(48));
        g.Brake = brake > 0.05;
        g.Reverse = p[10] == 0;
        g.Left = (lights & 32) != 0;
        g.Right = (lights & 64) != 0;
        g.Shift = (lights & 1) != 0;
        g.Hot = number(24) > 118;
        g.HighBeam = (lights & 2) != 0;
        g.Parked = (lights & 4) != 0;
        g.Slip = !off && (lights & (16 | 1024)) != 0;
        if (before == null) return g;
        g.Hits = before.Hits;
        if (seconds < 0.25 && before.Raw - speed > (brake > 0.3 ? 16 : 7)) g.Hits++;
        return g;
    }
    public double Raw, Top;

    public static Game Minecraft(string json)
    {
        var m = Read(json);
        if (Text(m, "spiel") != "minecraft" || Get(m, "leben") == null) return null;
        var g = new Game { Name = "MINECRAFT", Kind = "block", Health = Unit(Number(m, "leben")), Fill = Unit(Number(m, "hunger")), Extra = Unit(Number(m, "luft")), Light = Unit(Number(m, "licht")), Level = (int)Number(m, "level"), World = Text(m, "welt") };
        g.Alive = g.Health > 0;
        g.Burn = Text(m, "feuer") == "True" ? 1 : 0;
        g.Wet = Text(m, "wasser") == "True";
        g.Lava = Text(m, "lava") == "True";
        g.Poison = Text(m, "gift") == "True";
        g.Wither = Text(m, "wither") == "True";
        g.Frost = Unit(Number(m, "frost"));
        return g;
    }

    public static double SampleTime(int which) { return which == 0 ? 26 : which == 2 ? 16 : which == 3 ? 14 : which == 4 ? 23 : 10; }
    public static readonly string[] Samples = { "CS2", "WAR THUNDER PANZER", "WAR THUNDER FLUG", "BEAMNG", "MINECRAFT", "BILD" };
    public static Game Sample(int which, double t)
    {
        var g = new Game { Name = "VORSCHAU", Alive = true, Health = 1, Fill = 1 };
        switch (which)
        {
            case 0:
                g.Team = "CT";
                g.Health = t < 2 ? 1 : t < 3 ? 0.6 : 0.2;
                g.Fill = t < 4 ? 1 - t % 4 / 4 : 1;
                g.Reload = t > 4 && t < 5.2;
                g.Kills = t > 3.5 ? t > 5.5 ? 2 : 1 : 0;
                g.Heads = t > 5.5 ? 1 : 0;
                g.Planted = t > 6 && t < 8.5;
                g.Cue = t > 8.5 && t < 11 ? "entschärft" : "";
                g.Smoke = t > 11 && t < 12.5;
                g.Burn = t > 12.5 && t < 14 ? 1 : 0;
                g.Own = true;
                g.Gun = "probe";
                g.Clip = t < 4 ? 30 - (int)(t * 7.5) : 30;
                g.Assists = t > 7.3 ? 1 : 0;
                g.Stars = t > 9.8 ? 1 : 0;
                g.Freeze = t > 15 && t < 18;
                if (t > 15) g.Health = 1;
                if (t > 18 && t < 23) g.Hand = new[] { "messer", "brand", "blend", "rauch", "bombe" }[(int)(t - 18)];
                if (t > 23.3) g.Cue = "matchsieg";
                break;
            case 1:
                g.Kind = "panzer";
                g.Fill = 0.5 - 0.5 * Math.Cos(t * 0.9);
                g.Health = t < 3 ? 1 : t < 6 ? 0.67 : 0.33;
                g.Cue = t > 8.5 ? "sieg" : "";
                break;
            case 2:
                g.Kind = "flug";
                g.Fill = Unit(0.3 + t / 5);
                g.Burn = t > 3.5 && t < 6 ? 1 : 0;
                g.Extra = Unit(t < 7 ? t / 8 : 0.9 - (t - 7) / 3.4);
                g.Hot = t > 8 && t < 10;
                g.Mach = t > 5 && t < 7 ? 1.1 : 0.7;
                g.Stall = t > 10 && t < 12;
                g.Landing = t > 12.5;
                break;
            case 3:
                g.Kind = "auto";
                g.Extra = t < 7 ? 0.35 + t % 2.3 / 2.3 * 0.65 : 0.2;
                g.Fill = t < 7 ? t / 9 : 0;
                g.Burn = t < 7 ? 1 : 0;
                g.Shift = t < 7 && t % 2.3 > 2;
                g.Hits = t > 7 ? 1 : 0;
                g.Left = t > 8 && t % 0.7 < 0.35;
                g.Brake = t > 7 && t < 10;
                g.Slip = t > 10 && t < 11.5;
                g.HighBeam = t > 11;
                g.Parked = t > 12.5;
                break;
            case 4:
                g.Kind = "block";
                g.World = t > 7.5 && t < 11.5 ? "nether" : "";
                g.Light = t < 2 ? 1 : 0.25;
                g.Wet = t > 3 && t < 5;
                g.Extra = t > 3 && t < 5 ? 1 - (t - 3) / 2.5 : 1;
                g.Health = t < 5 ? 1 : t < 6 ? 0.55 : t < 7.5 ? 0.2 : 0.8;
                g.Fill = t > 20 ? 0.1 : 0.7;
                g.Level = t > 1.2 ? 1 : 0;
                g.Burn = t > 8.3 && t < 11 ? 1 : 0;
                g.Lava = t > 9.6 && t < 11;
                g.Frost = t > 12 && t < 14.5 ? Unit((t - 12) / 1.6) : 0;
                g.Poison = t > 15 && t < 17;
                g.Wither = t > 17.5 && t < 19.5;
                break;
            default: g.Kind = "bild"; break;
        }
        return g;
    }

    static double Unit(double v) { return Math.Max(0, Math.Min(1, v)); }

    static Dictionary<string, object> Read(string json)
    {
        try { return new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>; }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (FormatException) { return null; }
        catch (OverflowException) { return null; }
    }

    static object Get(Dictionary<string, object> d, string name) { object v; return d != null && d.TryGetValue(name, out v) ? v : null; }
    static Dictionary<string, object> Part(Dictionary<string, object> d, string name) { return Get(d, name) as Dictionary<string, object>; }
    static string Text(Dictionary<string, object> d, string name) { return Convert.ToString(Get(d, name), CultureInfo.InvariantCulture); }
    static double Number(Dictionary<string, object> d, string name) { double v; return double.TryParse(Text(d, name), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) ? v : 0; }
}

static class Library
{
    public static readonly string[] Live = { "CS2", "WAR THUNDER", "BEAMNG", "MINECRAFT" };
    static readonly Regex tools = new Regex("obs studio|soundpad|crosshair|steamworks|steam controller|steamvr|wallpaper|proton|redistributable", RegexOptions.IgnoreCase);
    static readonly Regex helpers = new Regex("launch|support|console|unins|setup|crash|redist|helper|service|easyanticheat|battleye|_be$|eac$|bootstrap|report|cef|viewer|info|elevate|downloader|playgtav", RegexOptions.IgnoreCase);
    static Dictionary<string, string> games = new Dictionary<string, string>();

    public static string[] Names { get { return Live.Concat(games.Values.Where(n => !Live.Contains(n))).Distinct().OrderBy(n => Array.IndexOf(Live, n) < 0).ThenBy(n => n, StringComparer.Ordinal).ToArray(); } }

    public static string Clean(string name)
    {
        string clean = new string(Regex.Replace(name, " (enhanced|remastered)$", "", RegexOptions.IgnoreCase).Where(c => char.IsLetterOrDigit(c) || c == ' ').ToArray()).Trim().ToUpperInvariant();
        return clean.Length > 22 ? clean.Substring(0, 22).Trim() : clean;
    }

    public static void Scan()
    {
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string common in Steam())
            foreach (string folder in Under(common).Where(f => !tools.IsMatch(Path.GetFileName(f))))
                foreach (string part in new[] { folder }.Concat(Under(folder)).Concat(Under(folder).SelectMany(Under)))
                    foreach (string file in Programs(part)) found[Path.GetFileNameWithoutExtension(file)] = Clean(Path.GetFileName(folder));
        found["RobloxPlayerBeta"] = "ROBLOX";
        found["Minecraft.Windows"] = found["javaw"] = found["java"] = "MINECRAFT";
        found["cs2"] = "CS2";
        found["aces"] = "WAR THUNDER";
        found["BeamNG.drive.x64"] = "BEAMNG";
        foreach (string launcher in new[] { "BeamNG.drive", "BeamNG.drive.arm64", "aces-min-cpu" }) found.Remove(launcher);
        games = found;
    }

    public static string Find(string program, string title)
    {
        string name;
        if (!games.TryGetValue(program, out name)) return "";
        if (program.StartsWith("java", StringComparison.OrdinalIgnoreCase) && title.IndexOf("Minecraft", StringComparison.OrdinalIgnoreCase) < 0 && title.IndexOf("Lunar", StringComparison.OrdinalIgnoreCase) < 0) return "";
        return name;
    }

    static string[] Under(string folder) { return Try(() => Directory.GetDirectories(folder)); }
    static string[] Programs(string folder) { return Try(() => Directory.GetFiles(folder, "*.exe")).Where(f => !helpers.IsMatch(Path.GetFileNameWithoutExtension(f))).ToArray(); }

    static string[] Try(Func<string[]> list)
    {
        try { return list(); }
        catch (IOException) { return new string[0]; }
        catch (UnauthorizedAccessException) { return new string[0]; }
    }

    public static string[] Steam()
    {
        string steam = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        string list = steam == null ? "" : Path.Combine(steam, @"steamapps\libraryfolders.vdf");
        if (!File.Exists(list)) return new string[0];
        string text = Try(() => new[] { File.ReadAllText(list) }).FirstOrDefault() ?? "";
        return Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\"").Cast<Match>().Select(m => Path.Combine(m.Groups[1].Value.Replace(@"\\", @"\"), @"steamapps\common")).Where(Directory.Exists).ToArray();
    }
}

sealed class Games
{
    public const string Address = "http://127.0.0.1:12771/";
    public const int Port = 12772;
    const string FileName = "gamestate_integration_lichtzentrum.cfg";
    const int Limit = 65536;
    readonly string address;
    readonly int port;
    readonly Action<Game> show;
    readonly AutoResetEvent bell = new AutoResetEvent(false);
    readonly object desk = new object();
    readonly Dictionary<string, Game> told = new Dictionary<string, Game>();
    readonly Dictionary<string, int> heard = new Dictionary<string, int>();
    HttpListener listener;
    volatile bool listens;
    UdpClient radio;
    volatile int round;
    volatile string[] muted = new string[0];
    string front = "", last = "";
    bool shown;
    int sample, sampled;

    public Games(Action<Game> show, string address = Address, int port = Port) { this.show = show; this.address = address; this.port = port; }

    public Func<string> Report;

    public string Sampling { get { int i = sample; return i == 0 ? "" : Game.Samples[i - 1]; } }

    public void Mute(string[] names) { muted = names; lock (desk) Decide(); }

    public void Listen(bool on, bool files)
    {
        if (listener == null) Serve();
        if (on == listens) return;
        listens = on;
        round++;
        bell.Set();
        if (files) Setup(on);
        if (!on)
        {
            if (files) BeamFile(false);
            if (radio != null) radio.Close();
            radio = null;
            lock (desk)
            {
                told.Clear();
                sample = 0;
                Decide();
            }
            return;
        }
        int mine = round;
        try
        {
            var ears = radio = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
            new Thread(() => Receive(ears)) { IsBackground = true, Name = "BeamNG und Minecraft" }.Start();
        }
        catch (SocketException) { radio = null; }
        new Thread(() => Ask(mine, files)) { IsBackground = true, Name = "Spiele" }.Start();
    }

    void Serve()
    {
        var open = new HttpListener();
        open.Prefixes.Add(address);
        try { open.Start(); }
        catch (HttpListenerException) { return; }
        listener = open;
        new Thread(() => Hear(open)) { IsBackground = true, Name = "CS2" }.Start();
    }

    public void Preview()
    {
        if (!listens) return;
        int next, mine = round;
        lock (desk) next = sample = sampled = sampled % Game.Samples.Length + 1;
        new Thread(() =>
        {
            var clock = Stopwatch.StartNew();
            while (sample == next && mine == round && clock.Elapsed.TotalSeconds < Game.SampleTime(next - 1))
            {
                lock (desk)
                    if (sample == next)
                    {
                        shown = true;
                        show(Game.Sample(next - 1, clock.Elapsed.TotalSeconds));
                    }
                Thread.Sleep(66);
            }
            lock (desk)
            {
                if (sample != next) return;
                sample = 0;
                Decide();
            }
        }) { IsBackground = true, Name = "Vorschau" }.Start();
    }

    void Tell(string name, Game g)
    {
        lock (desk)
        {
            heard[name] = Environment.TickCount;
            if (g == null && !told.ContainsKey(name)) return;
            if (g == null) told.Remove(name); else told[name] = g;
            Decide();
        }
    }

    void Decide()
    {
        if (sample != 0) return;
        var live = told.Keys.Where(k => !muted.Contains(k)).ToArray();
        string pick = live.Contains(front) ? front : front != "" ? "" : live.Contains(last) ? last : live.FirstOrDefault() ?? "";
        if (pick == "" && !shown) return;
        last = pick;
        shown = pick != "";
        show(shown ? told[pick] : null);
    }

    void Hear(HttpListener open)
    {
        while (open.IsListening)
        {
            try
            {
                var call = open.GetContext();
                string text = "";
                if (call.Request.HttpMethod == "POST" && call.Request.Headers["Origin"] == null && call.Request.ContentLength64 > 0 && call.Request.ContentLength64 <= Limit)
                    using (var reader = new StreamReader(call.Request.InputStream, Encoding.UTF8)) text = reader.ReadToEnd();
                call.Response.StatusCode = 200;
                if (call.Request.HttpMethod == "GET" && call.Request.Url.AbsolutePath == "/stand" && Report != null)
                {
                    byte[] answer = Encoding.UTF8.GetBytes(Report());
                    call.Response.ContentType = "application/json; charset=utf-8";
                    call.Response.Close(answer, false);
                    continue;
                }
                call.Response.Close();
                if (text != "" && listens) Tell("CS2", Game.Cs2(text));
            }
            catch (HttpListenerException) { }
            catch (IOException) { }
            catch (ObjectDisposedException) { return; }
            catch (InvalidOperationException) { return; }
        }
    }

    void Receive(UdpClient ears)
    {
        Game car = null;
        var clock = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                IPEndPoint from = null;
                byte[] p = ears.Receive(ref from);
                if (p.Length > 1024) continue;
                if (p.Length > 0 && p[0] == '{') { Tell("MINECRAFT", Game.Minecraft(Encoding.UTF8.GetString(p))); continue; }
                double gap = clock.Elapsed.TotalSeconds;
                if (car != null && gap < 0.05) continue;
                var g = Game.Beam(p, gap < 5 ? car : null, gap);
                if (g == null) continue;
                clock.Restart();
                Tell("BEAMNG", car = g);
            }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { if (ears.Client == null) return; }
        }
    }

    void Ask(int mine, bool files)
    {
        bool flying = false, setup = files;
        int turn = 0;
        string cue = "";
        var running = new Process[0];
        Library.Scan();
        for (; mine == round; turn++)
        {
            int now = Environment.TickCount;
            lock (desk)
            {
                foreach (string name in told.Keys.Where(k => heard.ContainsKey(k) && unchecked(now - heard[k]) > (k == "CS2" ? 35000 : 3000)).ToArray()) told.Remove(name);
            }
            if (turn % 600 == 599 && !shown) Library.Scan();
            if (!flying && turn % 5 == 0)
            {
                running = Process.GetProcessesByName("aces");
                foreach (var p in running) p.Dispose();
                if (setup) setup = !BeamFile(true);
            }
            if (running.Length > 0)
            {
                string indicators = Fetch("indicators");
                Game g = indicators == null ? null : Game.WarThunder(indicators, indicators.Contains("\"tank\"") ? "" : Fetch("state") ?? "");
                if (turn % 5 == 0 && g != null) cue = Game.Outcome(Fetch("mission.json") ?? "");
                if (g != null) g.Cue = cue;
                if (indicators == null) running = new Process[0];
                if (mine != round) return;
                flying = g != null;
                Tell("WAR THUNDER", g);
            }
            else flying = false;
            IntPtr window = IntPtr.Zero;
            string title = "", found = files ? Library.Find(Desk.Front(out window, out title), title) : "";
            lock (desk)
            {
                if (mine != round) return;
                foreach (string old in told.Where(t => t.Value.Kind == "bild" && t.Key != found).Select(t => t.Key).ToArray()) told.Remove(old);
                bool silent = found != "" && found != "CS2" && found != "WAR THUNDER" && (!told.ContainsKey(found) || told[found].Kind == "bild");
                if (silent)
                {
                    told[found] = new Game { Name = found, Kind = "bild", Alive = true, Health = 1, Window = window };
                    heard[found] = Environment.TickCount;
                }
                front = found;
                Decide();
            }
            bell.WaitOne(flying ? 400 : 1000);
        }
    }

    static string Fetch(string page)
    {
        try
        {
            var call = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:8111/" + page);
            call.Timeout = call.ReadWriteTimeout = 800;
            call.Proxy = null;
            using (var answer = call.GetResponse())
            using (var reader = new StreamReader(answer.GetResponseStream(), Encoding.UTF8))
            {
                var buffer = new char[Limit];
                return new string(buffer, 0, reader.ReadBlock(buffer, 0, Limit));
            }
        }
        catch (WebException) { return null; }
        catch (IOException) { return null; }
    }

    static void Setup(bool on)
    {
        try
        {
            foreach (string folder in Folders())
            {
                string file = Path.Combine(folder, FileName);
                if (!on) File.Delete(file);
                else if (!File.Exists(file) || File.ReadAllText(file) != Config) File.WriteAllText(file, Config);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    static IEnumerable<string> Folders() { return Library.Steam().Select(c => Path.Combine(c, @"Counter-Strike Global Offensive\game\csgo\cfg")).Where(Directory.Exists); }

    static bool BeamFile(bool on)
    {
        string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"BeamNG\BeamNG.drive\current\settings\cloud\settings.json");
        try
        {
            if (!File.Exists(file)) return true;
            string old = File.ReadAllText(file), next = BeamSettings(old, on);
            if (next == old) return true;
            var running = Process.GetProcessesByName("BeamNG.drive.x64");
            foreach (var p in running) p.Dispose();
            if (running.Length > 0) return false;
            File.WriteAllText(file + ".neu", next, new UTF8Encoding(false));
            File.Replace(file + ".neu", file, null);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return true;
    }

    public static string BeamSettings(string text, bool on)
    {
        const string key = "protocols_outgauge_";
        bool ours = Regex.IsMatch(text, "\"" + key + "port\"\\s*:\\s*" + Port + "\\b"), active = Regex.IsMatch(text, "\"" + key + "enabled\"\\s*:\\s*true");
        if (on ? ours && active || active && !ours : !ours) return text;
        string clean = Regex.Replace(text, "[ \\t]*\"" + key + "(enabled|port|address)\"\\s*:\\s*(\"[^\"]*\"|[^,}\\s]+)\\s*?(,[ \\t]*\\r?\\n?|(?=\\s*}))", "");
        clean = Regex.Replace(clean, ",(\\s*})\\s*$", "$1\n");
        clean = Regex.Replace(clean, "\\n[ \\t]*\\r?\\n([ \\t]*})\\s*$", "\n$1\n").TrimEnd('\n') + (text.EndsWith("\n") ? "\n" : "");
        if (!on) return clean;
        int brace = clean.IndexOf('{');
        if (brace < 0) return text;
        bool empty = clean.Substring(brace + 1).Trim() == "}";
        return clean.Substring(0, brace + 1) + "\n  \"" + key + "address\":\"127.0.0.1\",\n  \"" + key + "enabled\":true,\n  \"" + key + "port\":" + Port + (empty ? "" : ",") + clean.Substring(brace + 1);
    }

    const string Config = "\"Lichtzentrum\"\r\n{\r\n\t\"uri\" \"" + Address + "\"\r\n\t\"timeout\" \"1.0\"\r\n\t\"buffer\" \"0.1\"\r\n\t\"throttle\" \"0.1\"\r\n\t\"heartbeat\" \"10.0\"\r\n\t\"data\"\r\n\t{\r\n\t\t\"provider\" \"1\"\r\n\t\t\"map\" \"1\"\r\n\t\t\"round\" \"1\"\r\n\t\t\"player_id\" \"1\"\r\n\t\t\"player_state\" \"1\"\r\n\t\t\"player_weapons\" \"1\"\r\n\t\t\"player_match_stats\" \"1\"\r\n\t}\r\n}\r\n";
}
