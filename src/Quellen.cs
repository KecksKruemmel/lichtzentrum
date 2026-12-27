using System;
using System.Runtime.InteropServices;

sealed class Spectrum
{
    public const int Bands = 24;
    const int Size = 2048;
    readonly float[] ring = new float[Size];
    readonly double[] re = new double[Size], im = new double[Size], bands = new double[Bands];
    IAudioClient client;
    IAudioCaptureClient capture;
    int at, channels, rate;
    double age, retry, loud = 0.05, usual, sampled;
    readonly double[] past = new double[64];
    int pastAt;

    public int Beats;
    public double BeatAge = 9;
    public double Low;

    public double Past(double seconds) { return past[(pastAt - Math.Max(0, Math.Min(past.Length - 1, (int)(seconds * 30))) + past.Length) % past.Length]; }

    public double At(double place)
    {
        double p = Math.Max(0, Math.Min(1, place)) * (Bands - 1);
        int i = Math.Min(Bands - 2, (int)p);
        return bands[i] + (bands[i + 1] - bands[i]) * (p - i);
    }

    public void Read(double step, double speed)
    {
        age += step;
        retry -= step;
        if (capture != null && age > 5) Close();
        if (capture == null && retry <= 0)
        {
            retry = 2;
            if (!Open()) Close();
        }
        if (capture != null && !Drain()) Close();
        if (age > 0.1) Array.Clear(ring, 0, Size);
        Analyse(step, speed);
    }

    public void Close()
    {
        if (client != null) client.Stop();
        if (capture != null) Marshal.ReleaseComObject(capture);
        if (client != null) Marshal.ReleaseComObject(client);
        capture = null;
        client = null;
        age = 0;
    }

    bool Open()
    {
        IMMDevice device;
        object found;
        IntPtr format;
        Guid id = typeof(IAudioClient).GUID, none = Guid.Empty;
        var all = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        if (all.GetDefaultAudioEndpoint(0, 1, out device) != 0 || device.Activate(ref id, 23, IntPtr.Zero, out found) != 0) return false;
        client = (IAudioClient)found;
        if (client.GetMixFormat(out format) != 0) return false;
        try
        {
            channels = Marshal.ReadInt16(format, 2);
            rate = Marshal.ReadInt32(format, 4);
            if (Marshal.ReadInt16(format, 14) != 32 || channels < 1) return false;
            if (client.Initialize(0, 0x20000, 2000000, 0, format, ref none) != 0) return false;
        }
        finally { Marshal.FreeCoTaskMem(format); }
        id = typeof(IAudioCaptureClient).GUID;
        if (client.GetService(ref id, out found) != 0) return false;
        capture = (IAudioCaptureClient)found;
        return client.Start() == 0;
    }

    bool Drain()
    {
        int waiting;
        while (true)
        {
            if (capture.GetNextPacketSize(out waiting) != 0) return false;
            if (waiting == 0) return true;
            IntPtr data;
            int frames, flags;
            long a, b;
            if (capture.GetBuffer(out data, out frames, out flags, out a, out b) != 0) return false;
            var samples = new float[frames * channels];
            if ((flags & 2) == 0) Marshal.Copy(data, samples, 0, samples.Length);
            for (int i = 0; i < frames; i++)
            {
                float sum = 0;
                for (int c = 0; c < channels; c++) sum += samples[i * channels + c];
                ring[at] = sum / channels;
                at = (at + 1) % Size;
            }
            age = 0;
            if (capture.ReleaseBuffer(frames) != 0) return false;
        }
    }

    public void Feed(float[] samples, int perSecond)
    {
        rate = perSecond;
        foreach (float v in samples) { ring[at] = v; at = (at + 1) % Size; }
        Analyse(0.033, 1);
    }

    void Analyse(double step, double speed)
    {
        if (rate == 0) return;
        for (int i = 0; i < Size; i++)
        {
            re[i] = ring[(at + i) % Size] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / Size));
            im[i] = 0;
        }
        Transform(re, im);
        double top = 0;
        var now = new double[Bands];
        for (int k = 0; k < Bands; k++)
        {
            double low = 45 * Math.Pow(12000 / 45.0, k / (double)Bands), high = 45 * Math.Pow(12000 / 45.0, (k + 1.0) / Bands);
            int from = Math.Max(1, (int)(low * Size / rate)), to = Math.Min(Size / 2 - 1, Math.Max(from, (int)(high * Size / rate)));
            double peak = 0;
            for (int i = from; i <= to; i++) peak = Math.Max(peak, re[i] * re[i] + im[i] * im[i]);
            now[k] = Math.Sqrt(peak) / (Size / 4) * (1 + k * 0.22);
            top = Math.Max(top, now[k]);
        }
        Low = Math.Max(Math.Max(now[0], now[1]), Math.Max(now[2], now[3]));
        loud = Math.Max(0.004, top > loud ? top : loud + (top - loud) * Math.Min(1, step * 0.25));
        for (int k = 0; k < Bands; k++)
        {
            double want = Math.Min(1, Math.Pow(now[k] / loud, 0.65));
            if (top < 0.0005) want = 0;
            bands[k] = want > bands[k] ? bands[k] + (want - bands[k]) * Math.Min(1, step * 28) : Math.Max(want, bands[k] - step * 1.8 * speed);
        }
        double bass = (bands[0] + bands[1] + bands[2] + bands[3]) / 4;
        BeatAge += step;
        if (bass > 0.35 && bass > usual + 0.15 && BeatAge > 0.25) { Beats++; BeatAge = 0; }
        usual += (bass - usual) * Math.Min(1, step * 4);
        for (sampled += step * 30; sampled >= 1; sampled--) past[pastAt = (pastAt + 1) % past.Length] = bass;
    }

    static void Transform(double[] re, double[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i >= j) continue;
            double t = re[i]; re[i] = re[j]; re[j] = t;
            t = im[i]; im[i] = im[j]; im[j] = t;
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double wr = Math.Cos(2 * Math.PI / len), wi = -Math.Sin(2 * Math.PI / len);
            for (int i = 0; i < n; i += len)
            {
                double cr = 1, ci = 0;
                for (int k = i; k < i + len / 2; k++)
                {
                    int o = k + len / 2;
                    double xr = re[o] * cr - im[o] * ci, xi = re[o] * ci + im[o] * cr;
                    re[o] = re[k] - xr; im[o] = im[k] - xi;
                    re[k] += xr; im[k] += xi;
                    double next = cr * wr - ci * wi;
                    ci = cr * wi + ci * wr;
                    cr = next;
                }
            }
        }
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int share, int flags, long buffer, long period, IntPtr format, ref Guid session);
        [PreserveSig] int GetBufferSize(out int frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out int frames);
        [PreserveSig] int IsFormatSupported(int share, IntPtr format, out IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long usual, out long least);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out int frames, out int flags, out long position, out long time);
        [PreserveSig] int ReleaseBuffer(int frames);
        [PreserveSig] int GetNextPacketSize(out int frames);
    }
}

sealed class Screen
{
    const int W = 16, H = 9, Fine = 4;
    readonly Rgb[] goal = new Rgb[W * H], now = new Rgb[W * H];
    readonly int[] pixels = new int[W * Fine * H * Fine];
    IntPtr memory, bitmap, old, bits;
    double wait, usual, dark, hurt;
    IntPtr window;

    public double Hurt { get { return hurt; } }
    public bool Blind { get { return dark > 4; } }
    public double Gain { get { return gain; } }
    double gain = 1;

    public void Watch(IntPtr window, double step)
    {
        this.window = window;
        hurt = Math.Max(0, hurt - step);
        wait -= step;
        if (wait <= 0)
        {
            wait = 0.09;
            if (Grab()) Learn(0.1);
        }
        for (int i = 0; i < now.Length; i++)
        {
            double jump = Math.Abs(goal[i].R - now[i].R) + Math.Abs(goal[i].G - now[i].G) + Math.Abs(goal[i].B - now[i].B);
            now[i] = Rgb.Mix(now[i], goal[i], 1 - Math.Exp(-step * (5 + 14 * Math.Min(1, jump))));
        }
    }

    void Learn(double step)
    {
        double edge = 0, middle = 0, most = 0;
        int edges = 0;
        for (int i = 0; i < goal.Length; i++)
        {
            Rgb c = goal[i];
            double red = Math.Max(0, c.R - Math.Max(c.G, c.B));
            bool rim = i % W == 0 || i % W == W - 1 || i / W == 0 || i / W == H - 1;
            if (rim) { edge += red; edges++; } else middle += red;
            most = Math.Max(most, c.Max);
        }
        dark = most < 0.004 ? dark + step : 0;
        double want = Math.Max(1, Math.Min(4, 0.95 / Math.Max(0.01, most)));
        gain += (want - gain) * Math.Min(1, step * (want < gain ? 6 : 0.7));
        double more = edge / edges - middle / (goal.Length - edges);
        if (more > usual + 0.12) hurt = 1;
        usual += (more - usual) * Math.Min(1, step * 0.8);
    }

    public void Feed(Func<int, int, Rgb> picture, double step)
    {
        for (int i = 0; i < goal.Length; i++) now[i] = goal[i] = picture(i % W, i / W);
        hurt = Math.Max(0, hurt - step);
        Learn(step);
    }

    public void Read(double step, double speed)
    {
        window = IntPtr.Zero;
        wait -= step;
        if (wait <= 0)
        {
            wait = 0.1;
            Grab();
        }
        double pull = 1 - Math.Exp(-step * 7 * speed);
        for (int i = 0; i < now.Length; i++) now[i] = Rgb.Mix(now[i], goal[i], pull);
    }

    public Rgb At(double x, double y)
    {
        double px = Math.Max(0, Math.Min(W - 1.001, x * W - 0.5)), py = Math.Max(0, Math.Min(H - 1.001, y * H - 0.5));
        int ix = (int)px, iy = (int)py;
        return Rgb.Mix(Rgb.Mix(now[iy * W + ix], now[iy * W + ix + 1], px - ix), Rgb.Mix(now[(iy + 1) * W + ix], now[(iy + 1) * W + ix + 1], px - ix), py - iy);
    }

    bool Grab()
    {
        int w = W * Fine, h = H * Fine;
        if (memory == IntPtr.Zero)
        {
            var info = new BitmapInfo { Size = 40, Width = w, Height = -h, Planes = 1, Bits = 32 };
            memory = CreateCompatibleDC(IntPtr.Zero);
            bitmap = CreateDIBSection(memory, ref info, 0, out bits, IntPtr.Zero, 0);
            old = SelectObject(memory, bitmap);
            SetStretchBltMode(memory, 3);
        }
        int left = 0, top = 0, wide = GetSystemMetrics(0), high = GetSystemMetrics(1);
        if (window != IntPtr.Zero)
        {
            Box box;
            var corner = new Spot();
            if (!GetClientRect(window, out box) || box.Right < 64 || box.Bottom < 64 || !ClientToScreen(window, ref corner)) return false;
            left = corner.X;
            top = corner.Y;
            wide = box.Right;
            high = box.Bottom;
        }
        IntPtr desk = GetDC(IntPtr.Zero);
        bool ok = StretchBlt(memory, 0, 0, w, h, desk, left, top, wide, high, 0x00CC0020);
        ReleaseDC(IntPtr.Zero, desk);
        if (!ok || bits == IntPtr.Zero) return false;
        GdiFlush();
        Marshal.Copy(bits, pixels, 0, pixels.Length);
        for (int i = 0; i < goal.Length; i++)
        {
            var sum = new Rgb();
            for (int k = 0; k < Fine * Fine; k++)
            {
                int v = pixels[(i / W * Fine + k / Fine) * w + i % W * Fine + k % Fine];
                sum += new Rgb(Rgb.Linear((v >> 16 & 255) / 255.0), Rgb.Linear((v >> 8 & 255) / 255.0), Rgb.Linear((v & 255) / 255.0));
            }
            goal[i] = Vivid(sum * (1.0 / (Fine * Fine)));
        }
        return true;
    }

    static Rgb Vivid(Rgb c)
    {
        double grey = (c.R + c.G + c.B) / 3;
        return new Rgb(Clamp(grey + (c.R - grey) * 1.6), Clamp(grey + (c.G - grey) * 1.6), Clamp(grey + (c.B - grey) * 1.6));
    }

    static double Clamp(double v) { return Math.Max(0, Math.Min(1, v)); }

    public void Close()
    {
        if (memory == IntPtr.Zero) return;
        SelectObject(memory, old);
        DeleteObject(bitmap);
        DeleteDC(memory);
        memory = bitmap = bits = IntPtr.Zero;
        wait = usual = dark = hurt = 0;
        gain = 1;
    }

    [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Spot { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window, out Box box);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr window, ref Spot spot);

    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfo { public int Size, Width, Height; public short Planes, Bits; public int Compression, ImageSize, X, Y, Used, Important, Color; }

    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr thing);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr thing);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int mode);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int fw, int fh, int mode);
}

sealed class Heat
{
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr Allocate(int size);
    static readonly Allocate allocate = Marshal.AllocHGlobal;
    IntPtr context;
    int adapter = -1;
    double wait;
    DateTime again;

    public double Level = 0.5;
    public int Degrees;
    public int Load = -1;

    public void Read(double step)
    {
        wait -= step;
        if (wait > 0 || DateTime.UtcNow < again) return;
        wait = 2;
        try
        {
            if (context == IntPtr.Zero && ADL2_Main_Control_Create(allocate, 1, out context) != 0) { Fail(); return; }
            for (int i = adapter < 0 ? 0 : adapter; i < 32; i++)
            {
                var log = new int[1 + 256 * 2];
                if (ADL2_New_QueryPMLogData_Get(context, i, log) == 0 && log[1 + 16] != 0 && log[1 + 54] != 0)
                {
                    adapter = i;
                    Degrees = log[2 + 16];
                    Load = log[1 + 38] != 0 && log[2 + 38] >= 0 && log[2 + 38] <= 100 ? log[2 + 38] : -1;
                    Level = Math.Max(0, Math.Min(1, (Degrees - 35) / 50.0));
                    return;
                }
                if (adapter >= 0) break;
            }
            Fail();
        }
        catch (DllNotFoundException) { Fail(); }
        catch (EntryPointNotFoundException) { Fail(); }
    }

    public void Fail()
    {
        Close();
        Level = 0.5;
        Degrees = 0;
        Load = -1;
        again = DateTime.UtcNow.AddMinutes(1);
    }

    public void Close()
    {
        if (context != IntPtr.Zero) ADL2_Main_Control_Destroy(context);
        context = IntPtr.Zero;
        adapter = -1;
        wait = 0;
        again = DateTime.MinValue;
    }

    [DllImport("atiadlxx.dll")] static extern int ADL2_Main_Control_Create(Allocate allocate, int connected, out IntPtr context);
    [DllImport("atiadlxx.dll")] static extern int ADL2_Main_Control_Destroy(IntPtr context);
    [DllImport("atiadlxx.dll")] static extern int ADL2_New_QueryPMLogData_Get(IntPtr context, int adapter, [Out] int[] log);
}
