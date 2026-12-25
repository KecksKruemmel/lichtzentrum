using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Interop;

static class KeyNumbers
{
    static readonly Dictionary<int, int> scans = Build();
    public static readonly int[] Wasd = { 17, 30, 31, 32 }, Arrows = { 62, 65, 66, 69 }, Functions = Enumerable.Range(88, 12).ToArray(), Digits = Enumerable.Range(2, 10).ToArray(), Edge = Enumerable.Range(106, 64).ToArray();

    static readonly string[] labels = ("|^|1|2|3|4|5|6|7|8|9|0|ß|´|←|Tab|Q|W|E|R|T|Z|U|I|O|P|Ü|+|#|Cap|A|S|D|F|G|H|J|K|L|Ö|Ä|↵|⇧|Y|X|C|V|B|N|M|,|.|-|⇧|Str|Me|Alt|␣|Gr|Str|Ein|Ent|◂|Po|End|▴|▾|B↑|B↓|▸" + new string('|', 18) + "Esc|F1|F2|F3|F4|F5|F6|F7|F8|F9|F10|F11|F12|Dr|Ro|Pa|⊞|Fn|<").Split('|');

    public static string Label(int key) { return key < labels.Length ? labels[key] : ""; }

    public static int FromScan(int scan) { int key; return scans.TryGetValue(scan, out key) ? key : 0; }

    static Dictionary<int, int> Build()
    {
        var map = new Dictionary<int, int>
        {
            { 0x29, 1 }, { 0x2B, 28 }, { 0x3A, 29 }, { 0x1C, 41 }, { 0x2A, 42 }, { 0x56, 105 }, { 0x36, 53 }, { 0x1D, 54 }, { 0xE05B, 103 }, { 0x38, 56 }, { 0x39, 57 },
            { 0xE038, 58 }, { 0xE05C, 104 }, { 0xE05D, 55 }, { 0xE01D, 59 }, { 0xE052, 60 }, { 0xE053, 61 }, { 0xE04B, 62 }, { 0xE047, 63 }, { 0xE04F, 64 }, { 0xE048, 65 },
            { 0xE050, 66 }, { 0xE049, 67 }, { 0xE051, 68 }, { 0xE04D, 69 }, { 0x01, 87 }, { 0x57, 98 }, { 0x58, 99 }, { 0xE037, 100 }, { 0x46, 101 }, { 0x45, 102 }
        };
        Action<int, int, int> row = (scan, key, count) => { for (int i = 0; i < count; i++) map[scan + i] = key + i; };
        row(0x02, 2, 13);
        row(0x0F, 15, 13);
        row(0x1E, 30, 11);
        row(0x2C, 43, 10);
        row(0x3B, 88, 10);
        return map;
    }
}

sealed class Strokes
{
    readonly Action<int> pressed;
    readonly HashSet<int> held = new HashSet<int>();
    HwndSource window;

    public Strokes(Action<int> pressed) { this.pressed = pressed; }

    public void Listen(bool on)
    {
        if (on == (window != null)) return;
        if (on)
        {
            window = new HwndSource(new HwndSourceParameters("Lichtzentrum Tasten") { ParentWindow = new IntPtr(-3), WindowStyle = 0 });
            window.AddHook(Hook);
            Register(0x100, window.Handle);
            return;
        }
        Register(1, IntPtr.Zero);
        window.Dispose();
        window = null;
        held.Clear();
    }

    static void Register(int flags, IntPtr target)
    {
        var device = new RawDevice { Page = 1, Usage = 6, Flags = flags, Target = target };
        RegisterRawInputDevices(ref device, 1, Marshal.SizeOf(typeof(RawDevice)));
    }

    IntPtr Hook(IntPtr handle, int message, IntPtr w, IntPtr l, ref bool handled)
    {
        if (message != 0x00FF) return IntPtr.Zero;
        var data = new byte[64];
        int size = data.Length;
        if (GetRawInputData(l, 0x10000003, data, ref size, 24) < 28 || BitConverter.ToInt32(data, 0) != 1) return IntPtr.Zero;
        bool up;
        int key = Read(data, out up);
        if (up) held.Remove(key);
        else if (key > 0 && held.Add(key)) pressed(key);
        return IntPtr.Zero;
    }

    public static int Read(byte[] data, out bool up)
    {
        int scan = BitConverter.ToUInt16(data, 24), flags = BitConverter.ToUInt16(data, 26);
        up = (flags & 1) != 0;
        return KeyNumbers.FromScan((flags & 2) != 0 ? 0xE000 | scan : scan);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RawDevice { public ushort Page, Usage; public int Flags; public IntPtr Target; }

    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(ref RawDevice device, int count, int size);
    [DllImport("user32.dll")] static extern int GetRawInputData(IntPtr input, int command, byte[] data, ref int size, int header);
}

static class Desk
{
    public static string Front() { IntPtr window; string title; string name = Front(out window, out title); return name == "" ? "" : name + ".exe"; }

    public static string Front(out IntPtr window, out string title)
    {
        int id;
        window = GetForegroundWindow();
        var text = new System.Text.StringBuilder(200);
        GetWindowText(window, text, text.Capacity);
        title = text.ToString();
        GetWindowThreadProcessId(window, out id);
        try { using (var process = System.Diagnostics.Process.GetProcessById(id)) return process.ProcessName; }
        catch (ArgumentException) { return ""; }
        catch (InvalidOperationException) { return ""; }
    }

    public static string[] Open()
    {
        string own = System.IO.Path.GetFileNameWithoutExtension(System.Reflection.Assembly.GetEntryAssembly().Location);
        return System.Diagnostics.Process.GetProcesses().Where(p => p.MainWindowHandle != IntPtr.Zero && p.MainWindowTitle != "" && p.ProcessName != own && p.ProcessName != "TextInputHost" && p.ProcessName != "ApplicationFrameHost")
            .Select(p => p.ProcessName + ".exe").Where(n => State.IsRule(n + ";alltag")).Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static double IdleMinutes()
    {
        var info = new LastInput { Size = 8 };
        return GetLastInputInfo(ref info) ? unchecked((uint)Environment.TickCount - info.Time) / 60000.0 : 0;
    }

    public static bool Watching()
    {
        uint state;
        return CallNtPowerInformation(16, IntPtr.Zero, 0, out state, 4) == 0 && (state & 2) != 0;
    }

    [StructLayout(LayoutKind.Sequential)] struct LastInput { public int Size; public uint Time; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr window, System.Text.StringBuilder text, int size);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("powrprof.dll")] static extern int CallNtPowerInformation(int level, IntPtr input, int inputSize, out uint output, int outputSize);
}
