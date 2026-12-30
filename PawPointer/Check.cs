using System.Diagnostics;
using System.IO;
using System.Linq;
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
    static readonly Sprites frames = new(Animal.All[0]); // 查影格編號用，每種動物都一樣
    static readonly StringWriter log = new();
    static void Is(string name, bool ok, object? got = null) { if (!ok) failed++; log.WriteLine($"{(ok ? "PASS" : "FAIL")} {name} {got}"); }

    public static int Run(string png)
    {
        const double dt = 1 / 60.0;
        Brain b = null!; double mx = 500, my = 500;
        void Go(double sec, Action<int>? each = null) { for (int i = 0; i < sec * 60; i++) { each?.Invoke(i); b.Step(dt, mx, my, 90, 0, 0, 1920, 1080); } }
        void New() { b = new(); mx = my = 500; Go(1); }

        New(); Is("停下來站在點後面", b.Act == Act.Stand, b.Act); Go(7); Is("過一會兒坐下", b.Act == Act.Sit, b.Act); New();
        Go(.4, _ => mx += 12); Is("移動時走路並面向右", b.Act == Act.Walk && b.FaceRight, b.Act);
        Go(.4, _ => mx -= 12); Is("往左走面向左", b.Act == Act.Walk && !b.FaceRight, b.Act);
        foreach (var (name, k) in new[] { ("左鍵左掌", 0), ("右鍵右掌", 1), ("中鍵雙掌", 2) })
        {
            New(); b.Down(mx, my, k); var seen = new List<int>(); bool lines = false; Go(.38, i => { if (i == 4) b.Up(k); int g = Sprites.SlapFrame(b.Pose); if (seen.Count == 0 || seen[seen.Count - 1] != g) seen.Add(g); lines |= b.Pose.Hit > 0; });
            Is($"{name}：抬手、舉高、拍地、冒短線", b.Act == Act.Swat && b.Pose.Paw == k && seen.Count >= 8 && seen[seen.Count - 1] == 9 && lines, string.Join(">", seen)); Go(1); Is($"{name}拍完站好", b.Act == Act.Stand, b.Act);
        }
        New(); b.Down(mx, my, 0); Go(1); Is("按住時手掌壓著點", b.Act == Act.Swat && Sprites.SlapFrame(b.Pose) == 6, b.Pose.Amount); b.Up(0); Go(1); Is("放開後收手", b.Act == Act.Stand, b.Act);
        New(); b.Wheel(-120); Go(.4); Is("滾輪往下翻滾", b.Act == Act.Roll && b.Pose.Angle > 0, b.Pose.Angle); New(); b.Wheel(120); Go(.4); Is("滾輪往上反方向翻滾", b.Pose.Angle < 0, b.Pose.Angle);
        foreach (var (name, wait, notches) in new[] { ("站著", 0.0, 1), ("站著連滾", 0.0, 6), ("坐著", 8.0, 1), ("睡著", 20.0, 1), ("來回滾", 0.0, -6) }) // 縮成球 → 滾 → 展開，每一格都接得上
            foreach (int dir in new[] { -120, 120 })
            {
                New(); Go(wait); Pose was = b.Pose; double most = 0, turn = 0, round = 0; int cuts = 0; bool full = false;
                double Ball(Pose p) => p.Act != Act.Roll ? 0 : p.Curl < 0 ? 1 : p.Curl;
                for (int i = 0; i < 240; i++)
                {
                    if (i % 8 == 0 && i / 8 < Math.Abs(notches)) b.Wheel(notches < 0 && i / 8 % 3 == 2 ? -dir : dir);
                    b.Step(dt, mx, my, 90, 0, 0, 1920, 1080); var p = b.Pose;
                    most = Math.Max(most, Math.Abs(Ball(p) - Ball(was))); full |= Ball(p) == 1;
                    double step = Math.IEEERemainder(p.Angle - was.Angle, 360); turn = Math.Max(turn, Math.Abs(step)); round += step;
                    if (p.Act == Act.Roll != (was.Act == Act.Roll) && (p.Act == Act.Roll ? was : p).Act is not (Act.Stand or Act.Walk) || p.Act == Act.Roll && was.Act != Act.Roll && (was.Low >= 0 && was.Low > .2 || was.Lie >= 0)) cuts++;
                    was = p;
                }
                Is($"{name}{(dir < 0 ? "往下" : "往上")}滾：頭尾都連得上", full && most < .13 && turn <= 15 && cuts == 0 && Math.Abs(Math.IEEERemainder(round, 360)) < .01 && b.Act == Act.Stand, $"縮放{most:0.00} 轉{turn:0}° 共{round:0}° 斷{cuts}");
            }
        New(); var sitting = new List<int>(); Go(7, _ => { if (b.Pose.Low >= 0) { int f = frames.Frame(b.Pose); if (!sitting.Contains(f)) sitting.Add(f); } }); Is("坐下有完整過程", sitting.Count == 5 && b.Act == Act.Sit, sitting.Count); sitting.Clear(); Go(.3, _ => { mx += 6; if (b.Pose.Low >= 0) sitting.Add(0); }); Is("站起來有過程", sitting.Count >= 5 && b.Act == Act.Walk, sitting.Count);
        New(); b.Down(mx, my, 0); Go(.3, _ => mx += 4); Is("拖曳時掌壓著點跟著走", b.Act == Act.Hold, b.Act); b.Up(0); Go(1); Is("放開恢復", b.Act == Act.Stand, b.Act);
        New(); Go(.9, i => mx += i / 6 % 2 == 0 ? 25 : -25); Is("搖晃頭暈", b.Act == Act.Dizzy, b.Act); Go(4); Is("頭暈會好", b.Act is Act.Stand or Act.Sit, b.Act);
        New(); var nap = new List<int>(); Act before = b.Act; int jump = 0;
        void Watch(int _) { if (b.Pose.Lie >= 0) { int f = frames.Frame(b.Pose); if (nap.Count > 0 && Math.Abs(f - nap[nap.Count - 1]) > 1) jump++; if (nap.Count == 0 || nap[nap.Count - 1] != f) nap.Add(f); } }
        Go(20, Watch); Is("久沒動就躺下睡著，14 格依序播完", b.Act == Act.Sleep && b.Pose.Lie < 0 && nap.Count == 14 && jump == 0, $"{b.Act} {nap.Count}格");
        nap.Clear(); double bedX = b.X; Go(.2, i => { mx += 10; Watch(i); }); Is("被叫醒先爬起來，還沒移動", Math.Abs(b.X - bedX) < 1 && nap.Count >= 6 && jump <= 1, $"{b.X - bedX:0.0} {nap.Count}格"); Go(.4, i => { mx += 10; Watch(i); }); Is("爬起來後追上去", b.Act == Act.Walk && b.X - bedX > 20 && b.Pose.Lie < 0, b.Act);
        New(); Go(20); b.Down(mx, my, 0); Go(.1); Is("睡著時點擊會立刻拍地", b.Act == Act.Swat, b.Act);
        // 全方位：從四面八方拉走鼠標，動物都從後面追上來、面向正確，並停在來的那一側
        foreach (var (name, vx, vy) in new[] { ("右", 1, 0), ("左", -1, 0), ("下", 0, 1), ("上", 0, -1), ("右下", 1, 1), ("左上", -1, -1) })
        {
            b = new(); mx = 900; my = 500; Go(1); Go(.5, _ => { mx += vx * 11; my += vy * 11; });
            bool walk = b.Act == Act.Walk, faces = (vx == 0 || b.FaceRight == vx > 0) && (vy <= 0 || b.Turn < 1.4) && (vy >= 0 || b.Turn > 1.75);
            Go(1.5); var q = b.Pose; double sx = (q.DotX - 100) / 200, sy = ((q.DotY - 100) / 200 - Brain.Floor) / Brain.Flat, d = Math.Sqrt(sx * sx + sy * sy);
            Is($"往{name}追：方向對，停在點旁邊", walk && faces && Math.Abs(d - b.Rest(b.Turn, 90)) < .06 && b.Turn < 1.95 && b.Act == Act.Stand, $"{b.Act} 面向{b.Turn:0.00} 距離{d:0.00}");
        }
        foreach (var a in Animal.All) Clear(a);
        foreach (int hz in new[] { 30, 144 }) { New(); for (int i = 0; i < hz * 4; i++) { if (i < hz) { mx += 700.0 / hz; my -= 300.0 / hz; } b.Step(1.0 / hz, mx, my, 90, 0, 0, 1920, 1080); } double hx = b.X, hy = b.Y; int acts = 0; for (int i = 0; i < hz * 3; i++) { b.Step(1.0 / hz, mx, my, 90, 0, 0, 1920, 1080); if (b.Act == Act.Walk) acts++; } Is($"{hz}Hz 停下後完全不抖", acts == 0 && Math.Abs(b.X - hx) + Math.Abs(b.Y - hy) < .5, acts); }
        foreach (int hz in new[] { 30, 60, 144 }) // 走 → 加速 → 跑 → 減速 → 站定，依序經過每一段，不會來回跳
        {
            b = new(); mx = 300; my = 500; for (int i = 0; i < hz; i++) b.Step(1.0 / hz, mx, my, 90, 0, 0, 3000, 1080);
            var gaits = new List<int>(); double fastest = 0, x0 = b.X;
            for (int i = 0; i < hz * 3; i++)
            {
                if (i < hz * 3 / 2) mx += 1500.0 / hz;
                b.Step(1.0 / hz, mx, my, 90, 0, 0, 3000, 1080); fastest = Math.Max(fastest, (b.X - x0) * hz); x0 = b.X;
                int gait = b.Act != Act.Walk ? 4 : b.Pose.Run < .17 ? 0 : b.Pose.Run < .5 ? 1 : b.Pose.Run < .84 ? 2 : 3;
                if (gaits.Count == 0 || gaits[gaits.Count - 1] != gait) gaits.Add(gait);
            }
            Is($"{hz}Hz 由走到跑再慢下來", string.Join("", gaits).TrimStart('4') is "0123210" + "4" && Math.Abs(mx - b.X) < 48, $"{string.Join(">", gaits)} 最快 {fastest:0} px/s");
        }
        New(); bool ran = false; Go(1.5, _ => { mx += 2; ran |= b.Running > 0; }); Is("鼠標慢慢移動時只用走的", !ran && b.Act == Act.Walk, b.Running);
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

        Markers();
        Resident.BeginTest(); Resident.Loop(1);
        mouse_event(0x800, 0, 0, 0, IntPtr.Zero); // 滾動量為 0 的滾輪事件，對其他程式沒有作用
        bool rolled = false; for (int i = 0; i < 12; i++) { Resident.Loop(.03); rolled |= Resident.CurrentAct == Act.Roll; }
        Is("收得到真實滑鼠事件", rolled, Resident.CurrentAct);
        var me = Process.GetCurrentProcess(); var c0 = me.TotalProcessorTime; var sw = Stopwatch.StartNew();
        Resident.Loop(6); me.Refresh();
        bool wpf = Array.Exists(AppDomain.CurrentDomain.GetAssemblies(), x => x.GetName().Name is "PresentationCore" or "PresentationFramework" or "WindowsBase" or "System.Drawing");
        Is("常駐部分沒有載入 WPF 與 GDI+", !wpf);
        log.WriteLine($"INFO CPU：單一核心的 {(me.TotalProcessorTime - c0).TotalSeconds / sw.Elapsed.TotalSeconds * 100:0.0}% ({Resident.CurrentAct})，工作集 {me.WorkingSet64 / 1048576.0:0.0} MB，私有 {me.PrivateMemorySize64 / 1048576.0:0.0} MB");
        Resident.EndTest();
        foreach (var a in Animal.All) Sprite(a);
        Animals();
        Window(png);
        File.WriteAllText(png + ".txt", log.ToString());
        return failed;
    }

    /// 用模擬的鼠標量效能，不受使用者當下有沒有動滑鼠影響
    public static void Bench(string file)
    {
        var o = new StringWriter(); var me = Process.GetCurrentProcess();
        Resident.BeginTest();
        void Run(string name, double sec, Func<double, (int, int)> f)
        {
            Resident.Fake = f; Resident.Loop(1.5); me.Refresh(); var c = me.TotalProcessorTime; int d = Resident.Draws, l = Resident.Loops; var sw = Stopwatch.StartNew();
            Resident.Loop(sec); me.Refresh(); double t = sw.Elapsed.TotalSeconds;
            o.WriteLine($"{name}\tCPU {(me.TotalProcessorTime - c).TotalSeconds / t * 100:0.0}%\t迴圈 {(Resident.Loops - l) / t:0}/s\t重畫 {(Resident.Draws - d) / t:0}/s\t工作集 {me.WorkingSet64 / 1048576.0:0.0}\t私有 {me.PrivateMemorySize64 / 1048576.0:0.0} MB\t{Resident.CurrentAct}");
        }
        Run("繞圈走", 8, t => (600 + (int)(250 * Math.Cos(t * 1.5)), 450 + (int)(200 * Math.Sin(t * 1.5))));
        Run("來回跑", 6, t => (900 + (int)(700 * Math.Sin(t * 2.2)), 500));
        Run("站著", 3, t => (600, 450)); Resident.Loop(2); Run("坐著", 4, t => (600, 450)); Resident.Loop(7); Run("睡覺", 4, t => (600, 450));
        Resident.EndTest();
        const int n = 90; var r = new Gfx.Renderer(Settings.Load().Animal); var px = new uint[n * n];
        unsafe { fixed (uint* p = px) for (int pass = 0; pass < 3; pass++) { var sw = Stopwatch.StartNew(); for (int i = 0; i < 1000; i++) r.Draw(p, n, new Pose(Act.Walk, i, pass == 1 ? 1 : i * .4), true); if (pass > 0) o.WriteLine($"{(pass == 1 ? "畫同一格" : "換格並畫")}\t{sw.Elapsed.TotalMilliseconds / 1000:0.000} ms"); } }
        File.WriteAllText(file, o.ToString());
    }

    // 真的把動物畫出來，數一數有幾個像素蓋到鼠標圖案：八個方向、三種大小，追逐中、停下、坐下、睡著、拍完之後
    static unsafe void Clear(Animal animal)
    {
        var r = new Gfx.Renderer(animal); string worst = "", why = "", slip = ""; int rest = 0, chase = 0, moving = 0, miss = 0;
        foreach (int n in new[] { 60, 100, 180 })
        {
            var px = new uint[n * n];
            foreach (int speed in new[] { 150, 400, 900 })
            for (int dir = 0; dir < 8; dir++)
            {
                double vx = Math.Sin(dir * Math.PI / 4), vy = Math.Cos(dir * Math.PI / 4), mx = 960, my = 540; int covered = 0; var b = new Brain();
                int Cover()
                {
                    fixed (uint* p = px) r.Draw(p, n, b.Pose, true, b.FaceRight);
                    double cx = mx - b.X + n / 2.0, cy = my - b.Y + n / 2.0; int c = 0;
                    for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { double ex = (x + .5 - cx) / 7.5, ey = (y + .5 - cy) / 6; if (ex * ex + ey * ey < 1 && px[y * n + x] >> 24 > 110) c++; }
                    return c;
                }
                void Go(double sec, double v) { for (int i = 0; i < sec * 60; i++) { mx += vx * v / 60; my += vy * v / 60; b.Step(1 / 60.0, mx, my, n, 0, 0, 1920, 1080); if (v > 0 && i % 2 == 0) { moving++; if (Cover() > 3) { chase++; covered += 2; } } } }
                void See(string when) { int c = Cover(); if (c > 0) { rest++; worst += $" {n}px方向{dir}{when}:{c}"; } }
                Go(1, 0); Go(400.0 / speed, speed); if (covered > 15) why += $" {n}px方向{dir}速度{speed}:{covered}格";
                Go(1.5, 0); See("站"); if (speed != 400) continue;
                b.Down(mx, my, 2); for (int i = 0; i < 9; i++) b.Step(1 / 60.0, mx, my, n, 0, 0, 1920, 1080);
                double sx = (mx - b.X) / n, sy = ((my - b.Y) / n - Brain.Floor) / Brain.Flat; if (Math.Abs(Math.Sqrt(sx * sx + sy * sy) - Brain.Reach) > .05) { miss++; slip += $" {n}px方向{dir} 差{sx:0.00},{sy:0.00} {b.Act}"; }
                b.Up(2); Go(1.5, 0); See("拍完"); Go(6, 0); See("坐"); Go(14, 0); if (b.Act != Act.Sleep) worst += " 沒睡"; See("睡");
            }
        }
        Is($"{animal.Name}停下、坐下、睡著、拍完都不遮住鼠標", rest == 0 && worst == "", $"{rest}次{worst}");
        Is($"{animal.Name}點擊時手掌仍拍在點上", miss == 0, slip);
        Is($"{animal.Name}追逐時最多只在起步擦過鼠標，不會一路遮住", why == "", $"{chase}/{moving}格{why}");
    }

    // 鼠標圖案：畫在灰底上確認中間是深色、外圈是白邊、四角透明(不會真的換掉鼠標)
    static unsafe void Markers()
    {
        foreach (var m in new[] { Marker.Paw, Marker.Dot })
        {
            var px = SystemCursor.Draw(m, 1, out int n); nint cur = Native.Cursor(px, n), dc = Native.CreateCompatibleDC(0);
            var bi = new Native.BITMAPINFO { Size = 40, W = n, H = -n, Planes = 1, Bits = 32 };
            nint dib = Native.CreateDIBSection(dc, ref bi, 0, out nint bits, 0, 0), old = Native.SelectObject(dc, dib); uint* p = (uint*)bits;
            for (int i = 0; i < n * n; i++) p[i] = 0x808080;
            Native.DrawIconEx(dc, 0, 0, cur, n, n, 0, 0, 3);
            int white = 0; for (int i = 0; i < n * n; i++) if ((p[i] & 0xFF) > 0xF0) white++;
            uint mid = p[n / 2 * n + n / 2 + n] & 0xFFFFFF, corner = p[0] & 0xFFFFFF;
            Is($"鼠標圖案 {m}：深色圖案、白邊、透明底", mid == 0x1E3432 && corner == 0x808080 && white > 10, $"{mid:X6} {corner:X6} 白{white}");
            Native.SelectObject(dc, old); Native.DeleteObject(dib); Native.DeleteDC(dc); Native.DestroyIcon(cur);
        }
    }

    // 動物的動作圖：每個動作都找得到圖、會動、轉向後左右相反、反覆繪製不漏記憶體
    static unsafe void Sprite(Animal animal)
    {
        const int n = 90; var r = new Gfx.Renderer(animal); var art = r.Art; Is($"{animal.Name}的圖從程式檔讀取，不佔記憶體", art.OnDisk);
        var px = new uint[n * n]; var back = new uint[n * n];
        var few = new List<string>(); var few2 = new List<string>(); int edge = 0;
        foreach (Act a in Enum.GetValues(typeof(Act)))
        {
            var used = new HashSet<int>(); int solid = int.MaxValue;
            for (int i = 0; i < 100; i++)
            {
                var pose = new Pose(a, i * .08, i * .5, i / 99.0, i * 37 - 1500, i * .031 * 1.01, i % 3);
                used.Add(art.Frame(pose));
                fixed (uint* p = px) r.Draw(p, n, pose, true, false, false);
                int c = 0; for (int k = 0; k < px.Length; k++) if (px[k] >> 24 > 200) c++;
                solid = Math.Min(solid, c);
                if (a != Act.Dizzy) for (int k = 0; k < n; k++) if ((px[k] | px[k * n] | px[k * n + n - 1] | px[(n - 1) * n + k]) >> 24 > 60) { edge++; if (!few2.Contains($"{a}{art.Frame(pose)}@{k}")) few2.Add($"{a}{art.Frame(pose)}@{k}"); break; }
            }
            if (solid < 550 || used.Count < a switch { Act.Sleep => 13, Act.Hold => 12, _ => 16 }) few.Add($"{a}:{used.Count}格/{solid}");
        }
        foreach (double run in new[] { .33, .67, 1 }) // 加速與跑步的每一格都要在畫布內
            for (int i = 0; i < 13 * 16; i++)
            {
                var pose = new Pose(Act.Walk, 0, i % 16 / 16.0 * 2 * Math.PI + .01, Turn: i / 16 * Math.PI / 12, Run: run);
                fixed (uint* p = px) r.Draw(p, n, pose, true, false, false);
                for (int k = 0; k < n; k++) if ((px[k] | px[k * n] | px[k * n + n - 1] | px[(n - 1) * n + k]) >> 24 > 60) { edge++; if (!few2.Contains($"跑{run}:{i}")) few2.Add($"跑{run}:{i}"); break; }
            }
        for (int i = 0; i < 13 * 32; i++) // 縮成球與翻滾，各方向都要在畫布內
        {
            int v = i % 32; double turn = i / 32 * Math.PI / 12; var pose = v < 8 ? new Pose(Act.Roll, 0, Turn: turn, Curl: (v + .5) / 8) : new Pose(Act.Roll, 0, Angle: (v - 7.5) * 15, Turn: turn);
            fixed (uint* p = px) r.Draw(p, n, pose, true, false, false);
            for (int k = 0; k < n; k++) if ((px[k] | px[k * n] | px[k * n + n - 1] | px[(n - 1) * n + k]) >> 24 > 60) { edge++; if (few2.Count < 9) few2.Add($"滾{i / 32}:{v}"); break; }
        }
        foreach (bool lying in new[] { false, true }) // 坐下與躺下的過程，各方向都要在畫布內
            for (int i = 0; i < 13 * 14; i++)
            {
                double v = i % 14 / 14.0, turn = i / 14 * Math.PI / 12; var pose = lying ? new Pose(Act.Sleep, 0, Turn: turn, Lie: v) : new Pose(Act.Sit, 0, Turn: turn, Low: v);
                fixed (uint* p = px) r.Draw(p, n, pose, true, false, false);
                for (int k = 0; k < n; k++) if ((px[k] | px[k * n] | px[k * n + n - 1] | px[(n - 1) * n + k]) >> 24 > 60) { edge++; break; }
            }
        Is($"{animal.Name}每個動作都有圖而且會動", few.Count == 0, string.Join(" ", few)); Is($"{animal.Name}沒有超出畫布被裁切", edge == 0, string.Join(" ", few2));
        fixed (uint* p = px) r.Draw(p, n, new Pose(Act.Walk, 1, 2), true, false, false);
        fixed (uint* p = back) r.Draw(p, n, new Pose(Act.Walk, 1, 2), true, true, false);
        int diff = 0; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (Math.Abs((int)(px[y * n + x] >> 24) - (int)(back[y * n + n - 1 - x] >> 24)) > 60) diff++;
        Is($"{animal.Name}轉向後左右相反", diff < 40, diff);
        var me = Process.GetCurrentProcess(); GC.Collect(); me.Refresh(); long m0 = me.PrivateMemorySize64; int h0 = me.HandleCount; var sw = Stopwatch.StartNew();
        for (int i = 0; i < 1500; i++) { fixed (uint* p = px) r.Draw(p, n, new Pose((Act)(i % 8), i, i * .6, i % 97 / 97.0, i * 13, i % 31 / 10.0, i % 3), true); if (i % 60 == 0) GC.Collect(0); }
        double ms = sw.Elapsed.TotalMilliseconds / 1500; GC.Collect(); me.Refresh();
        Is($"{animal.Name}畫 1500 張不漏記憶體", me.PrivateMemorySize64 - m0 < 6 << 20 && me.HandleCount - h0 < 20, $"{(me.PrivateMemorySize64 - m0) / 1048576.0:0.0} MB，每張 {ms:0.0} ms");
    }

    // 選動物：清單和內嵌的圖一一對應、設定記得住、切換後立刻換圖、來回切換不漏記憶體
    static void Animals()
    {
        var files = typeof(Check).Assembly.GetManifestResourceNames().Where(f => f.EndsWith(".sprites")).OrderBy(f => f); var list = Animal.All.Select(a => a.Id + ".sprites").OrderBy(f => f);
        Is("動物清單和動作圖一一對應", files.SequenceEqual(list), string.Join(" ", files));
        Is("各種動物的影格排法相同", Animal.All.All(a => { using var s = new Sprites(a); return Enumerable.Range(0, 800).All(i => { var p = new Pose((Act)(i % 8), i * .3, i, i % 9 / 9.0, i * 7, i % 31 / 10.0, i % 3); return s.Frame(p) == frames.Frame(p); }); }));
        var keep = Settings.Load(); var me = Process.GetCurrentProcess(); bool ok = true;
        void Pick(Animal a) { new Settings { Animal = a, Size = keep.Size, Marker = keep.Marker, Outline = keep.Outline }.Save(); Resident.Reload(); ok &= Resident.CurrentAnimal == a && Settings.Load().Animal == a; }
        foreach (var a in Animal.All) Pick(a);
        GC.Collect(); me.Refresh(); long m0 = me.PrivateMemorySize64; int h0 = me.HandleCount;
        // 分五輪各切換 60 次：真的漏會每一輪都增加；系統偶爾自己多開幾個控制代碼只會出現在某一輪
        var grew = new List<int>(); int h = h0;
        for (int round = 0; round < 5; round++) { for (int i = 0; i < 60; i++) Pick(Animal.All[i % Animal.All.Length]); GC.Collect(); GC.WaitForPendingFinalizers(); me.Refresh(); grew.Add(me.HandleCount - h); h = me.HandleCount; }
        keep.Save(); Resident.Reload();
        Is("選了就換、設定記得住", ok); Is("來回切換 300 次不漏記憶體", me.PrivateMemorySize64 - m0 < 4 << 20 && grew.Count(g => g > 0) < 3 && h - h0 < 60, $"{(me.PrivateMemorySize64 - m0) / 1048576.0:0.0} MB 控制代碼每輪 {string.Join(",", grew)}");
        Is("設定檔寫了不存在的動物時用第一種", Animal.Find("cat") == Animal.All[0] && Animal.Find(null) == Animal.All[0]);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Window(string png)
    {
        var w = new MainWindow { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = -9000 };
        w.Show(); Wait(.5);
        // 真的按每張卡片，看預覽、名稱與設定有沒有跟著換；最後還原設定
        var keep = Settings.Load(); var cards = w.Cards.Children.OfType<System.Windows.Controls.RadioButton>().ToArray(); bool picked = cards.Length == Animal.All.Length;
        for (int i = 0; i < cards.Length; i++) { cards[(i + 1) % cards.Length].IsChecked = true; Wait(.1); var a = Animal.All[(i + 1) % cards.Length]; picked &= Settings.Load().Animal == a && w.Preview.Animal == a && w.AnimalName.Text == a.Name && cards.Count(c => c.IsChecked == true) == 1; }
        Is("每張動物卡片都選得到", picked, cards.Length); cards[Animal.All.Length - 1].IsChecked = true; keep.Save(); Wait(.3);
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
