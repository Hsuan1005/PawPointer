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
    [DllImport("user32", EntryPoint = "SetWindowLongW")] public static extern int SetWindowLong(nint h, int i, uint v);
    [DllImport("user32", EntryPoint = "GetWindowLongW")] public static extern uint GetWindowLong(nint h, int i);
    [DllImport("user32")] public static extern nint SetCapture(nint h);
    [DllImport("user32")] public static extern bool ReleaseCapture();
    [DllImport("user32", EntryPoint = "LoadCursorW")] public static extern nint LoadCursor(nint h, nint id);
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
    [DllImport("user32")] public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(nint h, out int process);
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
    [DllImport("user32")] public static extern bool DestroyIcon(nint h);
    [DllImport("user32")] public static extern bool DrawIconEx(nint dc, int x, int y, nint icon, int w, int h, uint step, nint brush, uint f);
    [DllImport("gdi32")] static extern nint CreateBitmap(int w, int h, uint planes, uint bits, byte[] data);
    [DllImport("kernel32")] static extern bool SetProcessWorkingSetSize(nint p, nint min, nint max);
    [DllImport("kernel32")] static extern nint GetCurrentProcess();
    /// 把啟動時用過、之後不再需要的記憶體還給系統
    public static void Trim() { GC.Collect(); SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1); }
    [DllImport("gdi32")] public static extern bool DeleteObject(nint h);

    internal static void Reload() => SystemParametersInfo(0x57, 0, 0, 0); // SPI_SETCURSORS：從登錄檔重新載入

    /// 由直接色(未乘透明度)的 BGRA 像素建立鼠標，熱點在正中央
    internal static unsafe nint Cursor(uint[] px, int n)
    {
        var bi = new BITMAPINFO { Size = 40, W = n, H = -n, Planes = 1, Bits = 32 };
        nint color = CreateDIBSection(0, ref bi, 0, out nint bits, 0, 0), mask = CreateBitmap(n, n, 1, 1, new byte[(n + 15) / 16 * 2 * n]);
        for (int i = 0; i < px.Length; i++) ((uint*)bits)[i] = px[i];
        var ii = new ICONINFO { X = n / 2, Y = n / 2, Mask = mask, Color = color };
        nint cur = CreateIconIndirect(ref ii);
        DeleteObject(mask); DeleteObject(color);
        return cur;
    }
    internal static void Apply(uint[] px, int n, uint id) { nint cur = Cursor(px, n); if (cur != 0) SetSystemCursor(cur, id); } // 系統接手並負責釋放 cur
}

public enum Marker { Paw, Dot, Original }

/// 暫時替換系統鼠標。不寫入登錄檔，所以還原只要重新載入就好。
public static class SystemCursor
{
    const uint Arrow = 32512, Wait = 32514, Hand = 32649, AppStarting = 32650;

    public static void Restore() { if (!Names.Test) Native.Reload(); }

    public static void Apply(Marker m)
    {
        Restore();
        if (m == Marker.Original || Names.Test) return;
        // 文字輸入與調整大小的鼠標保留原樣，因為它們的形狀本身就是提示
        var normal = Draw(m, 1, out int n); var hand = Draw(m, 1.35, out _);
        Native.Apply(normal, n, Arrow); Native.Apply(normal, n, AppStarting); Native.Apply(normal, n, Wait);
        Native.Apply(hand, n, Hand);
    }

    static readonly double[] dot = [0, 0, 4, 4], paw = [0, 2, 4.4, 3.6, -5.6, -2, 1.7, 2.2, -2, -5, 1.8, 2.4, 2, -5, 1.8, 2.4, 5.6, -2, 1.7, 2.2]; // 每個橢圓的中心與半徑

    /// 每個像素取 6x6 個點，算出深色圖案與白邊各佔多少
    public static uint[] Draw(Marker m, double grow, out int n)
    {
        double s = Native.GetDpiForSystem() / 96.0; n = (int)Math.Round(32 * s);
        var e = m == Marker.Dot ? dot : paw; var px = new uint[n * n]; const int Q = 6;
        for (int i = 0; i < px.Length; i++)
        {
            int fill = 0, edge = 0;
            for (int j = 0; j < Q * Q; j++)
            {
                double x = (i % n + (j % Q + .5) / Q - n / 2.0) / (s * grow), y = (i / n + (j / Q + .5) / Q - n / 2.0) / (s * grow * .8); // 壓扁一點，像印在地上
                bool a = false, b = false;
                for (int k = 0; k < e.Length; k += 4)
                {
                    double dx = x - e[k], dy = y - e[k + 1], rx = e[k + 2], ry = e[k + 3];
                    a |= dx * dx / (rx * rx) + dy * dy / (ry * ry) < 1; rx += 1.6; ry += 1.6; b |= dx * dx / (rx * rx) + dy * dy / (ry * ry) < 1;
                }
                if (a) fill++; else if (b) edge++;
            }
            int all = fill + edge; if (all == 0) continue;
            uint C(int ink) => (uint)((ink * fill + 255 * edge) / all);
            px[i] = (uint)(255 * all / (Q * Q)) << 24 | C(0x1E) << 16 | C(0x34) << 8 | C(0x32);
        }
        return px;
    }
}
