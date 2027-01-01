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

    /// part：空白 = 全部；main = 和動物無關的；story = Storybook；動物代號 = 只檢查那隻的圖。分開才能同時跑
    public static int Run(string png, string part = "")
    {
        foreach (var a in Animal.All) if (part == "" || part == a.Id) { Faints(a); Rise(a); Sprite(a); Smooth(a); Tail(a); Tricks(a); }
        if (part is "" or "story") Stories(png);
        if (part is not ("" or "main")) { File.WriteAllText(png + ".txt", log.ToString()); return failed; }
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
        New(); var sitting = new List<int>(); Go(7, _ => { if (b.Pose.Low >= 0) { int f = frames.Frame(b.Pose); if (!sitting.Contains(f)) sitting.Add(f); } }); Is("坐下有完整過程", sitting.Count >= 15 && b.Act == Act.Sit, sitting.Count); sitting.Clear(); Go(.3, _ => { mx += 6; if (b.Pose.Low >= 0) sitting.Add(0); }); Is("站起來有過程", sitting.Count >= 5 && b.Act == Act.Walk, sitting.Count);
        New(); b.Down(mx, my, 0); Go(.3, _ => mx += 4); Is("拖曳時掌壓著點跟著走", b.Act == Act.Hold, b.Act); b.Up(0); Go(1); Is("放開恢復", b.Act == Act.Stand, b.Act);
        New(); Go(2.3, i => mx += i / 6 % 2 == 0 ? 25 : -25); Is("搖晃後踉蹌幾步才坐下", b.Act is Act.Walk or Act.Stand && b.Reeling, b.Act); Go(1.3); Is("搖晃頭暈", b.Act == Act.Dizzy, b.Act); Go(4); Is("頭暈會好", b.Act is Act.Stand or Act.Sit, b.Act);
        New(); var nap = new List<int>(); Act before = b.Act; int jump = 0;
        void Watch(int _) { if (b.Pose.Lie >= 0) { int f = frames.Frame(b.Pose); if (nap.Count > 0 && Math.Abs(f - nap[nap.Count - 1]) > 1) jump++; if (nap.Count == 0 || nap[nap.Count - 1] != f) nap.Add(f); } }
        Go(20, Watch); Is("久沒動就躺下睡著，14 格依序播完", b.Act == Act.Sleep && b.Pose.Lie < 0 && nap.Count == 14 && jump == 0, $"{b.Act} {nap.Count}格");
        nap.Clear(); double bedX = b.X; Go(.2, i => { mx += 10; Watch(i); }); Is("被叫醒先爬起來，還沒移動", Math.Abs(b.X - bedX) < 1 && nap.Count >= 6 && jump <= 1, $"{b.X - bedX:0.0} {nap.Count}格"); Go(.7, i => { mx += 10; Watch(i); }); Is("爬起來後追上去", b.Act == Act.Walk && b.X - bedX > 20 && b.Pose.Lie < 0, b.Act);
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

        Free();
        Markers();
        var mine = Settings.Load(); var plain = Settings.Load(); plain.Free = false; plain.Save(); // 不管原本的設定是什麼，都從跟著鼠標開始檢查
        Resident.BeginTest(); Resident.Loop(1);
        bool rolled = false;
        for (int k = 0; k < 4 && !rolled; k++) // 使用者剛好在點滑鼠時會蓋掉翻滾，所以多試幾次
        {
            mouse_event(0x800, 0, 0, 0, IntPtr.Zero); // 滾動量為 0 的滾輪事件，對其他程式沒有作用
            for (int i = 0; i < 12; i++) { Resident.Loop(.03); rolled |= Resident.CurrentAct == Act.Roll; }
        }
        Is("收得到真實滑鼠事件", rolled, Resident.CurrentAct);
        var me = Process.GetCurrentProcess(); var c0 = me.TotalProcessorTime; var sw = Stopwatch.StartNew();
        Resident.Loop(6); me.Refresh();
        bool wpf = Array.Exists(AppDomain.CurrentDomain.GetAssemblies(), x => x.GetName().Name is "PresentationCore" or "PresentationFramework" or "WindowsBase" or "System.Drawing");
        Is("常駐部分沒有載入 WPF 與 GDI+", !wpf);
        log.WriteLine($"INFO CPU：單一核心的 {(me.TotalProcessorTime - c0).TotalSeconds / sw.Elapsed.TotalSeconds * 100:0.0}% ({Resident.CurrentAct})，工作集 {me.WorkingSet64 / 1048576.0:0.0} MB，私有 {me.PrivateMemorySize64 / 1048576.0:0.0} MB");
        log.WriteLine("INFO 版別：" + Edition.Name);
        FreeWindow();
        Resident.EndTest(); mine.Save();
        Updates(); Shaking(); Woozy(); Rolling(); Follow();
        Boot();
        Animals();
        Window(png);
        File.WriteAllText(png + ".txt", log.ToString());
        return failed;
    }

    /// 用模擬的鼠標量效能，不受使用者當下有沒有動滑鼠影響
    public static void Bench(string file, bool idle = false)
    {
        var o = new StringWriter(); var me = Process.GetCurrentProcess();
        Resident.BeginTest();
        void Run(string name, double sec, Func<double, (int, int)> f)
        {
            Resident.Fake = f; Resident.Loop(1.5); me.Refresh(); var c = me.TotalProcessorTime; int d = Resident.Draws, l = Resident.Loops; var sw = Stopwatch.StartNew();
            Resident.Loop(sec); me.Refresh(); double t = sw.Elapsed.TotalSeconds;
            o.WriteLine($"{name}\tCPU {(me.TotalProcessorTime - c).TotalSeconds / t * 100:0.0}%\t迴圈 {(Resident.Loops - l) / t:0}/s\t重畫 {(Resident.Draws - d) / t:0}/s\t工作集 {me.WorkingSet64 / 1048576.0:0.0}\t私有 {me.PrivateMemorySize64 / 1048576.0:0.0} MB\t{Resident.CurrentAct}");
        }
        if (idle) { Run("待機搖尾巴", 45, t => (600 + (int)(t / 11) % 2, 450)); Resident.EndTest(); File.WriteAllText(file, o.ToString()); return; } // 每 11 秒輕碰一下滑鼠，才不會睡著
        Run("繞圈走", 8, t => (600 + (int)(250 * Math.Cos(t * 1.5)), 450 + (int)(200 * Math.Sin(t * 1.5))));
        Run("來回跑", 6, t => (900 + (int)(700 * Math.Sin(t * 2.2)), 500));
        Run("站著", 3, t => (600, 450)); Resident.Loop(2); Run("坐著", 4, t => (600, 450)); Resident.Loop(7); Run("睡覺", 4, t => (600, 450));
        var keep = Settings.Load(); var set = Settings.Load(); set.Free = true; set.Save(); Resident.Reload(); Run("自由走動", 40, t => (600, 450)); keep.Save();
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
        const int n = 90; var r = new Gfx.Renderer(animal); var art = r.Art; Is($"{animal.Name}的圖和清單的雜湊值相同", Download.HashOf(Store.PathOf(animal)) == Store.Known[animal.Id]);
        var px = new uint[n * n]; var back = new uint[n * n];
        var few = new List<string>(); var few2 = new List<string>(); int edge = 0;
        foreach (Act a in Enum.GetValues(typeof(Act)))
        {
            if (a is Act.Chase or Act.Sneeze or Act.Dig or Act.Bite) continue; // 另外檢查
            var used = new HashSet<int>(); int solid = int.MaxValue;
            for (int i = 0; i < 100; i++)
            {
                var pose = new Pose(a, i * .08, i * .5, i / 99.0, i * 37 - 1500, i * .031 * 1.01, i % 3, Lift: i % 4 == 0 ? i / 99.0 : 1, FromSit: i % 8 == 0, Swing: a == Act.Carry ? i % 45 - 22 : (i % 45 - 22) / (a == Act.Sit ? 1.6 : 4.0), Shut: a == Act.Sit && i % 2 == 1, Toss: Math.Sin(i)); // 站在地上時最多斜 5.5 度，跌坐時會往後倒
                used.Add(art.Frame(pose));
                fixed (uint* p = px) r.Draw(p, n, pose, true, false, false);
                int c = 0; for (int k = 0; k < px.Length; k++) if (px[k] >> 24 > 200) c++;
                solid = Math.Min(solid, c);
                if (a != Act.Dizzy) for (int k = 0; k < n; k++) if ((px[k] | px[k * n] | px[k * n + n - 1] | px[(n - 1) * n + k]) >> 24 > 60) { edge++; if (!few2.Contains($"{a}{art.Frame(pose)}@{k}")) few2.Add($"{a}{art.Frame(pose)}@{k}"); break; }
            }
            if (solid < 550 || used.Count < a switch { Act.Sleep => 13, Act.Hold => 12, Act.Carry => 16, _ => 16 }) few.Add($"{a}:{used.Count}格/{solid}");
        }
        foreach (double run in new[] { .33, .67, 1 }) // 加速與跑步的每一格都要在畫布內
            for (int i = 0; i < 13 * 16; i++)
            {
                var pose = new Pose(Act.Walk, 0, i % 16 / 16.0 * 2 * Math.PI + .01, Turn: i / 16 * Math.PI / 12, Run: run);
                fixed (uint* p = px) r.Draw(p, n, pose, true, false, false);
                for (int k = 0; k < n; k++) if ((px[k] | px[k * n] | px[k * n + n - 1] | px[(n - 1) * n + k]) >> 24 > 60) { edge++; if (!few2.Contains($"跑{run}:{i}")) few2.Add($"跑{run}:{i}"); break; }
            }
        for (int i = 0; i < 13 * 52; i++) // 縮成球與翻滾，各方向都要在畫布內
        {
            int v = i % 52; double turn = i / 52 * Math.PI / 12; var pose = v < 28 ? new Pose(Act.Roll, 0, Angle: v % 2 * 2 - 1, Turn: turn, Curl: (v / 2 + .5) / 14) : new Pose(Act.Roll, 0, Angle: (v - 27.5) * 15, Turn: turn);
            fixed (uint* p = px) r.Draw(p, n, pose, true, false, false);
            for (int k = 0; k < n; k++) if ((px[k] | px[k * n] | px[k * n + n - 1] | px[(n - 1) * n + k]) >> 24 > 60) { edge++; if (few2.Count < 9) few2.Add($"滾{i / 52}:{v}"); break; }
        }
        for (int i = 0; i < 13 * 16 * 5; i++) // 被抱著左右搖晃
        {
            var pose = new Pose(Act.Carry, 0, i % 16 / 16.0 * 2 * Math.PI + .01, Turn: i / 80 * Math.PI / 12, Lift: i / 80 == 3 && i % 3 == 0 ? .5 : 1, Swing: (i / 16 % 5 - 2) * 11, Woozy: i / 80 == 3);
            fixed (uint* p = px) r.Draw(p, n, pose, true, false, false);
            for (int k = 0; k < n; k++) if ((px[k] | px[k * n] | px[k * n + n - 1] | px[(n - 1) * n + k]) >> 24 > 60) { edge++; if (few2.Count < 9) few2.Add($"抱{i / 80}:{i % 80}"); break; }
        }
        foreach (bool lying in new[] { false, true }) // 坐下與躺下的過程，各方向都要在畫布內
            for (int i = 0; i < 13 * 14; i++)
            {
                double v = i % 14 / 14.0, turn = i / 14 * Math.PI / 12; var pose = lying ? new Pose(Act.Sleep, 0, Turn: turn, Lie: v) : new Pose(Act.Sit, 0, Turn: turn, Low: v);
                fixed (uint* p = px) r.Draw(p, n, pose, true, false, false);
                for (int k = 0; k < n; k++) if ((px[k] | px[k * n] | px[k * n + n - 1] | px[(n - 1) * n + k]) >> 24 > 60) { edge++; break; }
            }
        int late = 0, seen = 0, step = 0; // 搖尾巴：算好的時間一到就剛好換圖，而且一次只換一張
        foreach (var a in new[] { Act.Stand, Act.Sit })
            for (double t = .01; t < 12; )
            {
                double wait = art.Next(new Pose(a, t)); int f = art.Frame(new Pose(a, t));
                if (wait > .004 && art.Frame(new Pose(a, t + wait - .002)) != f) late++;
                t += Math.Max(.01, Math.Min(.066, wait + .001)); seen++;
                var pose = new Pose(a, t); int g = art.Frame(pose); if (g != f) step++;
            }
        Is($"{animal.Name}搖尾巴準時換圖", late == 0 && step > 280, $"{step / 24.0:0.0} 張/秒，醒來 {seen / 24.0:0.0} 次/秒，晚了 {late} 次");
        Is($"{animal.Name}每個動作都有圖而且會動", few.Count == 0, string.Join(" ", few)); Is($"{animal.Name}沒有超出畫布被裁切", edge == 0, string.Join(" ", few2));
        fixed (uint* p = px) r.Draw(p, n, new Pose(Act.Walk, 1, 2), true, false, false);
        fixed (uint* p = back) r.Draw(p, n, new Pose(Act.Walk, 1, 2), true, true, false);
        int diff = 0; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (Math.Abs((int)(px[y * n + x] >> 24) - (int)(back[y * n + n - 1 - x] >> 24)) > 60) diff++;
        Is($"{animal.Name}轉向後左右相反", diff < 40, diff);
        var me = Process.GetCurrentProcess(); GC.Collect(); me.Refresh(); long m0 = me.PrivateMemorySize64; int h0 = me.HandleCount; var sw = Stopwatch.StartNew();
        for (int i = 0; i < 1500; i++) { fixed (uint* p = px) r.Draw(p, n, new Pose((Act)(i % 9), i, i * .6, i % 97 / 97.0, i * 13, i % 31 / 10.0, i % 3), true); if (i % 60 == 0) GC.Collect(0); }
        double ms = sw.Elapsed.TotalMilliseconds / 1500; GC.Collect(); me.Refresh();
        Is($"{animal.Name}畫 1500 張不漏記憶體", me.PrivateMemorySize64 - m0 < 6 << 20 && me.HandleCount - h0 < 20, $"{(me.PrivateMemorySize64 - m0) / 1048576.0:0.0} MB，每張 {ms:0.0} ms");
    }

    // 自由走動：各種亂數各走 10 分鐘，看牠會不會亂跳、滑步、跑出桌面，以及點、拖、滾的反應
    static void Free()
    {
        const double n = 90; var acts = new HashSet<Act>(); string bad = ""; double fast = 0, up = 0, rest = 0; int seeds = 12, narrow = 0, runs = 0; Brain b = null!;
        for (int seed = 0; seed < seeds; seed++)
        {
            int hz = seed % 3 == 0 ? 30 : seed % 3 == 1 ? 60 : 144; b = new(seed); double x0 = 9999, x1 = 0, y0 = 9999, y1 = 0, px = double.NaN, py = 0; int slide = 0, cuts = 0; bool ran = false; Pose was = default;
            for (int i = 0; i < hz * 600; i++)
            {
                b.Roam(1.0 / hz, 5, 5, n, 0, 0, 1920, 1040); var p = b.Pose; acts.Add(p.Act); ran |= p.Run == 1; up = Math.Max(up, p.Turn);
                if (!double.IsNaN(px))
                {
                    double go = Math.Sqrt((b.X - px) * (b.X - px) + Math.Pow((b.Y - py) / Brain.Flat, 2)); fast = Math.Max(fast, go * hz / n);
                    if (go * hz > n * .35 && p.Act != Act.Walk) slide++;
                    if (p.Act != Act.Walk && p.Act != was.Act && was.Act != Act.Walk && (p.Act, was.Act) is not ((Act.Sit, Act.Stand) or (Act.Stand, Act.Sit) or (Act.Sleep, Act.Sit) or (Act.Stand, Act.Sleep) or (Act.Roll, Act.Stand) or (Act.Stand, Act.Roll))) { cuts++; bad += $" {was.Act}>{p.Act}"; }
                }
                if (p.Act is not Act.Walk) rest += 1.0 / hz;
                was = p; px = b.X; py = b.Y; x0 = Math.Min(x0, b.X); x1 = Math.Max(x1, b.X); y0 = Math.Min(y0, b.Y); y1 = Math.Max(y1, b.Y);
            }
            if (x0 < n * .33 || x1 > 1920 - n * .33 || y0 < n * .39 || y1 > 1040 - n * .35) bad += $" 出界{seed}"; if (slide > 0) bad += $" 滑步{seed}:{slide}"; if (x1 - x0 < 700) narrow++; if (ran) runs++;
        }
        Is("自由走動：不出桌面、不滑步、動作接得上", bad == "", bad);
        Is("自由走動：會走會跑、坐下、睡覺、翻滾、往各方向", runs == seeds && narrow == 0 && up > 2.8 && acts.IsSupersetOf(new[] { Act.Walk, Act.Stand, Act.Sit, Act.Sleep, Act.Roll }), $"{string.Join(" ", acts)} 最快 {fast:0.0} 倍身長/秒，休息佔 {rest / seeds / 6:0}%");
        void Go(double sec, double mx, double my, Action<int>? each = null) { for (int i = 0; i < sec * 60; i++) { each?.Invoke(i); b.Roam(1 / 60.0, mx, my, n, 0, 0, 1920, 1040); } }
        void Until(Func<bool> f, string what) { Go(1, 5, 5); for (int i = 0; i < 60 * 1200 && !f(); i++) b.Roam(1 / 60.0, 5, 5, n, 0, 0, 1920, 1040); if (!f()) Is("等不到" + what, false); }
        b = new(1); Until(() => b.Act == Act.Stand && b.Pose.Low < 0, "站著"); double x = b.X, y = b.Y; b.Press(x, y); Go(.1, x, y); b.Release(); bool hit = false; Go(.6, x, y, _ => hit |= b.Act == Act.Swat); Is("點牠會揮掌，不會被移動", hit && Math.Abs(b.X - x) + Math.Abs(b.Y - y) < 1, $"{hit} {b.X - x:0.0}");
        b = new(2); Until(() => b.Act == Act.Sleep && b.Pose.Lie < 0, "睡著"); x = b.X; y = b.Y; b.Press(x, y); Go(.1, x, y); b.Release(); hit = false; Go(1.5, x, y, _ => hit |= b.Act == Act.Swat); Is("睡著時點牠會醒來站起來", !hit && b.Act is Act.Stand or Act.Walk && b.Pose.Lie < 0, b.Act);
        double tx = 960, ty = 400; b = new(3); Go(2, 5, 5); x = b.X; y = b.Y; b.Press(x + 10, y); for (int i = 0; i <= 60; i++) b.Roam(1 / 60.0, x + 10 + (tx - x) * i / 60, y + (ty - y) * i / 60, n, 0, 0, 1920, 1040);
        bool held = b.Held && Math.Abs(b.X - tx) + Math.Abs(b.Y - ty) < 1; b.Release(); Go(.5, tx + 10, ty); Is("按住可以拎到別處，放開就站好", held && !b.Held && Math.Abs(b.X - tx) + Math.Abs(b.Y - ty) < 2 && b.Act == Act.Stand, b.Act);
        b.Press(b.X, b.Y); x = b.X; y = b.Y; for (int i = 0; i < 160; i++) b.Roam(1 / 60.0, x + (i / 5 % 2 == 0 ? i % 5 : 5 - i % 5) * 25, y, n, 0, 0, 1920, 1040); bool stars = b.Act == Act.Carry && b.Pose.Stars > 0; b.Release(); Go(.6, 5, 5); Is("拎著搖晃會冒星星，放下後頭暈", stars && b.Act == Act.Dizzy, $"{stars} {b.Act}"); Go(3.5, 5, 5); Is("頭暈會好", b.Act != Act.Dizzy, b.Act);
        b = new(4); Until(() => b.Act == Act.Stand && b.Pose.Low < 0, "站著"); b.Wheel(120); Go(.4, 5, 5); Is("在牠身上滾滾輪會翻滾", b.Act == Act.Roll, b.Act);
        b = new(5); Go(20, 5, 5); x = b.X; y = b.Y; double jump = 0, lx = x, ly = y; for (int i = 0; i < 240; i++) { b.Step(1 / 60.0, 300, 300, n, 0, 0, 1920, 1080); jump = Math.Max(jump, Math.Abs(b.X - lx) + Math.Abs(b.Y - ly)); lx = b.X; ly = b.Y; }
        Is("切回跟著鼠標：從原地跑過去，不會瞬移", jump < 60 && Math.Abs(b.X - 300) + Math.Abs(b.Y - 300) < 90, $"每格最多 {jump:0} px");
        x = b.X; y = b.Y; b.Roam(1 / 60.0, 5, 5, n, 0, 0, 1920, 1040); Is("切到自由走動：從原地開始", Math.Abs(b.X - x) + Math.Abs(b.Y - y) < 3);
        b.Roam(1 / 60.0, 5, 5, n, 0, 0, 200, 200); Is("螢幕變小時回到畫面內", b.X < 200 && b.Y < 200);
    }

    // 下載與更新：用本機資料夾代替網站，在暫存資料夾裡做，不動到真正的程式
    static void Updates()
    {
        string root = Store.Root, site = Download.Site, tmp = Path.Combine(Path.GetTempPath(), "PawPointer.Check" + Process.GetCurrentProcess().Id), web = Path.Combine(tmp, "web"), app = Path.Combine(tmp, "app");
        try
        {
            foreach (var d in new[] { "download/dev", "download/animals", "latest/download" }) Directory.CreateDirectory(Path.Combine(web, d)); Directory.CreateDirectory(app);
            Download.Site = new Uri(web + Path.DirectorySeparatorChar).AbsoluteUri; Store.Root = app; string At(string f) => Path.Combine(web, f); string exe = Path.Combine(app, "PawPointer.exe"), fresh = Path.Combine(app, "PawPointer.new.exe");
            File.WriteAllText(exe, "舊版"); File.WriteAllText(At("download/dev/PawPointer.exe"), "新版"); File.WriteAllText(At("pic"), new string('圖', 9999)); string pic = Download.HashOf(At("pic")), ok = Download.HashOf(At("download/dev/PawPointer.exe")), file = Store.PathOf("wolf", pic);
            File.Copy(At("pic"), At("download/animals/" + Store.Name("wolf", pic)));
            void Manifest(long build, string hash) => File.WriteAllText(At("download/dev/manifest.txt"), $"build {build}\nexe {hash}\nwolf {pic}\n");
            bool Throws(Action a) { try { a(); return false; } catch (Exception e) when (Download.Failed(e)) { return true; } }
            Manifest(5, ok); Is("沒有更新的版本時不動作", !Update.Prepare(5, true, ["wolf"], fresh) && !Update.Prepare(9, true, ["wolf"], fresh) && !File.Exists(fresh));
            Is("新版和目前動物的新圖一起下載", Update.Prepare(4, true, ["wolf"], fresh) && File.ReadAllText(fresh) == "新版" && Download.HashOf(file) == pic && Directory.GetFiles(Path.GetDirectoryName(file)!).Length == 1);
            File.WriteAllText(At("pic2"), new string('狗', 999)); string pic2 = Download.HashOf(At("pic2")), file2 = Store.PathOf("dog", pic2), was = Store.PathOf(Animal.All[1]); File.Copy(At("pic2"), At("download/animals/" + Store.Name("dog", pic2))); File.WriteAllText(was, "舊圖");
            File.AppendAllText(At("download/dev/manifest.txt"), $"dog {pic2}\nshiba {pic2}\n"); Is("已接來的動物都一起更新，沒接來的不下載", Store.Here().SequenceEqual(["wolf", "dog"]) && Update.Prepare(4, true, Store.Here(), fresh) && Download.HashOf(file2) == pic2 && Directory.GetFiles(Path.GetDirectoryName(file)!).Length == 3); File.Delete(was); File.Delete(file2);
            Update.Swap(exe, fresh); string old = Path.Combine(app, "PawPointer.old.exe"); Is("換上新版，舊版改名留著", File.ReadAllText(exe) == "新版" && File.ReadAllText(old) == "舊版" && !File.Exists(fresh));
            Is("換不成時改回原本的程式", Throws(() => Update.Swap(exe, fresh)) && File.ReadAllText(exe) == "新版");
            Manifest(6, pic); Is("內容和說明檔不符的程式不會換上", Throws(() => Update.Prepare(5, true, ["wolf"], fresh)) && !File.Exists(fresh));
            File.WriteAllText(At("download/dev/manifest.txt"), "<html>登入</html>"); Is("連到登入頁之類的假網頁時不更新", Throws(() => Update.Prepare(5, true, ["wolf"], fresh)));
            File.Delete(At("download/dev/manifest.txt")); Is("連不上時算失敗，之後再試", Throws(() => Update.Prepare(5, true, ["wolf"], fresh)));
            Manifest(9, ok); File.WriteAllText(At("latest/download/manifest.txt"), $"build 5\nexe {ok}\nwolf {pic}\n"); File.Copy(At("download/dev/PawPointer.exe"), At("latest/download/PawPointer.exe"));
            Is("正式版只看得到正式版的更新，收不到測試版", !Update.Prepare(5, false, ["wolf"], fresh) && !File.Exists(fresh) && Update.Prepare(4, false, ["wolf"], fresh)); File.Delete(fresh);
            string mine = Path.Combine(app, "animals", "我的檔案.sprites"), part = Store.PathOf(Animal.All[0]) + ".100.part"; File.WriteAllText(mine, ""); File.WriteAllText(part, new string('x', 25)); double half = Store.Progress(Animal.All[0]); Store.Tidy();
            Is("用不到的舊圖和舊程式會清掉，不碰別的檔案", !File.Exists(file) && !File.Exists(Path.Combine(app, "PawPointer.old.exe")) && File.Exists(mine) && File.Exists(part) && File.Exists(exe)); Is("看得到下載進度", half == .25, half);
        }
        finally { Store.Root = root; Download.Site = site; try { Directory.Delete(tmp, true); } catch (IOException) { } }
    }

    // 搖一下不會暈，連續搖夠久才會；中間停一下就重新算
    static void Shaking()
    {
        string bad = ""; double soon = 99, late = 0;
        foreach (bool held in new[] { false, true })
            foreach (int hz in new[] { 60, 144 })
                foreach (double speed in new[] { 14.0, 18, 26, 34 }) // 每秒來回約 4.5 到 11 次
                {
                    double Shake(double on, double pause) // 每次搖 on 秒、停 pause 秒，傳回多久後頭暈，-1 = 沒暈
                    {
                        var b = new Brain(3); double mx = 5, my = 5, t = 0, s = 0; bool ill = false;
                        void Go() { if (held) b.Roam(1.0 / hz, mx, my, 90, 0, 0, 1920, 1040); else b.Step(1.0 / hz, mx, my, 90, 0, 0, 1920, 1080); }
                        if (!held) { mx = 900; my = 500; } for (int i = 0; i < hz * 2; i++) Go();
                        if (held) { mx = b.X; my = b.Y; b.Press(mx, my); mx += 10; for (int i = 0; i < hz; i++) Go(); }
                        for (double c = mx; t < 9 && !ill; t += 1.0 / hz) { if (t % (on + pause) < on) s += 1.0 / hz; mx = c + 60 * Math.Sin(s * speed); Go(); ill = b.Reeling || b.Pose.Woozy; }
                        return ill ? t : -1;
                    }
                    double took = Shake(99, 0); if (took is < 2 or > 2.8) bad += $" {held}/{hz}/{speed}:{took:0.0}秒"; soon = Math.Min(soon, took); late = Math.Max(late, took);
                    if (Shake(1.4, .8) >= 0) bad += $" {held}/{hz}/{speed}斷續也暈";
                }
        Is("連續搖晃夠久才會頭暈，搖一下停一下不會", bad == "", $"{soon:0.0}～{late:0.0} 秒{bad}");
    }

    // 抱著搖晃：眼睛打轉、冒星星，時間到就恢復；提早放下則坐著把剩下的暈完，總時間一樣
    static void Woozy()
    {
        string bad = "", got = "";
        for (int seed = 0; seed < 12; seed++)
            foreach (double hold in new[] { 99, .5, 1.2, 2 }) // 開始暈之後再抱多久
            {
                var b = new Brain(seed); double mx = 5, my = 5; void Go() => b.Roam(1 / 60.0, mx, my, 90, 0, 0, 1920, 1040);
                for (int i = 0; i < 60 + seed * 50; i++) Go(); double c = mx = b.X; my = b.Y; b.Press(mx, my); double on = -1, eyes = -1, clear = -1, off = -1;
                for (int i = 0; i < 60 * 12; i++)
                {
                    double t = i / 60.0; if (on < 0) mx = c + 60 * Math.Sin(t * 26); if (on >= 0 && t - on >= hold && b.Held) b.Release();
                    Go(); var p = b.Pose; bool star = p.Stars > 0, face = p.Woozy || p.Act == Act.Dizzy;
                    if (star && on < 0) on = t; if (face && eyes < 0) eyes = t; if (on >= 0 && !star && clear < 0) clear = t; if (eyes >= 0 && !face && off < 0) off = t; else if (off >= 0 && face) bad += $" {seed}/{hold}又暈了";
                }
                if (on < 0 || eyes < 0 || eyes - on > .7 || off < 0 || Math.Abs(off - on - 2.4) > .8 || Math.Abs(clear - off) > .45 || hold == 99 && !b.Held) bad += $" {seed}/{hold}:{on:0.0},{eyes:0.0},{clear:0.0},{off:0.0}";
                if (seed == 0) got += $" {(hold == 99 ? "一直抱著" : $"再抱{hold}秒")}:{eyes - on:0.0}秒變表情、{off - on:0.0}秒恢復";
            }
        Is("抱著搖晃會露出頭暈的表情，時間到就恢復", bad == "", got + (bad == "" ? "" : " ✗" + bad));
    }

    // 頭暈後或坐著時鼠標跑遠：先站好再起步，慢慢加速，不能像瞬移一樣過去
    static void Follow()
    {
        string bad = ""; double slid = 0, jerk = 0, late = 0;
        foreach (int hz in new[] { 60, 144 })
            for (int k = 0; k < 30; k++) // 開始暈之後過多久鼠標才跑走；後面的已經坐著休息或睡著了
            {
                var b = new Brain(k); double mx = 700, my = 500, wait = 1 + k * (k < 20 ? .25 : .9), since = -1, was = 0, first = -1; for (int i = 0; i < hz * 1.5; i++) b.Step(1.0 / hz, mx, my, 90, 0, 0, 1920, 1080);
                for (int i = 0; i < hz * (wait + 8); i++)
                {
                    double t = i * 1.0 / hz; if (since < 0 && b.Reeling) since = t; if (since < 0) mx = 700 + 60 * Math.Sin(t * 26); else mx = t - since > wait ? 1500 : 700;
                    double x = b.X, y = b.Y; b.Step(1.0 / hz, mx, my, 90, 0, 0, 1920, 1080); if (since < 0 || t - since < 1) continue;
                    double step = Math.Sqrt((b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y)), speed = step * hz / 90; var p = b.Pose;
                    if (p.Low >= 0 || p.Lie >= 0 || p.Act is Act.Sit or Act.Sleep or Act.Dizzy) slid = Math.Max(slid, step * hz / 60);
                    jerk = Math.Max(jerk, (speed - was) * hz / 60); was = speed; if (mx > 1000 && first < 0 && b.X > 1380) first = t - since;
                }
                if (first < 0) bad += $" {k}沒追上"; else late = Math.Max(late, first - Math.Max(wait, 4.7));
            }
        Is("頭暈後先站好再起步追鼠標", bad == "" && slid < .5 && jerk < 1.7, $"還沒站好就移動 {slid:0.0} px/格，每格最多加速 {jerk:0.0} 倍身長/秒，追 800 px 最久 {late:0.0} 秒{bad}");
    }

    // 翻滾：一邊捲一邊滾，轉速平順地加快再慢下來
    static void Rolling()
    {
        string bad = "";
        foreach (int hz in new[] { 60, 144 })
            foreach (int dir in new[] { 120, -120 })
            {
                var b = new Brain(1); for (int i = 0; i < hz; i++) b.Step(1.0 / hz, 500, 500, 90, 0, 0, 1920, 1080); b.Wheel(dir); double was = 0, speed = 0, both = 0, total = 0, time = 0;
                for (int i = 0; i < hz * 3; i++)
                {
                    b.Step(1.0 / hz, 500, 500, 90, 0, 0, 1920, 1080); var p = b.Pose; double a = p.Act == Act.Roll ? p.Angle : 0, d = Math.IEEERemainder(a - was, 360), v = d * hz; was = a; total += d;
                    if (p.Act == Act.Roll) time += 1.0 / hz; if (p.Act == Act.Roll && p.Curl >= 0 && Math.Abs(v) > 30) both += 1.0 / hz; // 同時在捲又在滾的時間
                    if (Math.Abs(v - speed) > 9000.0 / hz) bad += $" {hz}:{speed:0}>{v:0}"; speed = v;
                }
                if (Math.Abs(Math.Abs(total) - 360) > .1 || both < .5) bad += $" {hz}/{dir}:{total:0}度 {both:0.00}";
                if (hz == 60 && dir > 0) log.WriteLine($"INFO 翻滾一圈 {time:0.00} 秒，其中邊捲邊滾 {both:0.00} 秒");
            }
        Is("翻滾一邊捲一邊滾，轉速沒有突然改變", bad == "", bad);
    }

    // 頭暈的開始和結束：每一格都畫出來和前一格比；眼睛要先閉上再打轉、打轉完先閉上再睜開
    static unsafe void Faints(Animal animal)
    {
        const int n = 90; var r = new Gfx.Renderer(animal); var now = new uint[n * n]; var old = new uint[n * n]; string bad = "", all = ""; double most = 0, usual = Usual(animal) + 1;
        foreach (var name in new[] { "停住", "跑走", "一直搖", "點擊", "拖曳", "滾輪", "暈時抱起", "抱暈放下" })
        {
            double top = 0; string line = "";
            for (int seed = 0; seed < 10; seed++)
            {
                var b = new Brain(seed) { Chases = r.Art.Chases }; int hz = seed % 2 == 0 ? 60 : 144; double mx = 900, my = 500, worst = 0, since = -1, length = 0, step = 0, fall = 0; string at = ""; Pose was = default; bool first = true, free = name == "抱暈放下", picked = false; var order = new List<string>(); double apart = 0, home = double.NaN, walked = 0;
                void One(bool look)
                {
                    if (free) b.Roam(1.0 / hz, mx, my, n, 0, 0, 1920, 1040); else b.Step(1.0 / hz, mx, my, n, 0, 0, 1920, 1080); if (!look) return;
                    var p = b.Pose; fixed (uint* q = now) r.Draw(q, n, p with { Stars = 0 }, false, b.FaceRight, false);
                    int diff = 0, solid = 1; for (int i = 0; i < now.Length; i++) { int a = (int)(now[i] >> 24), c = (int)(old[i] >> 24); if (a > 128) solid++; if (Math.Abs(a - c) > 128) diff++; }
                    double d = 100.0 * diff / solid; if (!first && b.Reeling && p.Act == Act.Walk && was.Act == Act.Walk) step = Math.Max(step, d); // 踉蹌時和平常走路轉彎比
                    else if (!first && b.Reeling && was.Low >= 0 && was.Shut) fall = Math.Max(fall, d); // 跌坐本來就快
                    else if (!first && b.Reeling && d > worst) { worst = d; at = $"{was.Act}{was.Low:0.0}>{p.Act}{p.Low:0.0}"; }
                    if ((p.Woozy || p.Act == Act.Dizzy) != p.Stars > 0) apart += 1.0 / hz; // 眼睛打轉和星星沒有同時出現的時間
                    if (b.Reeling && p.Act == Act.Walk && !free) { if (double.IsNaN(home)) home = b.X; walked = Math.Max(walked, Math.Abs(b.X - home)); }
                    string eye = p.Woozy || p.Act == Act.Dizzy ? "X" : p.Shut ? "閉" : "開"; if (order.Count == 0 || order[order.Count - 1] != eye) order.Add(eye); if (b.Reeling) length += 1.0 / hz;
                    first = false; was = p; (now, old) = (old, now);
                }
                for (int i = 0; i < hz * (1.5 + seed * .7); i++) One(false);
                if (free) { mx = b.X; my = b.Y; b.Press(mx, my); }
                double x = mx, at0 = seed * .1; int ms = 0;
                for (int i = 0; i < hz * 13; i++)
                {
                    double t = i * 1.0 / hz; if (since < 0 && b.Reeling) since = t; double k = since < 0 ? -1 : t - since;
                    if (since < 0 || name == "一直搖" && k < 3.5 || k < .1) mx = x + 60 * Math.Sin(t * 26);
                    if (name == "跑走" && k > 1.5 + at0 * 2) mx = x + 500;
                    if (name == "點擊" && k > at0 * 4 && ms == 0) { b.Down(mx, my, 0); ms = i; } if (name == "點擊" && ms > 0 && i == ms + hz / 8) b.Up(0);
                    if (name == "拖曳" && k > at0 * 3) { if (ms == 0) { b.Down(mx, my, 0); ms = i; } mx = x + Math.Min(200, (i - ms) * 120.0 / hz); }
                    if (name == "滾輪" && k > at0 * 4 && ms == 0) { b.Wheel(120); ms = i; }
                    if (name == "暈時抱起" && k > at0 * 4 && !picked) { free = picked = true; One(true); mx = b.X; my = b.Y; b.Press(mx, my); ms = i; }
                    if (picked) { mx += 60.0 / hz; my -= Math.Max(0, 40 - (i - ms) * 60 / hz) * 2.0 / hz; }
                    if (free && !picked && b.Held && k > .3 + at0) b.Release();
                    One(since >= 0);
                }
                top = Math.Max(top, worst); if (fall > usual) bad += $" {name}{seed}跌坐:{fall:0}%"; if (step > usual) bad += $" {name}{seed}踉蹌:{step:0}%"; if (worst > 20) bad += $" {name}{seed}:{worst:0}%({at})"; if (since < 0) bad += $" {name}{seed}沒暈"; if (b.Reeling) bad += $" {name}{seed}沒恢復"; if (apart > (picked ? .13 : .04)) bad += $" {name}{seed}星星和眼睛差{apart:0.00}秒"; if (walked > 12) bad += $" {name}{seed}走了{walked:0}px";
                string eyes = string.Concat(order); if (!picked && !free && !eyes.Contains("閉X閉開") || !picked && !free && eyes.Contains("開X") || !picked && eyes.Contains("X開")) bad += $" {name}{seed}眼睛{eyes}"; if (seed == 0) line = $"{length:0.0}秒";
            }
            most = Math.Max(most, top); all += $" {name}{top:0}%/{line}";
        }
        Is($"{animal.Name}頭暈的開始和結束都連得順", bad == "", $"相鄰兩格最多差 {most:0}%，平常走路轉彎 {usual - 1:0}%；{all}{(bad == "" ? "" : " ✗" + bad)}");
    }

    // 對照：平常走路、轉彎時相鄰兩格差多少
    static unsafe double Usual(Animal animal)
    {
        const int n = 90; var r = new Gfx.Renderer(animal); var now = new uint[n * n]; var old = new uint[n * n]; double usual = 0;
        var b = new Brain(1); for (int i = 0; i < 1800; i++) { double t = i / 60.0; b.Step(1 / 60.0, 900 + 260 * Math.Cos(t * 1.1), 500 + 170 * Math.Sin(t * 1.7), n, 0, 0, 1920, 1080); fixed (uint* q = now) r.Draw(q, n, b.Pose, false, b.FaceRight, false); int diff = 0, solid = 1; for (int k = 0; k < now.Length; k++) { int a = (int)(now[k] >> 24); if (a > 128) solid++; if (Math.Abs(a - (int)(old[k] >> 24)) > 128) diff++; } if (i > 60) usual = Math.Max(usual, 100.0 * diff / solid); (now, old) = (old, now); }
        return usual;
    }

    // 坐著時移動鼠標：不管尾巴擺到哪裡、要往哪邊走，站起來到起步的每一格都要接得順，也不能拖太久
    static unsafe void Rise(Animal animal)
    {
        const int n = 90; var r = new Gfx.Renderer(animal); var frames = new Sprites(animal); var now = new uint[n * n]; var old = new uint[n * n]; double worst = 0, rise = 0, slow = 0, few = 99, tail = 0; string at = "";
        for (int seed = 0; seed < 48; seed++)
        {
            var b = new Brain(seed + 1); int hz = seed % 2 == 0 ? 60 : 144; double mx = 900, my = 500, took = 0; Pose was = default; var seen = new HashSet<int>(); bool up = false;
            for (int i = 0; i < hz * (6 + seed * .13); i++) b.Step(1.0 / hz, mx, my, n, 0, 0, 1920, 1080);
            if (b.Act != Act.Sit) { at += $" {seed}沒坐下"; worst = 99; continue; }
            double a = seed * 2.4; mx += 160 * Math.Cos(a); my += 160 * Math.Sin(a);
            for (int i = 0; i < hz; i++)
            {
                var p = b.Pose; fixed (uint* q = now) r.Draw(q, n, p with { Stars = 0, Hit = 0 }, false, b.FaceRight, false);
                int diff = 0, solid = 1; for (int k = 0; k < now.Length; k++) { int c = (int)(now[k] >> 24); if (c > 128) solid++; if (Math.Abs(c - (int)(old[k] >> 24)) > 128) diff++; }
                double d = 100.0 * diff / solid; if (i > 0 && !up && d > worst) { worst = d; at = $"{seed}:{was.Act}{was.Low:0.00}>{p.Act}{p.Low:0.00}"; }
                if (i > 0 && was.Low >= 0 && p.Low >= 0) rise = Math.Max(rise, d);
                if (i > 0 && !up && was.Low < 0 && p.Low >= 0) tail = Math.Max(tail, d);
                if (p.Low >= 0) seen.Add(frames.Frame(p with { Turn = 0 })); if (!up && b.Act == Act.Walk && p.Low < 0) { up = true; took = i / (double)hz; }
                was = p; (now, old) = (old, now); b.Step(1.0 / hz, mx, my, n, 0, 0, 1920, 1080);
            }
            slow = Math.Max(slow, up ? took : 9); if (hz == 144) few = Math.Min(few, seen.Count);
        }
        Is($"{animal.Name}從坐著站起來到起步都接得順", rise < 22 && worst <= Math.Max(20, Usual(animal) + 1) && few >= 15 && slow <= .45, $"起身途中相鄰兩格最多差{rise:0}%，連起步{worst:0}%({at})，剛起身那格差{tail:0}%，過程{few}格，最慢{slow:0.00}秒起步");
    }

    // 抱起來、放下的每一格都真的畫出來，和前一格比輪廓差多少：不管原本在做什麼，都不能突然跳一下
    static unsafe void Smooth(Animal animal)
    {
        const int n = 90; var r = new Gfx.Renderer(animal); var now = new uint[n * n]; var old = new uint[n * n]; string bad = "", all = ""; double most = 0;
        foreach (var name in new[] { "站", "坐", "睡", "走", "跑", "翻滾", "揮掌", "頭暈", "剛要坐下", "剛躺下", "搖晃", "暈完才放", "很快放開" })
            for (int seed = 0; seed < 6; seed++)
            {
                var b = new Brain(seed + 20); int hz = seed % 2 == 0 ? 60 : 144; double mx = 5, my = 5, worst = 0, late = 0; string at = ""; Pose was = default; bool first = true;
                void One(bool look)
                {
                    b.Roam(1.0 / hz, mx, my, n, 0, 0, 1920, 1040); if (!look) return;
                    var p = b.Pose; fixed (uint* q = now) r.Draw(q, n, p, false, b.FaceRight, false);
                    int diff = 0, solid = 1; for (int i = 0; i < now.Length; i++) { int a = (int)(now[i] >> 24), c = (int)(old[i] >> 24); if (a > 128) solid++; if (Math.Abs(a - c) > 128) diff++; }
                    double d = 100.0 * diff / solid; bool own = p.Act == was.Act && p.Act is Act.Roll or Act.Swat && was.Act == p.Act; if (!first && !own && d > worst) // 翻滾和揮掌本身就快，只看銜接處
                        { worst = d; at = $"{was.Act}{was.Lift:0.0}>{p.Act}{p.Lift:0.0}"; } first = false; was = p; (now, old) = (old, now);
                }
                bool Ready() => name switch { "坐" => b.Act == Act.Sit && b.Pose.Low < 0, "睡" => b.Act == Act.Sleep && b.Pose.Lie < 0, "走" => b.Act == Act.Walk && b.Pose.Run == 0 && b.Turn > .5, "跑" => b.Pose.Run == 1, "剛要坐下" => b.Pose.Low is > .3 and < .7 && b.Act == Act.Sit, "剛躺下" => b.Pose.Lie is > .3 and < .7 && b.Act == Act.Sleep, _ => b.Act == Act.Stand && b.Pose.Low < 0 && b.Pose.Lie < 0 };
                for (int i = 0; i < hz; i++) One(false); for (int i = 0; i < hz * 2000 && !Ready(); i++) One(false);
                if (name == "翻滾") { b.Wheel(120); for (int i = 0; i < hz * (.1 + seed * .1); i++) One(false); }
                if (name == "揮掌") { b.Press(b.X, b.Y); b.Release(); for (int i = 0; i < hz * (.05 + seed * .05); i++) One(false); }
                if (name == "頭暈") { mx = b.X; my = b.Y; b.Press(mx, my); double c = mx; for (int i = 0; i < hz * 3; i++) { mx = c + 60 * Math.Sin(i * 1.0 / hz * 26); One(false); } b.Release(); for (int i = 0; i < hz * (.6 + seed * .2); i++) One(false); if (b.Act != Act.Dizzy) bad += " 沒頭暈"; }
                mx = b.X; my = b.Y; b.Press(mx, my); One(true); double x = mx, y = my; int frames = (int)(hz * (name == "很快放開" ? .1 + seed * .06 : name == "暈完才放" ? 6 : name == "搖晃" ? 2.9 + seed * .13 : 1.8)); bool up = false;
                for (int i = 0; i < frames; i++) { double t = i * 1.0 / hz; mx = x + (name == "搖晃" || name == "暈完才放" && t < 2.8 ? 60 * Math.Sin(t * 26) : name == "暈完才放" ? 60 * Math.Sin(2.8 * 26) : 90 * Math.Sin(t * 4) * (x < 960 ? 1 : -1)); my = y - Math.Min(40, i * 2); One(true); if (!up && b.Pose.Lift == 1) { up = true; late = t; } }
                b.Release(); for (int i = 0; i < hz * 1.2; i++) One(true);
                most = Math.Max(most, worst); if (worst > 20) bad += $" {name}{seed}:{worst:0}%({at})"; if (!up && name != "很快放開") bad += $" {name}沒抱起來"; if (seed == 0) all += $" {name}{worst:0}%/{late:0.0}秒"; if (b.Act == Act.Carry) bad += $" {name}沒放下";
            }
        Is($"{animal.Name}抱起來和放下都連得順", bad == "", $"相鄰兩格最多差 {most:0}%；{all}{(bad == "" ? "" : " ✗" + bad)}");
    }

    // 追尾巴：自己會開始、會停；從站、坐開始，或中途被打斷，每一格都要接得上
    static unsafe void Tail(Animal animal)
    {
        const int n = 90; var r = new Gfx.Renderer(animal); var now = new uint[n * n]; var old = new uint[n * n]; bool can = r.Art.Chases;
        int Count(bool free, double minutes) // 閒著這麼久會追幾次；跟著鼠標時每 20 秒動一下滑鼠
        {
            int times = 0; for (int seed = 0; seed < 4; seed++) { var b = new Brain(seed) { Chases = can }; bool was = false; for (int i = 0; i < minutes * 3600 / 4; i++) { double x = 900 + i / 1200 % 2 * 200; if (free) b.Roam(1 / 60.0, 5, 5, n, 0, 0, 1920, 1040); else b.Step(1 / 60.0, x, 500, n, 0, 0, 1920, 1080); bool on = b.Act == Act.Chase; if (on && !was) times++; was = on; } }
            return times;
        }
        int follow = Count(false, 40), roam = Count(true, 40);
        if (!can) { Is($"{animal.Name}沒有追尾巴的圖，所以不會追", follow + roam == 0); return; }
        Is($"{animal.Name}閒著時會追尾巴", follow is > 30 and < 120 && roam is > 20 and < 200, $"平均每分鐘：跟著鼠標 {follow / 40.0:0.0} 次、自由走動 {roam / 40.0:0.0} 次");
        double usual = Usual(animal);
        string bad = "", all = ""; int edge = 0;
        for (int i = 0; i < 48 * 8; i++)
        {
            fixed (uint* p = now) r.Draw(p, n, new Pose(Act.Chase, 0, Bend: (i % 8 + 1) / 8.0, Yaw: i / 8 * Math.PI / 24), true, false, false);
            for (int k = 0; k < n; k++) if ((now[k] | now[k * n] | now[k * n + n - 1] | now[(n - 1) * n + k]) >> 24 > 60) { edge++; break; }
        }
        Is($"{animal.Name}追尾巴沒有超出畫布", edge == 0, edge);
        foreach (bool free in new[] { true, false })
            foreach (var name in new[] { "站", "坐", "移動滑鼠", "點擊", "滾輪", "抱起來" })
            {
                if (name == "移動滑鼠" && free || name == "抱起來" && !free) continue; double most = 0;
                for (int seed = 0; seed < 8; seed++)
                {
                    var b = new Brain(seed + 5); int hz = seed % 2 == 0 ? 60 : 144; double mx = 900, my = 500, worst = 0; string at = ""; Pose was = default; bool first = true, ran = false, over = false;
                    void Move() { if (free) b.Roam(1.0 / hz, mx, my, n, 0, 0, 1920, 1040); else b.Step(1.0 / hz, mx, my, n, 0, 0, 1920, 1080); }
                    void One()
                    {
                        Move(); var p = b.Pose; fixed (uint* q = now) r.Draw(q, n, p, false, b.FaceRight, false); if (p.Bend >= 1) ran = true; if (ran && p.Act != Act.Chase) over = true;
                        int diff = 0, solid = 1; for (int i = 0; i < now.Length; i++) { int a = (int)(now[i] >> 24), c = (int)(old[i] >> 24); if (a > 128) solid++; if (Math.Abs(a - c) > 128) diff++; }
                        double d = 100.0 * diff / solid; bool mine = p.Act == Act.Chase || was.Act == Act.Chase; if (!first && mine && d > worst) { worst = d; at = $"{was.Act}{was.Bend:0.00}>{p.Act}{p.Bend:0.00}"; } first = false; was = p; (now, old) = (old, now);
                    }
                    bool Ready() => name == "坐" ? b.Act == Act.Sit && b.Pose.Low < 0 : b.Act == Act.Stand && b.Pose.Low < 0 && b.Pose.Lie < 0;
                    for (int i = 0; i < hz; i++) Move(); for (int i = 0; i < hz * 900 && !Ready(); i++) Move();
                    b.Chases = true; b.Play(); bool stop = name is not ("站" or "坐"); double cut = stop ? .3 + seed * .27 : 9;
                    for (int i = 0; i < hz * cut; i++) One();
                    if (name == "移動滑鼠") mx += seed % 4 < 2 ? 400 : -400; if (name == "滾輪") b.Wheel(120);
                    if (name == "點擊") { if (free) { b.Press(b.X, b.Y); b.Release(); } else { b.Down(mx, my, 0); b.Up(0); } }
                    if (name == "抱起來") { mx = b.X; my = b.Y; b.Press(mx, my); One(); mx += 20; }
                    double took = 0; bool done = false; if (stop) for (int i = 0; i < hz * 1.5; i++) { One(); if (!done && b.Act != Act.Chase) { done = true; took = i / (double)hz; } }
                    most = Math.Max(most, worst); if (worst > usual + 1) bad += $" {name}{seed}:{worst:0}%({at})"; if (!stop && !ran) bad += $" {name}{seed}沒追"; if (!stop && !over || stop && !done) bad += $" {name}{seed}停不下來"; if (took > .26) bad += $" {name}{seed}收尾{took:0.00}秒";
                }
                all += $" {name}{most:0}%";
            }
        Is($"{animal.Name}追尾巴的開始、結束、被打斷都連得順", bad == "", $"相鄰兩格最多差{all}(平常走路轉彎 {usual:0}%){(bad == "" ? "" : " ✗" + bad)}");
    }

    // 閒著時的小動作：自己會做、咬得準、不超出畫布；做完或中途被打斷都接得上
    static unsafe void Tricks(Animal animal)
    {
        const int n = 90; var r = new Gfx.Renderer(animal); var now = new uint[n * n]; var old = new uint[n * n]; bool chase = r.Art.Chases; Is($"{animal.Name}有打噴嚏、刨地、咬鼠標的圖", r.Art.Tricks); if (!r.Art.Tricks) return;
        Brain Make(int seed, double giddy = 0) => new(seed) { Chases = chase, Tricks = true, Giddy = giddy };
        var kinds = new[] { Act.Chase, Act.Sneeze, Act.Dig, Act.Bite }; var seen = new int[2, 5]; // 各 40 分鐘做了幾次；最後一欄是追到頭暈
        for (int seed = 0; seed < 4; seed++)
            for (int free = 0; free < 2; free++)
            {
                var b = Make(seed, .35); Act was = Act.Stand; bool ill = false;
                for (int i = 0; i < 36000; i++) { if (free == 1) b.Roam(1 / 60.0, 5, 5, n, 0, 0, 1920, 1040); else b.Step(1 / 60.0, 900 + i / 1200 % 2 * 200, 500, n, 0, 0, 1920, 1080); if (b.Act != was) { int k = Array.IndexOf(kinds, b.Act); if (k >= 0) seen[free, k]++; } was = b.Act; if (b.Act == Act.Dizzy && !ill) seen[free, 4]++; ill = b.Act == Act.Dizzy; }
            }
        string Row(int f) => $"追{seen[f, 0]} 噴嚏{seen[f, 1]} 刨地{seen[f, 2]} 咬{seen[f, 3]} 追到頭暈{seen[f, 4]}"; bool dizzy = !chase || seen[0, 4] > 1 && seen[1, 4] > 1 && seen[0, 4] < seen[0, 0] * .6 && seen[1, 4] < seen[1, 0] * .6;
        Is($"{animal.Name}閒著時每種小動作都會做，自由走動時不咬鼠標", seen[0, 1] > 8 && seen[0, 2] > 8 && seen[0, 3] > 8 && seen[1, 1] > 8 && seen[1, 2] > 8 && seen[1, 3] == 0 && dizzy, $"40 分鐘內 跟著鼠標：{Row(0)}；自由走動：{Row(1)}");
        int edge = 0; foreach (var act in new[] { Act.Sneeze, Act.Dig, Act.Bite }) for (int d = 0; d < 13; d++) for (int i = 0; i < 21; i++) // 相位取負值就沒有土屑，只看動物本身
        {
            fixed (uint* p = now) r.Draw(p, n, new Pose(act, 0, (i % 16 + .5) / 16 * 2 * Math.PI - 200 * Math.PI, (i % 14 + .5) / 14, Turn: d * Math.PI / 12, Bend: i < 16 ? 1 : (i - 15.5) / 5), true, false, false);
            for (int k = 0; k < n; k++) if ((now[k] | now[k * n] | now[k * n + n - 1] | now[(n - 1) * n + k]) >> 24 > 60) { edge++; break; }
        }
        Is($"{animal.Name}的小動作沒有超出畫布", edge == 0, edge);
        int bites = 0, off = 0; double far = 0; for (int d = 0; d < 24; d++) // 從四面八方來咬，嘴都要碰到鼠標，拖的時候鼠標不動、嘴也不離開
        {
            var b = Make(d); double a = d * Math.PI / 12, mx = 900, my = 500; void Go(double s) { for (int i = 0; i < s * 60; i++) b.Step(1 / 60.0, mx, my, n, 0, 0, 1920, 1080); }
            Go(1); mx += 300 * Math.Sin(a); my += 300 * Math.Cos(a) * Brain.Flat; Go(1.8); b.Play(Brain.Trick.Bite); bool bit = false;
            for (int i = 0; i < 480; i++)
            {
                b.Step(1 / 60.0, mx, my, n, 0, 0, 1920, 1080); if (b.Act != Act.Bite || b.Pose.Bend < 1) continue; bit = true; var q = b.Pose; fixed (uint* p = now) r.Draw(p, n, q, false, b.FaceRight, false);
                double best = 99; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (now[y * n + x] >> 24 > 128) best = Math.Min(best, Math.Sqrt(Math.Pow(x + .5 - q.DotX * n / 200, 2) + Math.Pow(y + .5 - q.DotY * n / 200, 2))); far = Math.Max(far, best); if (best > 2.5) off++;
            }
            if (bit) bites++;
        }
        Is($"{animal.Name}從各方向都咬得到鼠標，拖的時候嘴不離開", bites == 24 && off == 0, $"{bites}/24 個方向，嘴離鼠標中心最多 {far:0.0} 像素");
        { var b = Make(1); b.Chases = false; double y = 1078; for (int i = 0; i < 120; i++) b.Step(1 / 60.0, 1918, y, n, 0, 0, 1920, 1080); b.Play(Brain.Trick.Bite); bool bit = false, dug = false; for (int i = 0; i < 400; i++) { b.Step(1 / 60.0, 1918, y, n, 0, 0, 1920, 1080); bit |= b.Act == Act.Bite; dug |= b.Act == Act.Dig; } Is($"{animal.Name}鼠標在螢幕角落咬不到時改成刨地", !bit && dug, $"咬{bit} 刨{dug}"); }
        string bad = "", all = ""; double usual = Usual(animal) + 1;
        foreach (var t in new[] { Brain.Trick.Sneeze, Brain.Trick.Dig, Brain.Trick.Bite, Brain.Trick.Chase })
            foreach (var how in new[] { "做完", "坐著開始", "移動滑鼠", "點擊", "滾輪", "搖晃", "抱起來" })
            {
                if (t == Brain.Trick.Chase && (!chase || how is not ("做完" or "坐著開始"))) continue; double top = 0; bool free = how == "抱起來"; if (free && t == Brain.Trick.Bite) continue;
                for (int seed = 0; seed < 8; seed++)
                {
                    var b = Make(seed + 5, 1); int hz = seed % 2 == 0 ? 60 : 144; double mx = 900, my = 500, worst = 0, slide = 0, px = 0; string at = ""; Pose was = default; bool first = true, did = false, back = false, ill = false; var act = t switch { Brain.Trick.Sneeze => Act.Sneeze, Brain.Trick.Dig => Act.Dig, Brain.Trick.Bite => Act.Bite, _ => Act.Chase };
                    void Move() { if (free) b.Roam(1.0 / hz, mx, my, n, 0, 0, 1920, 1040); else b.Step(1.0 / hz, mx, my, n, 0, 0, 1920, 1080); }
                    void One()
                    {
                        Move(); var p = b.Pose; var clean = p with { Stars = 0, Hit = 0, Phase = p.Act == Act.Dig ? p.Phase - 200 * Math.PI : p.Phase }; fixed (uint* q = now) r.Draw(q, n, clean, false, b.FaceRight, false);
                        int diff = 0, solid = 1; for (int i = 0; i < now.Length; i++) { int a = (int)(now[i] >> 24), c = (int)(old[i] >> 24); if (a > 128) solid++; if (Math.Abs(a - c) > 128) diff++; }
                        bool burst = p.Act == Act.Sneeze && was.Act == Act.Sneeze && p.Amount is > .4 and < .65, mine = p.Act == act || was.Act == act || b.Reeling && !(was.Low >= 0 && was.Shut) && !(p.Act == Act.Walk && was.Act == Act.Walk); // 打出來的瞬間、跌坐本來就快；抱起來和頭暈另外檢查
                        double d = 100.0 * diff / solid; if (!first && mine && !burst && d > worst) { worst = d; at = $"{was.Act}{was.Amount:0.00}/{was.Bend:0.00}>{p.Act}{p.Amount:0.00}/{p.Bend:0.00}"; }
                        if (!first && p.Act == act && was.Act == act && t != Brain.Trick.Chase) slide = Math.Max(slide, Math.Abs(b.X - px)); if (p.Act == act) did = true; else if (did && p.Act != act) back = true; ill |= b.Reeling; px = b.X; first = false; was = p; (now, old) = (old, now);
                    }
                    b.Tricks = b.Chases = false; for (int i = 0; i < hz * (how == "坐著開始" ? 8 : 2); i++) Move(); for (int i = 0; free && i < hz * 900 && !(b.Act == Act.Stand && b.Pose.Low < 0 && b.Pose.Lie < 0); i++) Move();
                    b.Tricks = true; b.Chases = t == Brain.Trick.Chase; b.Play(t); bool whole = how is "做完" or "坐著開始"; for (int i = 0; i < hz * 6 && !(did && b.Act == act); i++) One(); if (!did) { bad += $" {t}{how}{seed}沒做"; continue; }
                    for (int i = 0; i < hz * (whole ? t == Brain.Trick.Chase ? 11 : 8 : .1 + seed * .21); i++) One();
                    if (!whole)
                    {
                        did = b.Act == act; back = !did; double x = mx, took = 0; if (how == "移動滑鼠") mx += seed % 4 < 2 ? 400 : -400; if (how == "滾輪") b.Wheel(120); if (how == "點擊") { b.Down(mx, my, 0); b.Up(0); } if (free) { x = mx = b.X; my = b.Y; b.Press(mx, my); One(); mx += 20; }
                        for (int i = 0; i < hz * (how == "搖晃" ? 3 : 1.5); i++) { if (how == "搖晃" && i < hz * 2.4) mx = x + 60 * Math.Sin(i * 26.0 / hz); One(); if (!back) took = i / (double)hz; } if (took > .42) bad += $" {t}{how}{seed}收尾{took:0.00}秒"; if (free) b.Release();
                    }
                    if (!back) bad += $" {t}{how}{seed}沒結束"; if (worst > Math.Max(20, usual)) bad += $" {t}{how}{seed}:{worst:0}%({at})"; if (slide > 1.5 && !free) bad += $" {t}{how}{seed}滑動{slide:0.0}px"; if (whole && ill != (t == Brain.Trick.Chase)) bad += $" {t}{how}{seed}頭暈{ill}"; if (whole && b.Reeling) bad += $" {t}{seed}沒恢復"; top = Math.Max(top, worst);
                }
                all += $" {t}{how}{top:0}%";
            }
        Is($"{animal.Name}的小動作開始、結束、被打斷都接得順", bad == "", $"相鄰兩格最多差{all}(平常走路轉彎 {usual - 1:0}%){(bad == "" ? "" : " ✗" + bad)}");
    }

    // 真的切換視窗：自由走動時點得到動物，切回來又完全穿透(只對檢查用的視窗送訊息，不碰滑鼠)
    static void FreeWindow()
    {
        var keep = Settings.Load(); void Set(bool free) { new Settings { Animal = keep.Animal, Size = keep.Size, Marker = keep.Marker, Outline = keep.Outline, Free = free }.Save(); Resident.Reload(); }
        nint w = Resident.Window; bool Through() => (Native.GetWindowLong(w, -20) & 0x20) != 0; bool was = Through();
        Set(true); Resident.Loop(.3); bool open = !Through(); int at = 0; Resident.Fake = _ => (at + 700, 500); Resident.Loop(.1);
        var pet = Resident.Pet; double x = pet.X; Native.SendMessage(w, 0x201, 1, 0); Resident.Loop(.1); at = x > 900 ? -120 : 120; Resident.Loop(.2); double far = Math.Abs(pet.X - x); bool carried = pet.Held && far > 60; /* 往螢幕中間拖，才不會被邊緣擋住 */ Native.SendMessage(w, 0x202, 0, 0); bool dropped = !pet.Held; Resident.Loop(.2);
        Native.SendMessage(w, 0x20A, 120 << 16, 0); bool rolled = false; for (int i = 0; i < 30; i++) { Resident.Loop(.03); rolled |= Resident.CurrentAct == Act.Roll; }
        bool state = ((int)Native.SendMessage(w, Resident.MsgState, 0, 0) & 8) != 0; Set(false); Resident.Loop(.1);
        Is("自由走動時點得到動物，跟著鼠標時完全穿透", was && open && Through() && state); Is("視窗收得到按住、拖動、放開、滾輪", carried && dropped && rolled, $"{carried} {dropped} {rolled} {far:0}");
        Resident.Fake = null; keep.Save(); Resident.Reload();
    }

    // 選動物：清單和內嵌的圖一一對應、設定記得住、切換後立刻換圖、來回切換不漏記憶體
    static void Animals()
    {
        var names = typeof(Check).Assembly.GetManifestResourceNames(); var list = Animal.All.Select(a => a.Id).OrderBy(f => f);
        Is("動物清單、動作圖、小圖、檔案大小一一對應", Animal.All.All(a => a.MB == Math.Round(new FileInfo(Store.PathOf(a)).Length / 1e6)) && Store.Known.Keys.OrderBy(f => f).SequenceEqual(list) && names.Where(f => f.EndsWith(".png")).OrderBy(f => f).SequenceEqual(list.Select(f => f + ".png")), string.Join(" ", Store.Known.Keys));
        Is("各種動物的影格排法相同", Animal.All.All(a => { using var s = new Sprites(a); return Enumerable.Range(0, 800).All(i => { var p = new Pose((Act)(i % 9), i * .3, i, i % 9 / 9.0, i * 7, i % 31 / 10.0, i % 3); return s.Frame(p) == frames.Frame(p); }); }));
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
    // 開機自動啟動：登記在另一個位置檢查，不動到真正的設定
    static void Boot()
    {
        string real = Startup.Root, me = typeof(Check).Assembly.Location; Startup.Root = @"Software\PawPointer.Check" + Process.GetCurrentProcess().Id;
        var user = Microsoft.Win32.Registry.CurrentUser;
        string? Line() { using var k = user.OpenSubKey(Startup.Root + @"\Run"); return k?.GetValue("PawPointer") as string; }
        void Put(string line) { using var k = user.CreateSubKey(Startup.Root + @"\Run"); k.SetValue("PawPointer", line); }
        void Manager(byte state) { using var k = user.CreateSubKey(Startup.Root + @"\Explorer\StartupApproved\Run"); k.SetValue("PawPointer", new byte[] { state, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }); }
        try
        {
            bool off = !Startup.Enabled; Startup.Enabled = true; Is("開機自動啟動：預設關閉，打開後登記安靜啟動", off && Startup.Enabled && Line() == $"\"{me}\" --tray", Line());
            Manager(3); bool seen = !Startup.Enabled; Manager(2); seen &= Startup.Enabled; Manager(3); Startup.Enabled = true; Is("在工作管理員關掉時看得出來，也能再打開", seen && Startup.Enabled);
            Put(Startup.Command(@"C:\沒有這個資料夾\PawPointer.exe")); bool moved = !Startup.Enabled; Startup.Repair(); Is("程式搬家後會改成新位置", moved && Startup.Enabled, Line());
            string other = Startup.Command(Environment.SystemDirectory + @"\notepad.exe"); Put(other); Startup.Repair(); Is("另一份還在時不搶走登記", Line() == other);
            var w = new MainWindow { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = -9000 }; w.Show(); Wait(.2); bool start = w.StartupBox.IsChecked == false;
            void Click() { w.StartupBox.IsChecked = !w.StartupBox.IsChecked; w.StartupBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); }
            Click(); bool on = Startup.Enabled && w.StartupBox.IsChecked == true; Click(); Is("設定視窗的開關有作用，關閉後不留登記", start && on && !Startup.Enabled && Line() == null && w.StartupBox.IsChecked == false); w.Close();
        }
        finally { user.DeleteSubKeyTree(Startup.Root, false); Startup.Root = real; }
    }

    static void Window(string png)
    {
        var w = new MainWindow { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = -9000 };
        w.Show(); Wait(.5);
        // 真的按每張卡片，看預覽、名稱與設定有沒有跟著換；最後還原設定
        var keep = Settings.Load(); var cards = w.Cards.Children.OfType<System.Windows.Controls.RadioButton>().ToArray(); bool picked = cards.Length == Animal.All.Length;
        for (int i = 0; i < cards.Length; i++) { cards[(i + 1) % cards.Length].IsChecked = true; Wait(.1); var a = Animal.All[(i + 1) % cards.Length]; picked &= Settings.Load().Animal == a && w.Preview.Animal == a && w.AnimalName.Text == a.Name && cards.Count(c => c.IsChecked == true) == 1; }
        var modes = w.Modes.Children.OfType<System.Windows.Controls.RadioButton>().ToArray(); modes[1].IsChecked = true; Wait(.1); bool mode = Settings.Load().Free && w.FreeHint.IsVisible && !w.MarkerRow.IsVisible; modes[0].IsChecked = true; Wait(.1); mode &= !Settings.Load().Free && w.MarkerRow.IsVisible; Is("玩法可以切換", mode); if (Environment.GetEnvironmentVariable("SHOW_FREE") == "1") modes[1].IsChecked = true;
        Is("每張動物卡片都選得到", picked, cards.Length); cards[Animal.All.Length - 1].IsChecked = true; keep.Save(); Wait(.3);
        // 右欄在每種狀態都要一眼看完，不必捲動；各存一張截圖
        string tall = "";
        void See(MainWindow v, string name, string file) { Wait(.1); if (v.Side.ScrollableHeight > 0) tall += $" {name}多出{v.Side.ScrollableHeight:0}"; Shot(v, file == "" ? png : png.Replace(".png", $".{file}.png")); }
        See(w, "平常", ""); w.Close(); Homes(See, keep); Is("設定視窗不用捲動就看得到全部選項", tall == "", tall);
    }

    // 接來、送回家：在暫存資料夾裡只放兩隻動物，真的按一遍。設定檔先移開，最後放回來
    static void Homes(Action<MainWindow, string, string> see, Settings keep)
    {
        string root = Store.Root, tmp = Path.Combine(Path.GetTempPath(), "PawPointer.Home" + Process.GetCurrentProcess().Id), file = Path.Combine(root, "settings.json"); Directory.CreateDirectory(Path.Combine(tmp, "animals"));
        Animal wolf = Animal.All[0], dog = Animal.All[1], shiba = Animal.All[2], gray = Animal.All[3]; MainWindow? w = null;
        try
        {
            foreach (var a in new[] { wolf, dog }) File.Copy(Store.PathOf(a), Path.Combine(tmp, "animals", Path.GetFileName(Store.PathOf(a))));
            Store.Root = tmp; File.Delete(file); MainWindow New() { var v = new MainWindow { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = -9000 }; v.Show(); Wait(.2); return v; }
            System.Windows.Controls.RadioButton Card(int i) => w!.Cards.Children.OfType<System.Windows.Controls.RadioButton>().ElementAt(i); void Bring() => w!.Bring.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            w = New(); see(w, "第一次使用", "first"); w.OutlineBox.IsChecked = false; w.OutlineBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            bool empty = w.AnimalName.Text == "先選一隻動物" && !w.Bring.IsVisible; Card(3).IsChecked = true; Wait(.1); empty &= !File.Exists(file) && w.AnimalName.Text == gray.Name && w.Bring.IsVisible; Is("第一次使用先空著，看看動物不會開始下載", empty);
            Bring(); Is("按了接牠來才下載，先前改的選項一起存", Settings.Load() is { Fresh: false, Outline: false } first && first.Animal == gray && !w.Bring.IsVisible && w.FetchBar.IsVisible); w.Close();
            new Settings { Animal = wolf, Size = keep.Size }.Save(); w = New(); Card(2).IsChecked = true; Wait(.1); w.cards[dog].More.Visibility = Visibility.Visible; see(w, "還沒接來", "home"); w.cards[dog].More.Visibility = Visibility.Hidden;
            Is("看還沒接來的動物時，陪你的不變", Settings.Load().Animal == wolf && w.AnimalName.Text == shiba.Name && ((string)w.Bring.Content).Contains(shiba.MB + " MB"), w.Bring.Content);
            Bring(); File.WriteAllText(Store.PathOf(shiba) + ".100.part", new string('x', 40)); w.ShowFetch(16); bool going = Settings.Load().Animal == shiba && w.FetchBar.Value == .4 && !w.Bring.IsVisible && !w.HomeItem(shiba).IsEnabled && !w.HomeItem(wolf).IsEnabled; see(w, "下載中", "fetch");
            w.Modes.Children.OfType<System.Windows.Controls.RadioButton>().Last().IsChecked = true; w.ShowFetch(0); w.UpdateHint.Text = "更新不了，請檢查網路。\n" + w.UpdateHint.Text; Is("下載中看得到進度，失敗可以再試，都不能送回家", going && w.Bring.IsVisible && (string)w.Bring.Content == "再試一次"); see(w, "下載不了", "fail");
            Card(1).IsChecked = true; Wait(.1); var menu = w.HomeItem(wolf); bool can = Settings.Load().Animal == dog && menu.IsEnabled && !w.HomeItem(dog).IsEnabled; w.Preview.Show(new Pose(Act.Sit, 1));
            string mine = Path.Combine(tmp, "animals", "wolf-我的.txt"); File.WriteAllText(mine, ""); menu.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
            Is("換別隻後可以送回家，只清掉牠的圖", can && !Store.Has(wolf) && Store.Has(dog) && File.Exists(mine) && Store.Here().SequenceEqual([dog.Id]), menu.Header);
            Card(0).IsChecked = true; Wait(.1); Is("送回家後卡片還在，可以再接來", w.AnimalName.Text == wolf.Name && w.Bring.IsVisible && Settings.Load().Animal == dog); see(w, "自由走動", "free");
        }
        finally { w?.Close(); Store.Root = root; keep.Save(); try { Directory.Delete(tmp, true); } catch (IOException) { } }
    }

    // 每隻動物把每個示範都演兩輪：該出現的動作要出現，做完站好才輪到下一次；再真的按過每個按鈕
    static void Stories(string png)
    {
        foreach (var a in Animal.All)
        {
            string bad = ""; using var art = new Sprites(a); var list = Story.For(art);
            foreach (var s in list)
            {
                var g = new Stage(s, art); var seen = new[] { false, false }; double ready = 0, run = 0; bool sick = false; string acts = ""; Act was = Act.Stand;
                while (g.Rounds < 2 && g.T < 20)
                {
                    g.Step(1 / 60.0); if (g.Rounds > 1) break; var p = g.Pet.Pose; seen[g.Rounds] |= p.Act == s.Shows; run = Math.Max(run, p.Run); sick |= p.Stars > 0; if (p.Act != was) acts += $" {g.T:0.0}{was = p.Act}";
                    ready = Math.Max(ready, g.T);
                }
                if (!seen[0] || !seen[1] || g.Rounds < 2 || run == 1 != (s.Name == "跑步") || sick != s.Name.Contains("頭暈")) bad += $" {s.Name}(出現{seen[0]}{seen[1]} 一輪{ready:0.0}秒 跑{run:0.0} 星{sick}{acts})";
            }
            Is($"Storybook：{a.Name}的 {list.Length} 個動作都會重複示範", bad == "", bad);
        }
        void Click(System.Windows.Controls.Button b) => b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); void Pick(System.Windows.Controls.Panel p, int i) { ((System.Windows.Controls.RadioButton)p.Children[i]).IsChecked = true; Wait(.05); }
        var w = new StoryWindow { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = -9000 }; w.Show(); Wait(.2);
        Pick(w.pets, 1); var names = new List<string>(); for (int i = 0; i < w.list.Length; i++) { names.Add(w.name.Text); Click(w.next); } bool round = w.at == 0 && names.Distinct().Count() == Story.All.Length; Click(w.back); round &= w.at == w.list.Length - 1; Is("Storybook：左右箭頭換動作，頭尾相接", round, names.Count);
        Pick(w.pets, 0); Is("Storybook：換動物後只列出牠會的動作", w.view.Animal == Animal.All[0] && w.list.Length < Story.All.Length && w.name.Text == w.list[w.at].Name, w.list.Length);
        Pick(w.pets, 1); foreach (var (story, at, file) in new[] { ("走路", 2.5, "walk"), ("左掌拍地", .56, "swat"), ("咬鼠標", 4.2, "bite"), ("被抱起來", 1.6, "carry"), ("頭暈", 5.0, "dizzy") })
        { while (w.name.Text != story) Click(w.next); while (w.stage!.T < at) w.Tick(1 / 60.0); w.UpdateLayout(); Shot(w, png.Replace(".png", $".story-{file}.png")); }
        Pick(w.kinds, 1); Is("Storybook：還沒推出的分類有說明，箭頭不能按", w.soon.Text.Contains("貓") && w.pets.Children.Count == 0 && !w.next.IsEnabled && !w.view.IsVisible); Shot(w, png.Replace(".png", ".story-cat.png")); Pick(w.kinds, 0); Is("Storybook：切回來繼續示範", w.stage != null && w.view.IsVisible && w.next.IsEnabled); w.Close();
    }

    static void Shot(Window w, string png)
    {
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
