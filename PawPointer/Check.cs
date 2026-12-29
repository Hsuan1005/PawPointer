using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace PawPointer;

/// 開發用自我檢查：不更換鼠標、不移動滑鼠、不擷取螢幕
static class Check
{
    [DllImport("user32")] static extern void mouse_event(uint f, int x, int y, int d, IntPtr e);
    static int failed;
    static readonly StringWriter log = new();
    static void Is(string name, bool ok, object? got = null) { if (!ok) failed++; log.WriteLine($"{(ok ? "PASS" : "FAIL")} {name} {got}"); }

    public static int Run(string png)
    {
        const double dt = 1 / 60.0;
        Brain b = null!; double mx = 500, my = 500;
        void Go(double sec, Action<int>? each = null) { for (int i = 0; i < sec * 60; i++) { each?.Invoke(i); b.Step(dt, mx, my, 90, 0, 0, 1920, 1080); } }
        void New() { b = new(); mx = my = 500; Go(1); }

        New(); Is("停下來站在點後面", b.Act == Act.Stand, b.Act); Go(5); Is("過一會兒坐下", b.Act == Act.Sit, b.Act); New();
        Go(.4, _ => mx += 12); Is("移動時走路並面向右", b.Act == Act.Walk && b.FaceRight, b.Act);
        Go(.4, _ => mx -= 12); Is("往左走面向左", b.Act == Act.Walk && !b.FaceRight, b.Act);
        foreach (var (name, k) in new[] { ("左鍵左掌", 0), ("右鍵右掌", 1), ("中鍵雙掌", 2) })
        {
            New(); b.Down(mx, my, k); var seen = new List<int>(); bool lines = false; Go(.2, i => { if (i == 4) b.Up(k); int g = PetArt.Stage(b.Pose); if (seen.Count == 0 || seen[seen.Count - 1] != g) seen.Add(g); lines |= b.Pose.Hit > 0; });
            Is($"{name}：抬手、舉高、拍地、冒短線", b.Act == Act.Swat && b.Pose.Paw == k && string.Join("", seen) is "012" or "12" && lines, string.Join(">", seen)); Go(1); Is($"{name}拍完站好", b.Act == Act.Stand, b.Act);
        }
        New(); b.Down(mx, my, 0); Go(1); Is("按住時手掌壓著點", b.Act == Act.Swat && PetArt.Stage(b.Pose) == 2, b.Pose.Amount); b.Up(0); Go(.5); Is("放開後收手", b.Act == Act.Stand, b.Act);
        New(); b.Wheel(-120); Go(.1); Is("滾輪翻滾", b.Act == Act.Roll, b.Act);
        New(); b.Down(mx, my, 0); Go(.3, _ => mx += 4); Is("拖曳時掌壓著點跟著走", b.Act == Act.Hold, b.Act); b.Up(0); Go(1); Is("放開恢復", b.Act == Act.Stand, b.Act);
        New(); Go(.9, i => mx += i / 6 % 2 == 0 ? 25 : -25); Is("搖晃頭暈", b.Act == Act.Dizzy, b.Act); Go(4); Is("頭暈會好", b.Act is Act.Stand or Act.Sit, b.Act);
        New(); Go(16); Is("久沒動睡著", b.Act == Act.Sleep, b.Act); Go(.1, _ => mx += 10); Is("動了會醒", b.Act == Act.Walk, b.Act);
        // 全方位：從四面八方拉走鼠標，動物都從後面追上來、面向正確，並停在來的那一側
        foreach (var (name, vx, vy) in new[] { ("右", 1, 0), ("左", -1, 0), ("下", 0, 1), ("上", 0, -1), ("右下", 1, 1), ("左上", -1, -1) })
        {
            b = new(); mx = 900; my = 500; Go(1); Go(.5, _ => { mx += vx * 11; my += vy * 11; });
            bool walk = b.Act == Act.Walk, faces = (vx == 0 || b.FaceRight == vx > 0) && (vy <= 0 || b.Turn < 1.4) && (vy >= 0 || b.Turn > 1.75);
            Go(1.5); var q = b.Pose; double sx = (q.DotX - 100) / 200, sy = ((q.DotY - 100) / 200 - .265) / Brain.Flat, d = Math.Sqrt(sx * sx + sy * sy);
            Is($"往{name}追：方向對，停下時點在前掌、不擋住點", walk && faces && Math.Abs(d - .21) < .05 && b.Turn < 1.95 && b.Act == Act.Stand, $"{b.Act} 面向{b.Turn:0.00} 距離{d:0.00}");
        }
        foreach (int hz in new[] { 30, 144 }) { New(); for (int i = 0; i < hz * 4; i++) { if (i < hz) { mx += 700.0 / hz; my -= 300.0 / hz; } b.Step(1.0 / hz, mx, my, 90, 0, 0, 1920, 1080); } double hx = b.X, hy = b.Y; int acts = 0; for (int i = 0; i < hz * 3; i++) { b.Step(1.0 / hz, mx, my, 90, 0, 0, 1920, 1080); if (b.Act == Act.Walk) acts++; } Is($"{hz}Hz 停下後完全不抖", acts == 0 && Math.Abs(b.X - hx) + Math.Abs(b.Y - hy) < .5, acts); }
        New(); double wasX = b.X, wasY = b.Y; Go(.5, i => mx += i % 2 == 0 ? 2 : -2); Is("鼠標小幅移動時不亂跑", Math.Abs(b.X - wasX) + Math.Abs(b.Y - wasY) < 6, $"{b.X - wasX:0.0}");
        bool inside = true; double near = 99; b = new(); mx = my = 500; Go(1);
        foreach (var (cx, cy) in new[] { (0, 0), (1919, 0), (1919, 1079), (0, 1079), (960, 0), (0, 540) })
        {
            double fx = mx, fy = my; Go(.6, i => { mx = fx + (cx - fx) * (i + 1) / 36; my = fy + (cy - fy) * (i + 1) / 36; }); Go(1.5);
            inside &= b.X >= 30 && b.X <= 1920 - 30 && b.Y >= 36 && b.Y <= 1080 - 32; near = Math.Min(near, Math.Sqrt((mx - b.X) * (mx - b.X) + (my - b.Y - 9) * (my - b.Y - 9)));
        }
        Is("四個角落都留在螢幕內、不壓住鼠標", inside && near > 8, $"{near:0}");
        New(); mx = 1919; my = 1079; Go(2); Is("右下角不超出螢幕", b.X + 30 <= 1920 && b.Y + 28 <= 1080, $"{b.X:0},{b.Y:0}");

        double hid = 0; bool any = false;
        for (int i = 0; i < 300; i++) any |= Resident.ShouldHide(i % 4 == 0, true, dt, ref hid);
        Is("鼠標忽隱忽現時動物不閃", !any);
        for (int i = 0; i < 300; i++) any |= Resident.ShouldHide(false, false, dt, ref hid);
        Is("一般視窗打字時動物留著", !any);
        for (int i = 0; i < 60; i++) any = Resident.ShouldHide(false, true, dt, ref hid);
        Is("全螢幕持續隱藏時跟著隱藏", any);
        Is("鼠標出現就立刻回來", !Resident.ShouldHide(true, true, dt, ref hid));

        Resident.BeginTest(); Resident.Loop(1);
        mouse_event(0x800, 0, 0, 0, IntPtr.Zero); // 滾動量為 0 的滾輪事件，對其他程式沒有作用
        bool rolled = false; for (int i = 0; i < 12; i++) { Resident.Loop(.03); rolled |= Resident.CurrentAct == Act.Roll; }
        Is("收得到真實滑鼠事件", rolled, Resident.CurrentAct);
        var me = Process.GetCurrentProcess(); var c0 = me.TotalProcessorTime; var sw = Stopwatch.StartNew();
        Resident.Loop(6); me.Refresh();
        bool wpf = Array.Exists(AppDomain.CurrentDomain.GetAssemblies(), x => x.GetName().Name is "PresentationCore" or "PresentationFramework" or "WindowsBase");
        Is("常駐部分沒有載入 WPF", !wpf);
        log.WriteLine($"INFO CPU：單一核心的 {(me.TotalProcessorTime - c0).TotalSeconds / sw.Elapsed.TotalSeconds * 100:0.0}% ({Resident.CurrentAct})，工作集 {me.WorkingSet64 / 1048576.0:0.0} MB，私有 {me.PrivateMemorySize64 / 1048576.0:0.0} MB");
        Resident.EndTest();
        Sprite();
        Window(png);
        File.WriteAllText(png + ".txt", log.ToString());
        return failed;
    }

    // 小狼的動作圖：每個動作都找得到圖、會動、轉向後左右相反、反覆繪製不漏記憶體
    static unsafe void Sprite()
    {
        const int n = 90; var wolf = Pet.Find("wolf"); var art = Sprites.Get("wolf");
        using var r = new Gfx.Renderer(); var px = new uint[n * n]; var back = new uint[n * n];
        var few = new List<string>(); var few2 = new List<string>(); int edge = 0;
        foreach (Act a in Enum.GetValues(typeof(Act)))
        {
            var used = new HashSet<int>(); int solid = int.MaxValue;
            for (int i = 0; i < 100; i++)
            {
                var pose = new Pose(a, i * .08, i * .5, i / 99.0, i * 37 - 1500, i * .031 * 1.01, i % 3);
                used.Add(art.Frame(pose));
                fixed (uint* p = px) r.Draw(p, n, wolf, pose, true, false, false);
                int c = 0; for (int k = 0; k < px.Length; k++) if (px[k] >> 24 > 200) c++;
                solid = Math.Min(solid, c);
                if (a != Act.Dizzy && a != Act.Sleep) for (int k = 0; k < n; k++) if ((px[k] | px[k * n] | px[k * n + n - 1] | px[(n - 1) * n + k]) >> 24 > 60) { edge++; if (!few2.Contains($"{a}{art.Frame(pose)}@{k}")) few2.Add($"{a}{art.Frame(pose)}@{k}"); break; }
            }
            if (solid < 550 || used.Count < (a == Act.Sleep ? 1 : 4)) few.Add($"{a}:{used.Count}格/{solid}");
        }
        Is("小狼每個動作都有圖而且會動", few.Count == 0, string.Join(" ", few)); Is("小狼沒有超出畫布被裁切", edge == 0, string.Join(" ", few2));
        fixed (uint* p = px) r.Draw(p, n, wolf, new Pose(Act.Walk, 1, 2), true, false, false);
        fixed (uint* p = back) r.Draw(p, n, wolf, new Pose(Act.Walk, 1, 2), true, true, false);
        int diff = 0; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (Math.Abs((int)(px[y * n + x] >> 24) - (int)(back[y * n + n - 1 - x] >> 24)) > 60) diff++;
        Is("小狼轉向後左右相反", diff < 40, diff);
        var me = Process.GetCurrentProcess(); GC.Collect(); me.Refresh(); long m0 = me.PrivateMemorySize64; int h0 = me.HandleCount; var sw = Stopwatch.StartNew();
        for (int i = 0; i < 1500; i++) { fixed (uint* p = px) r.Draw(p, n, wolf, new Pose(Act.Walk, i, i * .6), true); if (i % 60 == 0) GC.Collect(0); }
        double ms = sw.Elapsed.TotalMilliseconds / 1500; sw.Restart(); for (int i = 0; i < 300; i++) fixed (uint* p = px) r.Draw(p, n, Pet.Find("shiba"), new Pose(Act.Walk, i, i * .6), true); double other = sw.Elapsed.TotalMilliseconds / 300; GC.Collect(); me.Refresh();
        Is("小狼畫 1500 張不漏記憶體", me.PrivateMemorySize64 - m0 < 6 << 20 && me.HandleCount - h0 < 20, $"{(me.PrivateMemorySize64 - m0) / 1048576.0:0.0} MB，每張 {ms:0.0} ms (柴犬 {other:0.0} ms)");
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Window(string png)
    {
        var w = new MainWindow { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = -9000 };
        w.Show(); Wait(.5);
        var root = (FrameworkElement)w.Content;
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen())
        {
            dc.DrawRectangle(w.Background, null, new Rect(0, 0, root.ActualWidth + 52, root.ActualHeight + 48));
            dc.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None }, null, new Rect(28, 24, root.ActualWidth, root.ActualHeight));
        }
        var bmp = new RenderTargetBitmap((int)root.ActualWidth + 52, (int)root.ActualHeight + 48, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(v);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
        using (var f = File.Create(png)) enc.Save(f);
    }

    static void Wait(double sec)
    {
        var f = new DispatcherFrame();
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(sec) };
        t.Tick += (_, _) => { t.Stop(); f.Continue = false; };
        t.Start(); Dispatcher.PushFrame(f);
    }
}
