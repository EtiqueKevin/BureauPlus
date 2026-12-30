using System.Runtime.InteropServices;
using System.Text;
namespace BureauPlus;

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct WINDOWPOS { public IntPtr hwnd, after; public int x, y, cx, cy; public uint flags; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFOHEADER { public int Size, W, H; public short Planes, Bits; public int Comp, Img, XP, YP, Used, Imp; public int Pad0, Pad1, Pad2; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, W, H, Stride; public short Planes, Bits; public IntPtr Data; }

    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string name);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int he, uint f);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool SetProp(IntPtr h, string n, IntPtr v);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
    [DllImport("user32")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] public static extern bool LockWorkStation();
    [DllImport("kernel32")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [StructLayout(LayoutKind.Sequential)] public struct MEMORYSTATUS { public uint len, load; public ulong total, avail, tp, ap, tv, av, ae; }
    [DllImport("kernel32")] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUS m);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(int a, int n, StringBuilder s, int f);
    [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBin(IntPtr h, string root, uint f);
    [DllImport("shell32", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string p, IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory o);
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32", EntryPoint = "GetObjectW")] static extern int GetObject(IntPtr h, int n, out BITMAP b);
    [DllImport("gdi32")] static extern int GetDIBits(IntPtr dc, IntPtr bmp, uint start, uint lines, byte[] bits, ref BITMAPINFOHEADER bi, uint use);
    [DllImport("user32")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32")] static extern int ReleaseDC(IntPtr h, IntPtr dc);

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE s, int flags, out IntPtr hbm); }

    public static string WindowClass(IntPtr h) { var s = new StringBuilder(128); GetClassName(h, s, 128); return s.ToString(); }
    public static string WindowsWallpaper() { var s = new StringBuilder(520); SystemParametersInfo(0x73, 520, s, 0); return s.ToString(); }

    /// Icône (ou miniature) 256 px du shell, en BGRA prémultiplié. Sans la flèche de raccourci.
    public static (byte[] px, int w, int h)? ShellImage(string path, bool thumbnail)
    {
        SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out var f);
        IntPtr hbm = IntPtr.Zero;
        try
        {
            int hr = f.GetImage(new SIZE { W = 256, H = 256 }, thumbnail ? 0 : 4, out hbm);
            if (hr != 0 || hbm == IntPtr.Zero) return null;
            GetObject(hbm, Marshal.SizeOf<BITMAP>(), out var b);
            var bi = new BITMAPINFOHEADER { Size = 40, W = b.W, H = -b.H, Planes = 1, Bits = 32 };
            var px = new byte[b.W * b.H * 4];
            var dc = GetDC(IntPtr.Zero);
            try { GetDIBits(dc, hbm, 0, (uint)b.H, px, ref bi, 0); } finally { ReleaseDC(IntPtr.Zero, dc); }
            return (px, b.W, b.H);
        }
        finally { if (hbm != IntPtr.Zero) DeleteObject(hbm); Marshal.ReleaseComObject(f); }
    }
}
