using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static PawPointer.ObjC;
namespace PawPointer;

/// Mac 的外殼：透明視窗、選單列圖示、讀取滑鼠。鼠標本身維持原樣，因為 macOS 沒有正式的方法在其他程式上換掉它。
/// 只讀滑鼠的位置、按鍵和滾輪，不讀鍵盤、不看螢幕，所以不需要任何權限；也不連網路
static unsafe class Program
{
    static readonly Stopwatch watch = Stopwatch.StartNew();
    static readonly string log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Logs", "PawPointer.log");
    static Pet pet = null!;
    static nint window, layer, timer, space, item, toggle; // item：選單列圖示
    static bool on = true, shown, monitored; static int errors, clicks; static nint buttons;
    static double nextReport = 10, lastReport, lastCpu;
    static CGRect screen;

    static int Main(string[] args)
    {
        if (args is ["--check", var to]) return Check.Run(to);
        if (!OperatingSystem.IsMacOS()) { Console.Error.WriteLine("這是 Mac 版"); return 1; }
        try { Directory.CreateDirectory(Path.GetDirectoryName(log)!); File.WriteAllText(log, ""); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        Log($"爪爪鼠標 Mac 試作版 {typeof(Program).Assembly.GetName().Version?.ToString(3)}，macOS {Environment.OSVersion.Version}，{RuntimeInformation.ProcessArchitecture}");
        try { Start(); return 0; }
        catch (Exception e) { Log("無法啟動：" + e); return 1; }
    }

    static void Log(string s) { try { File.AppendAllText(log, $"{DateTime.Now:HH:mm:ss} {s}\n"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }

    static void Start()
    {
        Store.Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Resources"));
        pet = new(Animal.All[0]); Log("圖檔正常");
        nint kit = NativeLibrary.Load("/System/Library/Frameworks/AppKit.framework/AppKit"); NativeLibrary.Load("/System/Library/Frameworks/QuartzCore.framework/QuartzCore");
        ((delegate* unmanaged[Cdecl]<nint, void>)NativeLibrary.GetExport(kit, "NSSetUncaughtExceptionHandler"))((nint)(delegate* unmanaged[Cdecl]<nint, void>)&Failed);
        nint pool = PoolPush();
        nint app = Send(Class("NSApplication"), "sharedApplication");
        Send(app, "setActivationPolicy:", 1); // 不出現在 Dock
        // 不讓系統把它當成閒置程式放慢；仍然允許電腦休眠
        Send(Send(Send(Class("NSProcessInfo"), "processInfo"), "beginActivityWithOptions:reason:", 0x00EFFFFF, Str("跟著鼠標")), "retain");
        MakeWindow(); MakeMenu(app); Listen(); Log("視窗、選單、滑鼠正常");

        space = Srgb;
        timer = CFRunLoopTimerCreate(0, CFAbsoluteTimeGetCurrent(), 1e6, 0, 0, &Tick, 0); // 每次執行完自己排下一次
        CFRunLoopAddTimer(CFRunLoopGetMain(), timer, CommonModes); // 選單打開時也繼續動
        PoolPop(pool);
        Send(app, "run");
    }

    static void MakeWindow()
    {
        var box = new CGRect { W = Pet.Size, H = Pet.Size };
        window = NewWindow(Send(Class("NSPanel"), "alloc"), box, 1 << 7); // 沒有邊框，出現時不搶走焦點
        Set(window, "setOpaque:", false); Set(window, "setHasShadow:", false); Set(window, "setIgnoresMouseEvents:", true); // 點擊直接穿透
        Set(window, "setHidesOnDeactivate:", false); Set(window, "setReleasedWhenClosed:", false);
        Send(window, "setBackgroundColor:", Send(Class("NSColor"), "clearColor"));
        Send(window, "setLevel:", 101); // 在一般視窗和選單上面
        Send(window, "setCollectionBehavior:", 1 | 1 << 4 | 1 << 6 | 1 << 8); // 每個桌面與全螢幕都看得到，不進入視窗切換
        nint view = Send(Send(Class("NSView"), "alloc"), "initWithFrame:", box);
        layer = Send(Send(Class("CALayer"), "layer"), "retain");
        Send(view, "setLayer:", layer); Set(view, "setWantsLayer:", true); // 先給圖層再開啟，系統就不會自己去畫它
        Send(window, "setContentView:", view);
    }

    static void MakeMenu(nint app)
    {
        nint target = Target("PawPointerMenu", ("toggle:", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&Toggle), ("showLog:", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&ShowLog));
        nint menu = New("NSMenu");
        nint Add(string title, string action, nint to)
        {
            nint i = Send(Send(Class("NSMenuItem"), "alloc"), "initWithTitle:action:keyEquivalent:", Str(title), Selector(action), Str(""));
            Send(i, "setTarget:", to); Send(menu, "addItem:", i); return i;
        }
        toggle = Add("暫停", "toggle:", target); Add("顯示紀錄檔", "showLog:", target);
        Send(menu, "addItem:", Send(Class("NSMenuItem"), "separatorItem")); Add("結束爪爪鼠標", "terminate:", app);
        item = Send(Send(Send(Class("NSStatusBar"), "systemStatusBar"), "statusItemWithLength:", -1.0), "retain");
        Send(Send(item, "button"), "setTitle:", Str("🐾")); Send(item, "setMenu:", menu);
    }

    // 接收其他程式上的滑鼠事件。只有鍵盤事件才需要使用者授權
    static void Listen()
    {
        long mask = 0; foreach (int t in (int[])[1, 2, 3, 4, 5, 6, 7, 22, 25, 26, 27]) mask |= 1L << t;
        nint m = Send(Class("NSEvent"), "addGlobalMonitorForEventsMatchingMask:handler:", (nint)mask, Block(&Mouse));
        monitored = m != 0; if (monitored) Send(m, "retain"); else Log("收不到滑鼠事件，改成定時查看按鍵");
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void Mouse(nint block, nint e)
    {
        try
        {
            if (!on) return;
            int type = (int)Send(e, "type");
            switch (type)
            {
                case 1: Press(0); break; case 2: pet.Brain.Up(0); break;
                case 3: Press(1); break; case 4: pet.Brain.Up(1); break;
                case 25: if (Send(e, "buttonNumber") == 2) Press(2); break;
                case 26: if (Send(e, "buttonNumber") == 2) pet.Brain.Up(2); break;
                case 22: // 手指離開後的慣性滑動不算；方向以手指或滾輪實際的方向為準
                    double dy = Number(e, "scrollingDeltaY"); if (Math.Abs(dy) < .5 || Send(e, "momentumPhase") != 0) return;
                    pet.Brain.Wheel(dy > 0 != Flag(e, "isDirectionInvertedFromDevice") ? 120 : -120); break;
            }
            if (!pet.Fast) { pet.Fast = true; CFRunLoopTimerSetNextFireDate(timer, CFAbsoluteTimeGetCurrent()); } // 馬上醒來
        }
        catch (Exception x) { Oops(x); }
    }
    static void Press(int button) { var p = Cursor(); pet.Brain.Down(p.X, p.Y, button); clicks++; }

    static CGPoint Cursor() { nint e = CGEventCreate(0); var p = CGEventGetLocation(e); CFRelease(e); return p; } // 以主螢幕左上角為原點

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void Tick(nint t, nint info)
    {
        nint pool = PoolPush();
        try { if (on) Frame(); } catch (Exception x) { Oops(x); }
        PoolPop(pool);
        CFRunLoopTimerSetNextFireDate(timer, CFAbsoluteTimeGetCurrent() + (on ? pet.Wait : 1e6));
    }

    static void Frame()
    {
        double now = watch.Elapsed.TotalSeconds; var p = Cursor();
        uint id, count; if (CGGetDisplaysWithPoint(p, 1, &id, &count) == 0 && count > 0) screen = CGDisplayBounds(id); else if (screen.W == 0) screen = CGDisplayBounds(CGMainDisplayID());
        if (!monitored) { nint b = Send(Class("NSEvent"), "pressedMouseButtons"); for (int i = 0; i < 3; i++) { nint bit = (nint)1 << i; if ((b & bit) != 0 && (buttons & bit) == 0) Press(i); else if ((b & bit) == 0 && (buttons & bit) != 0) pet.Brain.Up(i); } buttons = b; }
        if (pet.Step(now, p.X, p.Y, screen.X, screen.Y, screen.X + screen.W, screen.Y + screen.H, Math.Max(1, Number(window, "backingScaleFactor")))) Show();
        Send(window, "setFrameOrigin:", new CGPoint { X = pet.X, Y = CGDisplayBounds(CGMainDisplayID()).H - pet.Y - Pet.Size }); // 視窗的座標以主螢幕左下角為原點
        if (!shown) { Send(window, "orderFrontRegardless"); shown = true; }
        if (now > nextReport)
        {
            double cpu = CpuSeconds; Log($"記憶體 {Environment.WorkingSet / 1048576.0:0} MB，CPU {(cpu - lastCpu) / (now - lastReport) * 100:0.0}%，{pet.Brain.Act}，每點 {(double)pet.N / Pet.Size:0.#} 像素，點擊 {clicks} 次，畫 {pet.Draws} 次");
            lastCpu = cpu; lastReport = now; nextReport = now + (now < 300 ? 30 : 1800);
        }
    }

    // 把畫好的圖交給系統顯示
    static void Show()
    {
        nint data; fixed (uint* p = pet.Pixels) data = CFDataCreate(0, p, pet.Pixels.Length * 4);
        nint from = CGDataProviderCreateWithCFData(data), image = CGImageCreate(pet.N, pet.N, 8, 32, pet.N * 4, space, 2 | 2 << 12, from, 0, 1, 0); // 已乘透明度，位元組順序 BGRA
        nint t = Class("CATransaction"); Send(t, "begin"); Set(t, "setDisableActions:", true); // 直接換圖，不要淡入淡出
        Send(layer, "setContents:", image); Send(t, "commit");
        CFRelease(image); CFRelease(from); CFRelease(data);
    }

    static void Oops(Exception x) { if (errors++ < 5) Log("錯誤：" + x); }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void Failed(nint e) { Log($"系統錯誤：{Text(Send(e, "name"))} {Text(Send(e, "reason"))}"); }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void Toggle(nint self, nint sel, nint sender)
    {
        try
        {
            on = !on; Send(toggle, "setTitle:", Str(on ? "暫停" : "開始"));
            if (on) { pet.Fast = true; CFRunLoopTimerSetNextFireDate(timer, CFAbsoluteTimeGetCurrent()); } else { Send(window, "orderOut:", 0); shown = false; }
        }
        catch (Exception x) { Oops(x); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void ShowLog(nint self, nint sel, nint sender)
    {
        try { Send(Send(Class("NSWorkspace"), "sharedWorkspace"), "selectFile:inFileViewerRootedAtPath:", Str(log), Str("")); } catch (Exception x) { Oops(x); }
    }
}
