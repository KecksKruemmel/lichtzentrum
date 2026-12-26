using System;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Lichtzentrum")]
[assembly: AssemblyProduct("Lichtzentrum")]
[assembly: AssemblyCompany("Kecks")]
[assembly: AssemblyVersion("3.3.0.0")]

static class Program
{
    const string PipeName = "Lichtzentrum";
    static readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Lichtzentrum");
    static readonly string file = Path.Combine(folder, "einstellungen.txt");
    static Engine engine;
    static Application app;
    static Panel panel;
    static Plain plain;
    static Forms.NotifyIcon tray;
    static DispatcherTimer saving, planning, watching;
    static DateTime checkedAt = DateTime.Now, cycledAt = DateTime.Now;
    static Strokes strokes;
    static Games games;
    static bool hotkeysOn, hidden;
    static string before, ruled = "", pending = "";
    static bool wasOn;

    [STAThread]
    static int Main(string[] args)
    {
        bool first, still = args.Contains("--still");
        string command = string.Join(" ", args.Where(a => !a.StartsWith("--")));
        using (new Mutex(true, @"Local\Lichtzentrum", out first))
        {
            if (!first) return Tell(command == "" ? still ? "" : "zeigen" : command) ? 0 : 1;
            if (new[] { "ruhe", "weiter", "cover", "blitz", "schlummer", "vorschau", "ende" }.Contains(command.Split(' ')[0])) return 1;
            Run(command == "" && !still ? "zeigen" : command, !args.Contains("--ohne-geraete"));
        }
        return 0;
    }

    static void Run(string command, bool connected)
    {
        hidden = !connected;
        app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        string text = File.Exists(file) ? File.ReadAllText(file) : null;
        var start = text == null ? new State() : State.Load(text);
        if (text != null && !text.Contains("stil=")) start.Retro = true;
        Sprache.Set(start.Language);
        engine = new Engine(start, connected);
        saving = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.4) };
        saving.Tick += (s, e) => Save();
        engine.Changed += () => app.Dispatcher.BeginInvoke(new Action(() => { saving.Stop(); saving.Start(); Follow(); }));
        SystemEvents.PowerModeChanged += (s, e) => { if (e.Mode == PowerModes.Resume) engine.Reconnect(); };
        SystemEvents.SessionSwitch += (s, e) =>
        {
            if (e.Reason == SessionSwitchReason.SessionLock) engine.Away(true);
            if (e.Reason != SessionSwitchReason.SessionUnlock) return;
            engine.Away(false);
            engine.Reconnect();
        };
        planning = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        planning.Tick += (s, e) => Plan();
        planning.Start();
        watching = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        watching.Tick += (s, e) => Watch();
        strokes = new Strokes(engine.Press);
        games = new Games(engine.Play) { Report = engine.Report };
        Directory.CreateDirectory(folder);
        Values.Start(Path.Combine(folder, "werte.csv"));
        app.SessionEnding += (s, e) => { Leave(); Save(); Values.Stop(); engine.Stop(true); };
        Tray();
        Hotkeys();
        Follow();
        new Thread(Listen) { IsBackground = true, Name = "Befehle" }.Start();
        app.Dispatcher.BeginInvoke(new Action(() => Execute(command)));
        app.Run();
    }

    static void Show()
    {
        bool retro = engine.State.Retro;
        Ton.Set(!retro, engine.State.Theme);
        if (retro)
        {
            if (plain != null) plain.Hide();
            if (panel == null) panel = new Panel(engine, hidden, games);
            panel.Open();
        }
        else
        {
            if (panel != null) panel.Hide();
            if (plain == null) plain = new Plain(engine, hidden, games);
            plain.Open();
        }
    }

    static void Plan()
    {
        DateTime now = DateTime.Now;
        bool? due = engine.State.Due(checkedAt, now);
        checkedAt = now;
        if (due.HasValue) engine.Change(s => s.On = due.Value);
    }

    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr window, int id, int modifiers, int key);

    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr window, int id);

    static void Follow()
    {
        var s = engine.State;
        if (s.Language != Sprache.Wahl)
        {
            Sprache.Set(s.Language);
            tray.ContextMenuStrip = Menu();
        }
        if ((plain != null && plain.IsVisible && s.Retro) || (panel != null && panel.IsVisible && !s.Retro)) Show();
        else if (plain != null && !s.Retro) Ton.Set(true, s.Theme);
        strokes.Listen(engine.Listening);
        games.Mute(s.Mute);
        games.Listen(s.Games, !hidden);
        Hotkeys(s.Hotkeys);
        watching.IsEnabled = s.Rules.Length > 0 || s.Idle > 0 || s.Cycle > 0 || before != null || engine.Dozing;
    }

    static void Watch()
    {
        var s = engine.State;
        Programs(s);
        bool doze = s.Idle > 0 && !engine.Quiet && Desk.IdleMinutes() >= s.Idle && !Desk.Watching();
        engine.Doze(doze);
        watching.Interval = TimeSpan.FromSeconds(doze ? 0.2 : 1.5);
        if (s.Cycle == 0 || !s.On || doze || engine.Quiet || before != null) cycledAt = DateTime.Now;
        else if ((DateTime.Now - cycledAt).TotalMinutes >= s.Cycle)
        {
            cycledAt = DateTime.Now;
            engine.Change(x =>
            {
                if (x.CycleEffects) x.Effect = State.Effects.Where(State.IsOwn).SkipWhile(e => e != x.Effect).Skip(1).DefaultIfEmpty(State.Effects[0]).First();
                else
                {
                    var all = x.AllScenes.Select(p => p.Value).ToList();
                    x.Apply(all[(all.FindIndex(x.Matches) + 1) % all.Count]);
                }
            });
        }
        Follow();
    }

    static void Programs(State s)
    {
        string front = Desk.Front();
        string rule = s.Rules.FirstOrDefault(r => r.StartsWith(front + ";", StringComparison.OrdinalIgnoreCase)) ?? "";
        bool settled = rule == pending;
        pending = rule;
        if (!settled || rule == ruled) return;
        string scene = rule == "" ? null : s.FindScene(rule.Split(';')[1]);
        if (scene == null) { Leave(); return; }
        if (before == null) { before = s.Capture(); wasOn = s.On; }
        ruled = rule;
        engine.Change(x => x.Apply(scene));
    }

    static void Leave()
    {
        if (before == null) return;
        string scene = ruled == "" ? null : engine.State.FindScene(ruled.Split(';')[1]), old = before;
        bool on = wasOn;
        before = null;
        ruled = "";
        if (scene == null || !engine.State.Matches(scene, false) || !engine.State.On) return;
        engine.Change(x => { x.Apply(old); x.On = on; });
    }

    static readonly int[] keys = { 0x4C, 0x21, 0x22, 0x24 };

    static void Hotkeys(bool on)
    {
        if (on == hotkeysOn) return;
        hotkeysOn = on;
        const int ControlAlt = 3, NoRepeat = 0x4000;
        for (int i = 0; i < keys.Length; i++)
            if (on) RegisterHotKey(IntPtr.Zero, i + 1, ControlAlt | (i == 0 || i == 3 ? NoRepeat : 0), keys[i]);
            else UnregisterHotKey(IntPtr.Zero, i + 1);
    }

    static void Hotkeys()
    {
        string[] commands = { "toggle", "hell +10", "hell -10", "szene weiter" };
        const int Pressed = 0x0312;
        System.Windows.Interop.ComponentDispatcher.ThreadFilterMessage += (ref System.Windows.Interop.MSG m, ref bool handled) =>
        {
            if (m.message != Pressed) return;
            int id = (int)m.wParam;
            if (id < 1 || id > keys.Length) return;
            handled = true;
            Execute(commands[id - 1]);
        };
    }

    sealed class Dark : Forms.ProfessionalColorTable
    {
        static readonly Color back = Color.FromArgb(24, 24, 28), hover = Color.FromArgb(58, 50, 48), edge = Color.FromArgb(66, 66, 74);
        public override Color ToolStripDropDownBackground { get { return back; } }
        public override Color ImageMarginGradientBegin { get { return back; } }
        public override Color ImageMarginGradientMiddle { get { return back; } }
        public override Color ImageMarginGradientEnd { get { return back; } }
        public override Color MenuBorder { get { return edge; } }
        public override Color MenuItemBorder { get { return hover; } }
        public override Color MenuItemSelected { get { return hover; } }
        public override Color SeparatorDark { get { return edge; } }
        public override Color SeparatorLight { get { return back; } }
        public override Color CheckBackground { get { return hover; } }
        public override Color CheckSelectedBackground { get { return hover; } }
        public override Color ButtonSelectedBorder { get { return hover; } }
    }

    static readonly Color text = Color.FromArgb(222, 222, 228);

    static string Title(string name) { return char.ToUpper(name[0]) + name.Substring(1); }

    static void Submenu(Forms.ContextMenuStrip menu, string title, string[] names, string[] commands, Func<int, bool> active)
    {
        var top = new Forms.ToolStripMenuItem(Sprache.T(title)) { ForeColor = text };
        for (int i = 0; i < names.Length; i++)
        {
            string command = commands[i];
            top.DropDownItems.Add(new Forms.ToolStripMenuItem(Sprache.T(names[i]), null, (s, e) => Execute(command)) { ForeColor = text });
        }
        menu.Opening += (s, e) => { for (int i = 0; i < names.Length; i++) ((Forms.ToolStripMenuItem)top.DropDownItems[i]).Checked = active(i); };
        menu.Items.Add(top);
    }

    static Forms.ContextMenuStrip Menu()
    {
        var menu = new Forms.ContextMenuStrip { Renderer = new Forms.ToolStripProfessionalRenderer(new Dark()) { RoundedEdges = false }, ForeColor = text };
        menu.Items.Add(Sprache.T("Öffnen"), null, (s, e) => Execute("zeigen"));
        menu.Items.Add(Sprache.T("Licht an/aus"), null, (s, e) => Execute("toggle"));
        menu.Items.Add(new Forms.ToolStripSeparator());
        Submenu(menu, "Szene", State.SceneNames.Select(Title).ToArray(), State.SceneNames.Select(n => "szene " + n).ToArray(), i => engine.State.On && engine.State.Matches(engine.State.Scenes[i]));
        Submenu(menu, "Effekt", State.Effects.Select(Title).ToArray(), State.Effects.Select(n => "effekt " + n).ToArray(), i => engine.State.Effect == State.Effects[i]);
        int[] naps = { 15, 30, 60, 90, 0 };
        Submenu(menu, "Schlummer", naps.Select(n => n == 0 ? "Aus" : Sprache.F("{0} Minuten", n)).ToArray(), naps.Select(n => "schlummer " + n).ToArray(), i => naps[i] == 0 && engine.Napping == 0);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(Sprache.T("Beenden"), null, (s, e) => Execute("ende"));
        return menu;
    }

    static void Tray()
    {
        tray = new Forms.NotifyIcon { Text = "Lichtzentrum", Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location), ContextMenuStrip = Menu(), Visible = true };
        tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) Execute("zeigen"); };
    }

    static void Save()
    {
        saving.Stop();
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(file + ".neu", engine.State.Save());
            if (File.Exists(file)) File.Replace(file + ".neu", file, null);
            else File.Move(file + ".neu", file);
        }
        catch (IOException) { saving.Start(); }
        catch (UnauthorizedAccessException) { saving.Start(); }
    }

    static void Execute(string command)
    {
        string[] words = command.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        string value = words.Length > 1 ? words[1].ToLowerInvariant() : "";
        int number;
        switch (words.Length > 0 ? words[0].ToLowerInvariant() : "")
        {
            case "an": engine.Change(s => s.On = true); break;
            case "aus": engine.Change(s => s.On = false); break;
            case "toggle": engine.Change(s => s.On = !s.On); break;
            case "farbe": if (State.IsHex(value)) engine.Change(s => { s.Pick(value); s.On = true; }); break;
            case "hell": if (int.TryParse(value, out number)) engine.Change(s =>
                {
                    bool relative = value[0] == '+' || value[0] == '-';
                    s.Brightness = Math.Max(relative ? 5 : 0, Math.Min(100, number + (relative ? Math.Round(s.Brightness * 100) : 0))) / 100;
                });
                break;
            case "farbe2":
                if (value == "auto") engine.Change(s => s.Hue2 = -1);
                else if (State.IsHex(value)) engine.Change(s => s.PickSecond(value));
                break;
            case "szene":
                var scenes = engine.State.AllScenes.Select(p => p.Value).ToList();
                string found = value == "weiter" ? scenes[(scenes.FindIndex(engine.State.Matches) + 1) % scenes.Count] : engine.State.FindScene(string.Join(" ", words.Skip(1)));
                if (found != null) engine.Change(s => s.Apply(found));
                break;
            case "kanal":
                int channel = Array.IndexOf(new[] { "pc", "12v1", "12v2", "tastatur" }, value);
                string own = words.Length > 2 ? words[2].ToLowerInvariant() : "";
                if (channel >= 0 && (own == "-" || State.IsOwn(own))) engine.Change(s => s.Own[channel] = own == "-" ? "" : own);
                break;
            case "schlummer": if (int.TryParse(value, out number) && number >= 0 && number <= 1440) engine.Nap(number); break;
            case "blitz": if (State.IsHex(value)) engine.Flash(value); break;
            case "vorschau": games.Preview(); break;
            case "spiele": engine.Change(s => s.Games = value == "an" || value != "aus" && !s.Games); break;
            case "effekt":
                int step = value == "weiter" ? 1 : value == "zurück" ? -1 : 0;
                var able = State.Effects.Where(State.IsOwn).ToList();
                if (step != 0) engine.Change(s => { s.Effect = able[(able.IndexOf(s.Effect) + step + able.Count) % able.Count]; s.On = true; });
                else if (State.Effects.Contains(value)) engine.Change(s => s.Effect = value);
                break;
            case "ruhe": engine.Rest(true); break;
            case "weiter": engine.Rest(false); break;
            case "cover": engine.Cover(words.Length == 3 && State.IsHex(words[1]) && State.IsHex(words[2]) ? new[] { words[1], words[2] } : null); break;
            case "zeigen":
                Show();
                break;
            case "foto":
                string picture = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bilder", State.CleanName(value) + ".png");
                if (hidden && Lettering.Plain && plain != null) plain.Shoot(picture);
                else if (hidden && panel != null) panel.Shoot(picture);
                break;
            case "ende":
                Leave();
                strokes.Listen(false);
                Save();
                Values.Stop();
                tray.Dispose();
                engine.Stop(false);
                app.Shutdown();
                break;
        }
    }

    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int process);

    static bool Tell(string command)
    {
        AllowSetForegroundWindow(-1);
        try
        {
            using (var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
            {
                pipe.Connect(2000);
                using (var writer = new StreamWriter(pipe)) writer.WriteLine(command);
            }
            return true;
        }
        catch (Exception e) { if (e is TimeoutException || e is IOException) return false; throw; }
    }

    static void Listen()
    {
        var access = new PipeSecurity();
        access.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
        access.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
        while (true)
        {
            using (var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.None, 256, 0, access))
            {
                pipe.WaitForConnection();
                try
                {
                    var buffer = new char[128];
                    int length;
                    using (var reader = new StreamReader(pipe)) length = reader.ReadBlock(buffer, 0, buffer.Length);
                    string command = new string(buffer, 0, length).Trim();
                    app.Dispatcher.BeginInvoke(new Action(() => Execute(command)));
                }
                catch (IOException) { }
            }
        }
    }
}
