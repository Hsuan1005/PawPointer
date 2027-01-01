using System.Diagnostics;
using System.Runtime.InteropServices;
using PawPointer.Gfx;
using static PawPointer.Native;
namespace PawPointer;

/// 常駐部分：跟隨滑鼠的透明視窗、系統匣圖示、快速鍵。不可使用任何 WPF 型別，否則記憶體會大增。
public static unsafe class Resident
{
    public static readonly string ClassName = Names.Pet;
    // 設定視窗傳來的訊息
    public const uint MsgReload = 0x8001, MsgToggle = 0x8002, MsgQuit = 0x8003, MsgState = 0x8004;
    const uint MsgTray = 0x800A;

    static readonly WndProc proc = Proc; // 保留參考，避免被回收
    static readonly Stopwatch clock = Stopwatch.StartNew();
    static Renderer? art; // 圖還沒下載好時為 null，先不出現
    static Process? fetch; static string fetching = ""; static double nextFetch, nextUpdate = 20;
    static readonly uint taskbar = RegisterWindowMessage("TaskbarCreated");
    static Settings cfg = new();
    static Brain brain = new();
    static nint hwnd, dc, dib, oldDib; static uint* bits;
    static int n, wx, wy, draws;
    static bool on, fast, visible, hotkey, quit, testing;
    static double trimAt = double.NaN, last, lastDraw, lastTop, hiddenFor;
    static Act drawnAct; static bool drawnRight; static int drawnFrame, fakeX;

    public static Func<double, (int X, int Y)>? Fake; // 測試用的假鼠標位置
    public static int Draws => draws; public static int Loops;
    public static Act CurrentAct => brain.Act; public static Animal? CurrentAnimal => art?.Art.Animal;

    static void Create()
    {
        nint inst = GetModuleHandle(null);
        var wc = new WNDCLASS { Proc = proc, Inst = inst, Name = ClassName, Cursor = LoadCursor(0, 32649) };
        RegisterClass(ref wc);
        // LAYERED | TRANSPARENT | TOOLWINDOW | TOPMOST | NOACTIVATE：點擊直接穿透(自由走動時除外，見 Mode)
        hwnd = CreateWindowEx(0x080800A8, testing ? ClassName : wc.Name, "", 0x80000000, 0, 0, 1, 1, 0, 0, inst, 0);
        if (hwnd == 0) throw new System.ComponentModel.Win32Exception();
        dc = CreateCompatibleDC(0);
        Mode();
    }

    /// 跟著鼠標：視窗完全穿透，並接收所有滑鼠事件。自由走動：動物本身可以點、可以拖(透明處仍穿透)，不接收其他滑鼠事件
    static void Mode()
    {
        SetWindowLong(hwnd, -20, 0x08080088u | (cfg.Free ? 0u : 0x20u));
        var raw = new RAWINPUTDEVICE { Page = 1, Usage = 2, Flags = cfg.Free ? 1u : 0x100u, Target = cfg.Free ? 0 : hwnd };
        RegisterRawInputDevices([raw], 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    public static void Run(bool start)
    {
        Create();
        hotkey = !Names.Test && RegisterHotKey(hwnd, 1, 0x4003, 'P'); // Ctrl+Alt+P
        bool story = !Edition.Formal && !Names.Test && RegisterHotKey(hwnd, 2, 0x4003, 'S'); // Ctrl+Alt+S：Storybook
        Reload(); Tray(0); Switch(start); trimAt = clock.Elapsed.TotalSeconds + 4;
        try { Loop(double.MaxValue); }
        finally { Tray(2); UnregisterHotKey(hwnd, 1); if (story) UnregisterHotKey(hwnd, 2); Free(); }
    }

    /// 自我檢查用：只顯示動物，不換鼠標
    public static void BeginTest() { testing = true; Create(); Reload(); Switch(true); }
    public static void EndTest() { Switch(false); Free(); }
    static void Free() { DestroyWindow(hwnd); FreeDib(); DeleteDC(dc); }

    public static void Loop(double seconds)
    {
        double end = clock.Elapsed.TotalSeconds + seconds;
        while (!quit && clock.Elapsed.TotalSeconds < end)
        {
            while (PeekMessage(out var m, 0, 0, 0, 1)) DispatchMessage(ref m);
            if (quit) break;
            double t = clock.Elapsed.TotalSeconds; Chores(t);
            if (!on) { Wait(600000); continue; }
            Frame(t);
            if (t > trimAt) { trimAt = double.MaxValue; Trim(); }
            // 有動作時跟著螢幕更新；站著坐著時睡到尾巴該換下一張圖，睡覺時慢慢來，滑鼠一動就醒
            if (art == null) Wait(500);
            else if (!fast) Wait(brain.Act is Act.Stand or Act.Sit ? (uint)Math.Max(10, Math.Min(66, Math.Ceiling(art!.Art.Next(brain.Pose) * 1000))) : 66);
            else { DwmFlush(); if (clock.Elapsed.TotalSeconds - t < .003) Thread.Sleep(8); }
        }
    }
    static void Wait(uint ms) => MsgWaitForMultipleObjectsEx(0, 0, ms, 0x04FF, 4);

    public static void Reload()
    {
        var old = cfg;
        cfg = Settings.Load(); lastDraw = double.MinValue; bool none = art == null;
        if (!Store.Has(cfg.Animal)) { if (!cfg.Fresh) Fetch(); } // 還沒選過就先等使用者選
        else if (art == null) art = new(cfg.Animal); else art.Use(cfg.Animal);
        if (old.Free != cfg.Free) { ReleaseCapture(); brain.Release(); Mode(); fast = true; }
        if (on && (old.Marker != cfg.Marker || old.Free != cfg.Free || none && art != null)) { fast = true; ApplyCursor(); }
    }

    // 選到的動物還沒有圖：交給獨立程序下載，好了會傳來 MsgReload。這段時間原本的動物照常活動
    static void Fetch()
    {
        if (testing || Fetching && fetching == cfg.Animal.Id) return;
        fetch?.Dispose(); fetching = cfg.Animal.Id; fetch = Program.Start("--fetch " + fetching); nextFetch = clock.Elapsed.TotalSeconds + 300;
    }
    static bool Fetching => fetch is { HasExited: false };

    // 偶爾要做的事：下載失敗時重試、檢查更新
    static void Chores(double now)
    {
        if (testing) return;
        if (now > nextFetch) { nextFetch = now + 300; if (!cfg.Fresh && !Store.Has(cfg.Animal)) Fetch(); }
        if (now > nextUpdate) { nextUpdate = now + (Edition.Formal ? 21600 : 1800); if (cfg.Update) Program.Launch("--update"); }
    }

    static void ApplyCursor() { if (testing) return; if (cfg.Free || art == null) SystemCursor.Restore(); else SystemCursor.Apply(cfg.Marker); }

    static void Switch(bool value)
    {
        on = value;
        if (on) { if (!cfg.Free) brain = new(); last = clock.Elapsed.TotalSeconds; lastDraw = lastTop = double.MinValue; fast = true; ApplyCursor(); }
        else { Hide(); if (!testing) SystemCursor.Restore(); }
    }
    static void Hide() { if (visible) ShowWindow(hwnd, 0); visible = false; }

    static void Frame(double now)
    {
        double dt = now - last;
        if (art == null || dt < .004) return;
        last = now;
        var ci = new CURSORINFO { Size = sizeof(CURSORINFO) };
        if (!GetCursorInfo(ref ci)) { fast = false; return; } // 鎖定畫面等情況拿不到鼠標

        if (Fake != null) { var (fx, fy) = Fake(now); ci.Pos = new POINT { X = fx, Y = fy }; ci.Flags = 1; if (ci.Pos.X != fakeX) fast = true; fakeX = ci.Pos.X; }
        Loops++;
        bool free = cfg.Free;
        var spot = free && !brain.Held && brain.Placed ? new POINT { X = (int)brain.X, Y = (int)brain.Y } : ci.Pos; // 自由走動時看牠自己在哪個螢幕
        nint mon = MonitorFromPoint(spot, 2);
        var mi = new MONITORINFO { Size = sizeof(MONITORINFO) };
        GetMonitorInfo(mon, ref mi);
        bool shown = ci.Flags == 1;
        if (ShouldHide(shown, !shown && (ci.Flags == 2 && !free || Fullscreen(mi.Monitor)), dt, ref hiddenFor)) { Hide(); fast = false; return; }
        GetDpiForMonitor(mon, 0, out uint dpi, out _);
        int s = (int)(cfg.Size * dpi / 96);
        brain.Mark = (cfg.Marker == Marker.Original ? 16 : 8.5) * dpi / 96; // 原本的箭頭往右下延伸，要留多一點
        brain.Chases = art.Art.Chases; brain.Tricks = art.Art.Tricks; brain.Giddy = .35;
        if (free) brain.Roam(dt, ci.Pos.X, ci.Pos.Y, s, mi.Work.L, mi.Work.T, mi.Work.R, mi.Work.B);
        else brain.Step(dt, ci.Pos.X, ci.Pos.Y, s, mi.Monitor.L, mi.Monitor.T, mi.Monitor.R, mi.Monitor.B);
        var act = brain.Act;
        fast = brain.Busy || act is not (Act.Stand or Act.Sit or Act.Sleep) || brain.Pose.Low >= 0 || brain.Pose.Lie >= 0;

        int x = (int)Math.Round(brain.X - s / 2.0), y = (int)Math.Round(brain.Y - s / 2.0);
        // 換到下一格圖就立刻重畫；其他只有特效、睡覺的呼吸需要定時畫，站著坐著完全不必
        var pose = brain.Pose; int frame = art.Art.Frame(PetArt.Mirror(pose, brain.FaceRight));
        double gap = brain.Reeling || act is Act.Swat or Act.Dizzy or Act.Carry or Act.Sneeze or Act.Dig ? .015 : act == Act.Sleep ? .12 : 9;
        if (s != n || frame != drawnFrame || act != drawnAct || brain.FaceRight != drawnRight || now - lastDraw >= gap)
        {
            if (s != n) Resize(s);
            art.Draw(bits, n, pose, cfg.Outline, brain.FaceRight);
            if (++draws % 60 == 0) GC.Collect(0); // 主動清掉繪圖暫存，不讓它累積到數 MB
            lastDraw = now; drawnAct = act; drawnFrame = frame; drawnRight = brain.FaceRight;
            var pos = new POINT { X = wx = x, Y = wy = y }; var size = new SIZE { W = n, H = n }; var src = new POINT();
            uint blend = 0x01FF0000; // 使用圖片本身的透明度
            UpdateLayeredWindow(hwnd, 0, ref pos, ref size, dc, ref src, 0, ref blend, 2);
        }
        bool raise = now - lastTop > 2;
        if (raise) lastTop = now;
        if (raise || x != wx || y != wy) SetWindowPos(hwnd, -1, wx = x, wy = y, 0, 0, 0x0411); // NOSIZE | NOACTIVATE | NOSENDCHANGING
        if (!visible) { ShowWindow(hwnd, 8); visible = true; }
    }

    /// 打字時系統會讓鼠標忽隱忽現，動物不跟著閃；
    /// 只有全螢幕(遊戲、影片)或觸控時，鼠標持續隱藏一段時間才一起隱藏。
    public static bool ShouldHide(bool cursorShown, bool mayHide, double dt, ref double hiddenFor)
    {
        hiddenFor = cursorShown || !mayHide ? 0 : hiddenFor + dt;
        return hiddenFor > .8;
    }

    static bool Fullscreen(RECT m)
    {
        nint f = GetForegroundWindow();
        return f != 0 && GetWindowRect(f, out var r) && r.L <= m.L && r.T <= m.T && r.R >= m.R && r.B >= m.B;
    }

    static void Resize(int size)
    {
        FreeDib();
        n = size;
        var bi = new BITMAPINFO { Size = 40, W = n, H = -n, Planes = 1, Bits = 32 };
        dib = CreateDIBSection(dc, ref bi, 0, out nint p, 0, 0);
        bits = (uint*)p; oldDib = SelectObject(dc, dib);
    }
    static void FreeDib() { if (dib == 0) return; SelectObject(dc, oldDib); DeleteObject(dib); dib = 0; n = 0; }

    static nint Proc(nint h, uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case 0x00FF: if (on) Mouse(l); break; // WM_INPUT，仍需交給系統清理
            case 0x0201: if (cfg.Free && on) { if (!testing) SetCapture(h); var p = Cursor(); brain.Press(p.X, p.Y); fast = true; } return 0; // 按住動物
            case 0x0202: ReleaseCapture(); brain.Release(); fast = true; return 0;
            case 0x0215: brain.Release(); break; // 被其他視窗搶走滑鼠
            case 0x0205: Menu(); return 0;
            case 0x020A: if (cfg.Free) { brain.Wheel((short)(w >> 16)); fast = true; } return 0;
            case 0x0312: if (w == 2) OpenStory(); else Switch(!on); return 0; // WM_HOTKEY
            case 0x007E: if (on) ApplyCursor(); break; // WM_DISPLAYCHANGE
            case MsgReload: Reload(); return 0;
            case MsgToggle: Switch(!on); return 0;
            case MsgQuit: Quit(); return 0;
            case MsgState: return 4 | (on ? 1 : 0) | (hotkey ? 2 : 0) | (cfg.Free ? 8 : 0) | (Fetching ? 16 : 0) | (Array.IndexOf(Animal.All, CurrentAnimal) + 1) << 8;
            case MsgTray:
                if (l == 0x203) OpenSettings(); else if (l == 0x205) Menu();
                return 0;
            default: if (msg == taskbar && !testing) Tray(0); break;
        }
        return DefWindowProc(h, msg, w, l);
    }

    static void Mouse(nint l)
    {
        if (Fake != null) return;
        uint size = (uint)sizeof(RAWINPUT);
        if (GetRawInputData(l, 0x10000003, out var r, ref size, (uint)sizeof(RAWHEADER)) == uint.MaxValue || r.Header.Type != 0) return;
        fast = true;
        int b = r.Mouse.Buttons;
        for (int i = 0; i < 3; i++) if ((b & 2 << 2 * i) != 0) brain.Up(i); // 0 左、1 右、2 中
        for (int i = 0; i < 3; i++) if ((b & 1 << 2 * i) != 0)
        {
            var ci = new CURSORINFO { Size = sizeof(CURSORINFO) };
            GetCursorInfo(ref ci);
            brain.Down(ci.Pos.X, ci.Pos.Y, i);
        }
        if ((b & 0x400) != 0 && (r.Mouse.Data != 0 || testing)) brain.Wheel(r.Mouse.Data); // 檢查時送的是滾動量 0 的事件，平常使用的那份不理會
    }

    static POINT Cursor()
    {
        if (Fake != null) { var (x, y) = Fake(clock.Elapsed.TotalSeconds); return new POINT { X = x, Y = y }; }
        var ci = new CURSORINFO { Size = sizeof(CURSORINFO) }; GetCursorInfo(ref ci); return ci.Pos;
    }

    static void Quit() { Switch(false); quit = true; }

    static void Tray(int action)
    {
        if (Names.Test) return;
        var d = new NOTIFYICONDATA { Size = Marshal.SizeOf<NOTIFYICONDATA>(), H = hwnd, Id = 1, Flags = 7, Callback = MsgTray, Tip = "爪爪鼠標", Icon = LoadIcon(GetModuleHandle(null), 32512) };
        ShellNotifyIcon(action, ref d);
    }

    static void Menu()
    {
        nint m = CreatePopupMenu();
        AppendMenu(m, 0, 1, "開啟設定"); if (!Edition.Formal) AppendMenu(m, 0, 5, "Storybook\tCtrl+Alt+S"); AppendMenu(m, 0, 4, cfg.Free ? "跟著鼠標" : "自由走動"); AppendMenu(m, 0, 2, on ? "暫停" : "開始"); AppendMenu(m, 0, 3, "結束");
        var ci = new CURSORINFO { Size = sizeof(CURSORINFO) }; GetCursorInfo(ref ci);
        SetForegroundWindow(hwnd);
        int id = TrackPopupMenu(m, 0x100, ci.Pos.X, ci.Pos.Y, 0, hwnd, 0);
        DestroyMenu(m);
        if (id == 1) OpenSettings(); else if (id == 5) OpenStory(); else if (id == 2) Switch(!on); else if (id == 3) Quit(); else if (id == 4) { var c = Settings.Load(); c.Free = !cfg.Free; c.Save(); Reload(); }
    }

    public static nint Window => hwnd; public static Brain Pet => brain; // 檢查用
    static void OpenStory() { if (Edition.Formal) return; AllowSetForegroundWindow(-1); Program.Launch("--story"); } // 讓新視窗可以出現在最前面
    public static void OpenSettings() => Program.Launch("--settings");
}
