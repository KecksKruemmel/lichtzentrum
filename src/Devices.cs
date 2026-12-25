using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;

struct Rgb
{
    public float R, G, B;
    public Rgb(double r, double g, double b) { R = (float)r; G = (float)g; B = (float)b; }
    public static Rgb operator *(Rgb c, double f) { return new Rgb(c.R * f, c.G * f, c.B * f); }
    public static Rgb operator +(Rgb a, Rgb b) { return new Rgb(a.R + b.R, a.G + b.G, a.B + b.B); }
    public static Rgb Mix(Rgb a, Rgb b, double f) { f = Math.Max(0, Math.Min(1, f)); return a * (1 - f) + b * f; }
    public float Max { get { return Math.Max(R, Math.Max(G, B)); } }

    public static double Linear(double v) { return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
    public static double Screen(double v) { return v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055; }
    public static byte Byte(double v) { return (byte)(Math.Max(0, Math.Min(1, v)) * 255 + 0.5); }

    public Rgb Balance(Rgb white)
    {
        var c = new Rgb(R * white.R, G * white.G, B * white.B);
        return c.Max > 0 ? c * (Max / c.Max) : c;
    }

    public void Write(byte[] target, int at)
    {
        target[at] = Byte(R);
        target[at + 1] = Byte(G);
        target[at + 2] = Byte(B);
    }
}

sealed class Channel
{
    public readonly string Label;
    public float[] X, Y;
    public int[] Keys = { };
    public Rgb[] Colors;
    public Rgb Gain = new Rgb(1, 1, 1);

    public Rgb Tint(Rgb white) { return new Rgb(white.R * Gain.R, white.G * Gain.G, white.B * Gain.B); }

    public Channel(string label, int count, int rows = 1)
    {
        Label = label;
        float[] x = new float[count * rows], y = new float[count * rows];
        for (int i = 0; i < x.Length; i++)
        {
            x[i] = count > 1 ? i % count / (count - 1f) : 0.5f;
            y[i] = i / count;
        }
        Place(x, y);
    }

    public void Place(float[] x, float[] y)
    {
        X = x;
        Y = y;
        Colors = new Rgb[x.Length];
    }
}

abstract class Device
{
    readonly AutoResetEvent signal = new AutoResetEvent(false);
    readonly Stopwatch clock = Stopwatch.StartNew();
    Thread thread;
    volatile bool stopping, reconnect, resting;
    volatile ILine current;
    byte[] last;
    double sentAt;

    protected ILine line { get { return current; } }
    protected abstract ILine Connect();
    protected abstract void Prepare();
    protected abstract byte[] Frame();
    protected abstract void Send(byte[] frame);
    public bool Ready { get { return current != null; } }

    public void Start()
    {
        thread = new Thread(Loop) { IsBackground = true, Name = GetType().Name };
        thread.Start();
    }

    public void Show(bool rest) { resting = rest; signal.Set(); }

    public void Reconnect() { reconnect = true; signal.Set(); }

    public void Stop()
    {
        stopping = true;
        signal.Set();
        thread.Join(1000);
    }

    void Loop()
    {
        double retryAt = 0;
        while (true)
        {
            bool final = stopping;
            double now = clock.Elapsed.TotalSeconds;
            if (reconnect)
            {
                reconnect = false;
                retryAt = 0;
                Close();
            }
            try
            {
                if (Ready || now >= retryAt)
                {
                    if (TryConnect()) Update(now);
                    else retryAt = now + 5;
                }
            }
            catch (IOException)
            {
                Close();
                retryAt = now + 2;
            }
            if (final) break;
            signal.WaitOne(resting ? Timeout.Infinite : 2000);
        }
        Close();
    }

    public void Update(double now)
    {
        byte[] frame = Frame();
        if (last != null && now - sentAt < 1.9 && Same(frame, last)) return;
        Send(frame);
        last = frame;
        sentAt = now;
    }

    public bool TryConnect()
    {
        if (Ready) return true;
        last = null;
        current = Connect();
        if (Ready) Prepare();
        return Ready;
    }

    void Close()
    {
        if (Ready) current.Dispose();
        current = null;
    }

    static bool Same(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }
}

class Board : Device
{
    const string Model = "MAG B650 TOMAHAWK WIFI (MS-7D75)";
    public static readonly Rgb White = new Rgb(1, 0.839, 0.941);
    static readonly Dictionary<int, int> sizes = new Dictionary<int, int> { { 0x52, 185 }, { 0x53, 725 } };
    readonly Channel strip, left, right;

    public Board(Channel strip, Channel left, Channel right) { this.strip = strip; this.left = left; this.right = right; }

    protected override ILine Connect()
    {
        string name = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", "BaseBoardProduct", null) as string;
        return name == Model ? HidLine.Open(0x1462, 0x7D75, 1, sizes) : null;
    }

    protected override void Prepare()
    {
        var state = new byte[185];
        state[0] = 0x52;
        line.Read(state);
        if (state[31] == 0x25 && state[42] == 0x25 && state[74] == 0x25) return;
        for (byte header = 0; header < 2; header++)
        {
            var old = new byte[64];
            old[0] = 0x01;
            old[1] = 0x84;
            old[6] = header;
            line.Output(old);
            Pause(1000);
        }
        line.Feature(Basic());
    }

    protected virtual void Pause(int ms) { Thread.Sleep(ms); }

    protected override byte[] Frame()
    {
        var frame = new byte[(strip.Colors.Length + 2) * 3];
        Rgb tint = strip.Tint(White);
        for (int i = 0; i < strip.Colors.Length; i++) strip.Colors[i].Balance(tint).Write(frame, i * 3);
        left.Colors[0].Balance(left.Tint(White)).Write(frame, frame.Length - 6);
        right.Colors[0].Balance(right.Tint(White)).Write(frame, frame.Length - 3);
        return frame;
    }

    protected override void Send(byte[] frame)
    {
        int half = (frame.Length - 6) / 2;
        for (byte header = 0; header < 2; header++)
        {
            line.Feature(Lamps(0x04, header, frame, header * half, half));
            Pause(1);
        }
        line.Feature(Lamps(0x06, 0, frame, frame.Length - 6, 6));
        Pause(1);
    }

    static byte[] Lamps(byte part, byte header, byte[] colors, int from, int count)
    {
        var report = new byte[725];
        report[0] = 0x53;
        report[1] = 0x25;
        report[2] = part;
        report[3] = header;
        Array.Copy(colors, from, report, 5, count);
        return report;
    }

    static byte[] Basic()
    {
        var p = new List<byte> { 0x52 };
        Action<byte, byte, byte, byte> zone = (mode, light, sync, count) =>
        {
            p.AddRange(new byte[] { mode, 0, 0, 0, light, 0, 0, 0, sync, 0 });
            if (count > 0) p.Add(count);
        };
        for (int i = 0; i < 3; i++) zone(0x01, 0x28, 0x80, 0);
        zone(0x25, 0x29, 0x80, 120);
        zone(0x25, 0x29, 0x80, 120);
        zone(0x01, 0x28, 0x82, 10);
        zone(0x01, 0x28, 0x80, 0);
        zone(0x25, 0xA9, 0xB1, 0);
        for (int i = 0; i < 10; i++) zone(0x01, 0x28, 0x80, 0);
        p.Add(0);
        return p.ToArray();
    }
}

class Keyboard : Device
{
    public static readonly Rgb White = new Rgb(0.745, 0.49, 1);
    static readonly Dictionary<int, int> sizes = new Dictionary<int, int> { { 1, 23 }, { 2, 3 }, { 3, 28 }, { 4, 43 }, { 5, 9 }, { 6, 2 } };
    readonly Channel keys;

    public Keyboard(Channel keys) { this.keys = keys; }

    protected override ILine Connect() { return HidLine.Open(0x373F, 0x0001, 0x59, sizes); }

    protected override void Prepare()
    {
        var info = new byte[23];
        info[0] = 1;
        line.Read(info);
        int count = BitConverter.ToUInt16(info, 1);
        double width = BitConverter.ToUInt32(info, 3), height = BitConverter.ToUInt32(info, 7);
        float[] x = new float[count], y = new float[count];
        var bound = new int[count];
        line.Feature(new byte[] { 2, 0, 0 });
        for (int i = 0; i < count; i++)
        {
            var lamp = new byte[28];
            lamp[0] = 3;
            line.Read(lamp);
            int id = BitConverter.ToUInt16(lamp, 1);
            if (id >= count) continue;
            x[id] = (float)(BitConverter.ToUInt32(lamp, 3) / width);
            y[id] = (float)(BitConverter.ToUInt32(lamp, 7) / height);
            bound[id] = lamp[27];
        }
        keys.Place(x, y);
        keys.Keys = bound;
        line.Feature(new byte[] { 6, 0 });
    }

    protected override byte[] Frame()
    {
        var frame = new byte[keys.Colors.Length * 3];
        Rgb tint = keys.Tint(White);
        for (int i = 0; i < keys.Colors.Length; i++) keys.Colors[i].Balance(tint).Write(frame, i * 3);
        return frame;
    }

    protected override void Send(byte[] frame)
    {
        int count = frame.Length / 3;
        bool same = true;
        for (int i = 3; i < frame.Length && same; i++) same = frame[i] == frame[i - 3];
        if (same)
        {
            line.Feature(new byte[] { 5, 1, 0, 0, (byte)(count - 1), (byte)((count - 1) >> 8), frame[0], frame[1], frame[2] });
            return;
        }
        for (int first = 0; first < count; first += 8)
        {
            int n = Math.Min(8, count - first);
            var report = new byte[43];
            report[0] = 4;
            report[1] = (byte)n;
            report[2] = (byte)(first + 8 >= count ? 1 : 0);
            for (int i = 0; i < n; i++)
            {
                report[3 + i * 2] = (byte)(first + i);
                report[4 + i * 2] = (byte)((first + i) >> 8);
                Array.Copy(frame, (first + i) * 3, report, 19 + i * 3, 3);
            }
            line.Feature(report);
        }
    }
}
