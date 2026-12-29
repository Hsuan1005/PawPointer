using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
namespace PawPointer;

public static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct CURSORINFO { public int Size, Flags; public nint Cursor; public POINT Pos; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int Size; public RECT Monitor, Work; public int Flags; }
    [StructLayout(LayoutKind.Sequential)] public struct RAWINPUTDEVICE { public ushort Page, Usage; public uint Flags; public nint Target; }
    [StructLayout(LayoutKind.Sequential)] public struct RAWHEADER { public uint Type, Size; public nint Device, WParam; }
    [StructLayout(LayoutKind.Sequential)] public struct RAWMOUSE { public ushort Flags, Pad; public ushort Buttons; public short Data; public uint Raw; public int X, Y; public uint Extra; }
    [StructLayout(LayoutKind.Sequential)] public struct RAWINPUT { public RAWHEADER Header; public RAWMOUSE Mouse; }
    [StructLayout(LayoutKind.Sequential)] struct ICONINFO { public bool Icon; public int X, Y; public nint Mask, Color; }

    [DllImport("user32")] public static extern bool GetCursorInfo(ref CURSORINFO i);
    [DllImport("user32")] public static extern nint MonitorFromPoint(POINT p, int f);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(nint m, ref MONITORINFO i);
    [DllImport("shcore")] public static extern int GetDpiForMonitor(nint m, int type, out uint x, out uint y);
    [DllImport("user32")] public static extern uint GetDpiForSystem();
    [DllImport("user32")] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint f);
    [DllImport("user32", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode, SetLastError = true)] public static extern nint CreateWindowEx(uint ex, string cls, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint p);
    public delegate nint WndProc(nint h, uint msg, nint w, nint l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct WNDCLASS { public uint Style; public WndProc Proc; public int A, B; public nint Inst, Icon, Cursor, Back; public string? Menu; public string Name; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public nint H; public uint Msg; public nint W, L; public uint Time; public POINT P; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; }
    [StructLayout(LayoutKind.Sequential)] public struct BITMAPINFO { public int Size, W, H; public ushort Planes, Bits; public int Comp, Image, Xp, Yp, Used, Imp, Color; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct NOTIFYICONDATA { public int Size; public nint H; public uint Id, Flags, Callback; public nint Icon; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip; }
    [DllImport("user32", EntryPoint = "RegisterClassW", CharSet = CharSet.Unicode)] public static extern ushort RegisterClass(ref WNDCLASS c);
    [DllImport("user32", EntryPoint = "DefWindowProcW")] public static extern nint DefWindowProc(nint h, uint m, nint w, nint l);
    [DllImport("user32")] public static extern bool DestroyWindow(nint h);
    [DllImport("user32")] public static extern bool ShowWindow(nint h, int c);
    [DllImport("user32", EntryPoint = "PeekMessageW")] public static extern bool PeekMessage(out MSG m, nint h, uint a, uint b, uint r);
    [DllImport("user32", EntryPoint = "DispatchMessageW")] public static extern nint DispatchMessage(ref MSG m);
    [DllImport("user32")] public static extern uint MsgWaitForMultipleObjectsEx(uint n, nint h, uint ms, uint mask, uint flags);
    [DllImport("dwmapi")] public static extern int DwmFlush();
    [DllImport("user32")] public static extern bool UpdateLayeredWindow(nint h, nint dst, ref POINT p, ref SIZE s, nint src, ref POINT o, int key, ref uint blend, int f);
    [DllImport("gdi32")] public static extern nint CreateCompatibleDC(nint h);
    [DllImport("gdi32")] public static extern bool DeleteDC(nint h);
    [DllImport("gdi32")] public static extern nint SelectObject(nint dc, nint o);
    [DllImport("gdi32")] public static extern nint CreateDIBSection(nint dc, ref BITMAPINFO b, uint u, out nint bits, nint sec, uint off);
    [DllImport("shell32", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)] public static extern bool ShellNotifyIcon(int m, ref NOTIFYICONDATA d);
    [DllImport("kernel32", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)] public static extern nint GetModuleHandle(string? n);
    [DllImport("user32", EntryPoint = "LoadIconW")] public static extern nint LoadIcon(nint h, nint id);
    [DllImport("user32", EntryPoint = "RegisterWindowMessageW", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
    [DllImport("user32")] public static extern nint CreatePopupMenu();
    [DllImport("user32")] public static extern bool DestroyMenu(nint m);
    [DllImport("user32", EntryPoint = "AppendMenuW", CharSet = CharSet.Unicode)] public static extern bool AppendMenu(nint m, uint f, nint id, string t);
    [DllImport("user32")] public static extern int TrackPopupMenu(nint m, uint f, int x, int y, int r, nint h, nint rc);
    [DllImport("user32")] public static extern nint GetForegroundWindow();
    [DllImport("user32")] public static extern bool GetWindowRect(nint h, out RECT r);
    [DllImport("user32")] public static extern bool SetForegroundWindow(nint h);
    [DllImport("user32", EntryPoint = "FindWindowW", CharSet = CharSet.Unicode)] public static extern nint FindWindow(string? cls, string? name);
    [DllImport("user32", EntryPoint = "PostMessageW")] public static extern bool PostMessage(nint h, uint m, nint w, nint l);
    [DllImport("user32", EntryPoint = "SendMessageW")] public static extern nint SendMessage(nint h, uint m, nint w, nint l);
    [DllImport("user32")] public static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
    [DllImport("user32")] public static extern uint GetRawInputData(nint h, uint cmd, out RAWINPUT data, ref uint size, uint header);
    [DllImport("user32")] public static extern bool RegisterHotKey(nint h, int id, uint mod, uint vk);
    [DllImport("user32")] public static extern bool UnregisterHotKey(nint h, int id);
    [DllImport("user32")] static extern bool SetSystemCursor(nint cur, uint id);
    [DllImport("user32")] static extern bool SystemParametersInfo(uint a, uint b, nint c, uint d);
    [DllImport("user32")] static extern nint CreateIconIndirect(ref ICONINFO i);
    [DllImport("user32")] static extern bool GetIconInfo(nint h, out ICONINFO i);
    [DllImport("user32")] static extern bool DestroyIcon(nint h);
    [DllImport("gdi32")] public static extern bool DeleteObject(nint h);

    internal static void Reload() => SystemParametersInfo(0x57, 0, 0, 0); // SPI_SETCURSORS：從登錄檔重新載入

    internal static void Apply(Bitmap bmp, uint id)
    {
        nint icon = bmp.GetHicon();
        GetIconInfo(icon, out var ii);
        ii.Icon = false; ii.X = bmp.Width / 2; ii.Y = bmp.Height / 2; // 熱點在正中央
        nint cur = CreateIconIndirect(ref ii);
        DeleteObject(ii.Mask); DeleteObject(ii.Color); DestroyIcon(icon);
        if (cur != 0) SetSystemCursor(cur, id); // 系統接手並負責釋放 cur
    }
}

public enum Marker { Paw, Dot, Original }

/// 暫時替換系統鼠標。不寫入登錄檔，所以還原只要重新載入就好。
public static class SystemCursor
{
    const uint Arrow = 32512, Wait = 32514, Hand = 32649, AppStarting = 32650;

    public static void Restore() => Native.Reload();

    public static void Apply(Marker m, Color color)
    {
        Restore();
        if (m == Marker.Original) return;
        // 文字輸入與調整大小的鼠標保留原樣，因為它們的形狀本身就是提示
        using var normal = Draw(m, color, 1);
        using var hand = Draw(m, color, 1.35f);
        Native.Apply(normal, Arrow); Native.Apply(normal, AppStarting); Native.Apply(normal, Wait);
        Native.Apply(hand, Hand);
    }

    static Bitmap Draw(Marker m, Color color, float grow)
    {
        float s = Native.GetDpiForSystem() / 96f;
        int n = (int)Math.Round(32 * s);
        var b = new Bitmap(n, n, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(b);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(n / 2f, n / 2f); g.ScaleTransform(s * grow, s * grow * .8f); // 壓扁一點，像印在地上
        using var fill = new SolidBrush(color);
        void O(Brush br, float x, float y, float rx, float ry, float e) => g.FillEllipse(br, x - rx - e, y - ry - e, 2 * (rx + e), 2 * (ry + e));
        foreach (var (br, e) in new (Brush, float)[] { (Brushes.White, 1.6f), (fill, 0) })
        {
            if (m == Marker.Dot) { O(br, 0, 0, 4, 4, e); continue; }
            O(br, 0, 2, 4.4f, 3.6f, e);
            O(br, -5.6f, -2, 1.7f, 2.2f, e); O(br, -2, -5, 1.8f, 2.4f, e); O(br, 2, -5, 1.8f, 2.4f, e); O(br, 5.6f, -2, 1.7f, 2.2f, e);
        }
        return b;
    }
}
