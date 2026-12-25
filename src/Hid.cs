using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

interface ILine : IDisposable
{
    void Feature(byte[] report);
    void Output(byte[] report);
    void Read(byte[] report);
}

sealed class HidLine : ILine
{
    readonly SafeFileHandle handle;
    readonly Dictionary<int, int> sizes;
    int featureSize, outputSize;

    internal HidLine(SafeFileHandle handle, Dictionary<int, int> sizes) { this.handle = handle; this.sizes = sizes; }

    public static HidLine Open(int vendor, int product, int usagePage, Dictionary<int, int> sizes)
    {
        foreach (string path in Paths())
        {
            if (path.IndexOf(string.Format("vid_{0:x4}&pid_{1:x4}", vendor, product), StringComparison.OrdinalIgnoreCase) < 0) continue;
            var handle = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (!handle.IsInvalid)
            {
                var line = new HidLine(handle, sizes);
                if (line.Fits(vendor, product, usagePage)) return line;
            }
            handle.Dispose();
        }
        return null;
    }

    public void Feature(byte[] report)
    {
        Check(report);
        var buffer = new byte[featureSize];
        report.CopyTo(buffer, 0);
        if (!HidD_SetFeature(handle, buffer, buffer.Length)) throw new IOException("Feature " + report[0].ToString("x2"), Marshal.GetHRForLastWin32Error());
    }

    public void Output(byte[] report)
    {
        int written;
        if (report.Length != outputSize) throw new InvalidOperationException("Ausgabebericht mit falscher Länge");
        if (!WriteFile(handle, report, report.Length, out written, IntPtr.Zero)) throw new IOException("Output " + report[0].ToString("x2"), Marshal.GetHRForLastWin32Error());
    }

    public void Read(byte[] report)
    {
        Check(report);
        var buffer = new byte[featureSize];
        buffer[0] = report[0];
        if (!HidD_GetFeature(handle, buffer, buffer.Length)) throw new IOException("Lesen " + report[0].ToString("x2"), Marshal.GetHRForLastWin32Error());
        Array.Copy(buffer, report, report.Length);
    }

    public void Dispose() { handle.Dispose(); }

    void Check(byte[] report)
    {
        int size;
        if (!sizes.TryGetValue(report[0], out size) || size != report.Length) throw new InvalidOperationException("Bericht mit falscher Nummer oder Länge");
    }

    bool Fits(int vendor, int product, int usagePage)
    {
        var info = new Attributes { Size = 12 };
        if (!HidD_GetAttributes(handle, ref info) || info.Vendor != vendor || info.Product != product) return false;
        IntPtr data;
        if (!HidD_GetPreparsedData(handle, out data)) return false;
        try
        {
            var caps = new ushort[32];
            HidP_GetCaps(data, caps);
            if (caps[1] != usagePage) return false;
            outputSize = caps[3];
            featureSize = caps[4];
            short count = (short)caps[30];
            var values = new byte[72 * Math.Max(1, (int)count)];
            var bits = new Dictionary<int, int>();
            HidP_GetValueCaps(2, values, ref count, data);
            for (int i = 0; i < count; i++)
            {
                int id = values[i * 72 + 2], old;
                bits.TryGetValue(id, out old);
                bits[id] = old + BitConverter.ToUInt16(values, i * 72 + 18) * BitConverter.ToUInt16(values, i * 72 + 20);
            }
            foreach (var want in sizes)
            {
                int have;
                if (!bits.TryGetValue(want.Key, out have) || have / 8 + 1 != want.Value) return false;
            }
            return true;
        }
        finally { HidD_FreePreparsedData(data); }
    }

    static IEnumerable<string> Paths()
    {
        Guid hid;
        HidD_GetHidGuid(out hid);
        IntPtr set = SetupDiGetClassDevs(ref hid, null, IntPtr.Zero, 0x12);
        try
        {
            var item = new Interface { Size = Marshal.SizeOf(typeof(Interface)) };
            for (int i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hid, i, ref item); i++)
            {
                int size;
                SetupDiGetDeviceInterfaceDetail(set, ref item, IntPtr.Zero, 0, out size, IntPtr.Zero);
                IntPtr detail = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                    if (SetupDiGetDeviceInterfaceDetail(set, ref item, detail, size, out size, IntPtr.Zero)) yield return Marshal.PtrToStringUni(detail + 4);
                }
                finally { Marshal.FreeHGlobal(detail); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    [StructLayout(LayoutKind.Sequential)] struct Attributes { public int Size; public ushort Vendor, Product, Version; }
    [StructLayout(LayoutKind.Sequential)] struct Interface { public int Size; public Guid Class; public int Flags; public IntPtr Reserved; }

    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle handle, ref Attributes info);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr data);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, [Out] ushort[] caps);
    [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int kind, [Out] byte[] values, ref short count, IntPtr data);
    [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_SetFeature(SafeFileHandle handle, byte[] data, int size);
    [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_GetFeature(SafeFileHandle handle, byte[] data, int size);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle handle, byte[] data, int size, out int written, IntPtr overlapped);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFile(string path, uint access, int share, IntPtr security, int mode, int flags, IntPtr template);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid guid, string filter, IntPtr parent, int flags);
    [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid guid, int index, ref Interface item);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref Interface item, IntPtr detail, int size, out int needed, IntPtr info);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
}
