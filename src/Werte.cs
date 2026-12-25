using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

static class Values
{
    public static readonly string[] Names = { "PROZESSOR", "GRAFIKKARTE", "GRAFIK GRAD", "ARBEITSSPEICHER" };
    public const int Day = 1440, Missing = -1;
    static readonly List<int[]> history = new List<int[]>();
    static readonly Heat card = new Heat();
    static readonly Processor steady = new Processor(), quick = new Processor();
    static Timer timer;
    static string file;

    public static int Minute { get { return (int)((DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMinutes); } }
    public static int[][] History { get { lock (history) return history.ToArray(); } }

    public static void Start(string path)
    {
        file = path;
        if (File.Exists(path)) Load(File.ReadAllLines(path), Minute);
        steady.Read();
        quick.Read();
        timer = new Timer(x => Note(), null, 60000, 60000);
    }

    public static void Stop()
    {
        if (timer == null) return;
        timer.Dispose();
        Save();
        lock (card) card.Close();
    }

    static void Note()
    {
        Add(Minute, Read(steady));
        if (Minute % 10 == 0) Save();
    }

    public static int[] Now() { return Read(quick); }

    static int[] Read(Processor processor)
    {
        var memory = new Memory { Length = 64 };
        lock (card)
        {
            card.Read(99);
            return new[] { processor.Read(), card.Load, card.Degrees > 0 ? card.Degrees : Missing, GlobalMemoryStatusEx(ref memory) ? memory.Load : Missing };
        }
    }

    public static void Add(int minute, int[] values)
    {
        lock (history)
        {
            history.RemoveAll(h => h[0] <= minute - Day || h[0] >= minute);
            history.Add(new[] { minute }.Concat(values).ToArray());
        }
    }

    public static void Load(string[] lines, int now)
    {
        lock (history)
        {
            history.Clear();
            foreach (string line in lines)
            {
                int number = 0;
                string[] p = line.Split(';');
                if (p.Length != 5 || !p.All(v => int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number))) continue;
                int[] row = p.Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                if (row[0] > now - Day && row[0] <= now && row.Skip(1).All(v => v >= Missing && v <= 150) && (history.Count == 0 || row[0] > history[history.Count - 1][0])) history.Add(row);
            }
        }
    }

    static void Save()
    {
        try { File.WriteAllLines(file, History.Select(h => string.Join(";", h))); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    sealed class Processor
    {
        long idle, total;

        public int Read()
        {
            long i, k, u;
            if (!GetSystemTimes(out i, out k, out u)) return Missing;
            long rest = i - idle, all = k + u - total;
            bool first = total == 0;
            idle = i;
            total = k + u;
            return first || all <= 0 ? Missing : (int)Math.Round(100.0 * (all - rest) / all);
        }
    }

    [StructLayout(LayoutKind.Sequential)] struct Memory { public int Length, Load; public long A, B, C, D, E, F, G; }
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory memory);
}
