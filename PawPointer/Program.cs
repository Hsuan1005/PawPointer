using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
namespace PawPointer;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        switch (args.Length > 0 ? args[0] : "")
        {
            case "--watch": Watch(int.Parse(args[1])); return;
            case "--settings": ShowSettings(); return;
            case "--story": if (!Edition.Formal) ShowStory(); return;
            case "--fetch": Environment.ExitCode = Download.Fetch(args[1]); return;
            case "--update": Environment.ExitCode = Update.Run(args.Length > 1); return;
            case "--thumbs": Thumbs(args[1]); return;
            case "--film": if (args.Length > 3 && args[3] == "tricks") { Tricks(args[1], Animal.Find(args[2])); return; } Film(args[1], Animal.Find(args.Length > 2 ? args[2] : null), args.Length > 3 ? args[3] : ""); return;
            case "--sheet": Sheet(args[1], Animal.Find(args.Length > 2 ? args[2] : null)); return;
            case "--bench": Check.Bench(args[1], args.Length > 2); return;
            case "--check": RunCheck(args[1], args.Length > 2 ? args[2] : ""); return;
        }
        using var mutex = new Mutex(true, Names.Single, out bool first);
        if (args.Length == 0) Launch("--settings"); // --tray：安靜啟動，不開設定視窗
        if (!first) return; // 已在執行：只要打開設定視窗
        Store.Tidy();
        Launch("--watch " + Process.GetCurrentProcess().Id);
        try { Resident.Run(Array.IndexOf(args, "--paused") < 0); }
        finally { SystemCursor.Restore(); }
    }

    public static void Launch(string arg) => Start(arg)?.Dispose();
    public static Process? Start(string arg)
    {
        try { return Process.Start(new ProcessStartInfo(typeof(Program).Assembly.Location, arg) { UseShellExecute = false, CreateNoWindow = true }); }
        catch (System.ComponentModel.Win32Exception) { return null; }
    }

    // 主程式不論怎麼結束(包含被強制關閉)，都把系統鼠標還原
    static void Watch(int pid)
    {
        try { using var p = Process.GetProcessById(pid); Native.Trim(); p.WaitForExit(); } catch (ArgumentException) { }
        SystemCursor.Restore();
    }

    // WPF 只在這幾個方法裡用到；不內嵌才能確保常駐程式不會載入它
    [MethodImpl(MethodImplOptions.NoInlining)] static void ShowSettings() => MainWindow.Open();
    [MethodImpl(MethodImplOptions.NoInlining)] static void ShowStory() => StoryWindow.Open();
    [MethodImpl(MethodImplOptions.NoInlining)] static void RunCheck(string f, string part) => Environment.ExitCode = Check.Run(f, part);

    /// 開發用：把每個動作依時間順序畫成一排，另存圖示底圖
    /// 把「抱起來、搖晃、放下」照實際的動作邏輯拍成一格一格的圖(每列 10 格，每秒 25 格)，供製作預覽用
    static unsafe void Film(string file, Animal animal, string show)
    {
        bool tail = show == "tail", roll = show == "roll", ill = show == "dizzy"; // tail：追尾巴；roll：翻滾和抱著搖暈；dizzy：跟著鼠標時搖暈、抱著搖暈後提早放下；其他：抱起來
        const int w = 300, h = 210, n = 130; var shots = new List<System.Drawing.Bitmap>(); var r = new Gfx.Renderer(animal); uint* px = (uint*)Marshal.AllocHGlobal(n * n * 4);
        foreach (var from in ill ? new[] { "踉", "放" } : roll ? new[] { "滾", "暈" } : tail ? new[] { "追", "坐", "斷" } : new[] { "站", "跑", "睡" })
        {
            Brain b = new(3); double mx = 5, my = 5; bool Ready() => from switch { "跑" => b.Pose.Run == 1, "坐" => b.Act == Act.Sit && b.Pose.Low < 0, "睡" => b.Act == Act.Sleep && b.Pose.Lie < 0, _ => b.Act == Act.Stand && b.Turn < 1.2 && b.Pose.Low < 0 };
            for (int seed = 3; seed < 40; seed++) { b = new(seed); int i = 0; for (; i < 60 * 200 && !(i > 60 && Ready()); i++) b.Roam(1 / 60.0, mx, my, n, 0, 0, 1920, 1040); if (Ready() && b.X is > 500 and < 1400 && b.Y is > 300 and < 900) break; }
            double ox = b.X - w / 2, oy = b.Y - 125, x = b.X, y = b.Y; mx = x; my = y;
            if (tail) { b.Chases = true; b.Play(); }
            if (from == "踉") { b = new(3); mx = 900; my = 500; for (int i = 0; i < 120; i++) b.Step(1 / 60.0, mx, my, n, 0, 0, 1920, 1080); x = mx; ox = x - 120; oy = b.Y - 125; }
            bool shaken = false;
            for (int f = 0; f < (ill ? 210 : tail || roll ? 150 : 92); f++)
            {
                double t = f / 25.0; if (f <= 8 && from != "踉") { x = mx = b.X; y = my = b.Y; ox = x - w / 2; oy = y - 125; }
                if (ill) { if (from == "放") { if (f == 8) b.Press(x, y); if (f == 92) b.Release(); if (f is > 8 and < 92) { double u = Math.Min(1, (f - 8) / 12.0); my = y - 40 * u * u * (3 - 2 * u); } if (f == 9) mx = x + 7; } }
                else if (roll)
                {
                    if (from == "滾") { if (f is 8 or 95) b.Wheel(-120); if (f == 50) b.Wheel(120); }
                    else { if (f == 8) b.Press(x, y); if (f == 138) b.Release(); if (f is > 8 and < 138) { double u = Math.Min(1, (f - 8) / 12.0); my = y - 40 * u * u * (3 - 2 * u); } if (f == 9) mx = x + 7; }
                }
                else if (tail) { if (from == "斷" && f == 60) b.Press(mx = b.X, my = b.Y); if (from == "斷" && f is > 60 and < 110) { mx = b.X; my = 0; double u = Math.Min(1, (f - 60) / 14.0); mx = x; my = y - 45 * u * u * (3 - 2 * u); } if (from == "斷" && f == 110) b.Release(); }
                else if (f == 8) b.Press(x, y); if (!ill && !tail && !roll && f == 62) b.Release();
                if (!ill && !tail && !roll && f >= 8 && f < 62) { double u = Math.Min(1, (t - .32) / .5); mx = x + (t > .7 ? 55 * Math.Sin((t - .7) * 4.2) : 0); my = y - 45 * u * u * (3 - 2 * u); }
                for (int k = 0; k < 4; k++) { if (from == "踉") { shaken |= b.Reeling; if (f >= 8 && !shaken) mx = x + 55 * Math.Sin((f - 8 + k / 4.0) / 25 * 26); else if (f > 8) mx += ((f > 163 ? ox + 262 : x) - mx) * (f > 163 ? .04 : .1); b.Step(.01, mx, my, n, 0, 0, 1920, 1080); continue; } if (from is "暈" or "放" && f is > 20 and < 83) mx = x + 55 * Math.Sin((f - 20 + k / 4.0) / 25 * 26); b.Roam(.01, mx, my, n, 0, 0, 1920, 1040); }
                r.Draw(px, n, b.Pose, true, b.FaceRight);
                var shot = new System.Drawing.Bitmap(w, h); using var g = System.Drawing.Graphics.FromImage(shot); g.Clear(System.Drawing.Color.FromArgb(0xB9, 0xCD, 0xC6));
                using var pic = new System.Drawing.Bitmap(n, n, n * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, (IntPtr)px); g.DrawImage(pic, (int)(b.X - ox) - n / 2, (int)(b.Y - oy) - n / 2, n, n); if (from == "踉") g.FillEllipse(System.Drawing.Brushes.White, (int)(mx - ox) - 5, (int)(my - oy) - 5, 10, 10); shots.Add(shot);
            }
        }
        using var film = new System.Drawing.Bitmap(w * 10, h * ((shots.Count + 9) / 10)); using (var g = System.Drawing.Graphics.FromImage(film)) for (int i = 0; i < shots.Count; i++) g.DrawImage(shots[i], i % 10 * w, i / 10 * h, w, h);
        film.Save(file);
    }

    /// 閒著時的小動作：跟著鼠標時依序演噴嚏、刨地、咬鼠標、追尾巴追到頭暈，白點是鼠標；file 之後每列 10 格，每秒 25 格
    static unsafe void Tricks(string file, Animal animal)
    {
        const int w = 260, h = 210, n = 130; var r = new Gfx.Renderer(animal); uint* px = (uint*)Marshal.AllocHGlobal(n * n * 4); var shots = new List<System.Drawing.Bitmap>();
        foreach (var (t, frames) in new[] { (Brain.Trick.Sneeze, 70), (Brain.Trick.Dig, 110), (Brain.Trick.Bite, 160), (Brain.Trick.Chase, r.Art.Chases ? 270 : 0) })
        {
            var b = new Brain(4) { Tricks = true, Chases = r.Art.Chases, Giddy = 1 }; double mx = 900, my = 500; for (int i = 0; i < 60; i++) b.Step(1 / 60.0, mx, my, n, 0, 0, 1920, 1080);
            mx += 200; my += 20; for (int i = 0; i < 120; i++) b.Step(1 / 60.0, mx, my, n, 0, 0, 1920, 1080); b.Play(t); double ox = b.X - w / 2, oy = b.Y - 125;
            for (int f = 0; f < frames; f++)
            {
                for (int k = 0; k < 4; k++) b.Step(.01, mx, my, n, 0, 0, 1920, 1080);
                r.Draw(px, n, b.Pose, true, b.FaceRight); var shot = new System.Drawing.Bitmap(w, h); using var g = System.Drawing.Graphics.FromImage(shot); g.Clear(System.Drawing.Color.FromArgb(0xB9, 0xCD, 0xC6)); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var pic = new System.Drawing.Bitmap(n, n, n * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, (IntPtr)px); g.DrawImage(pic, (int)(b.X - ox) - n / 2, (int)(b.Y - oy) - n / 2, n, n);
                float x = (float)(mx - ox), y = (float)(my - oy); g.FillEllipse(System.Drawing.Brushes.White, x - 8.5f, y - 8.5f, 17, 17); g.FillEllipse(System.Drawing.Brushes.DarkSlateGray, x - 5.5f, y - 5.5f, 11, 11); shots.Add(shot);
            }
        }
        using var film = new System.Drawing.Bitmap(w * 10, h * ((shots.Count + 9) / 10)); using (var g = System.Drawing.Graphics.FromImage(film)) for (int i = 0; i < shots.Count; i++) g.DrawImage(shots[i], i % 10 * w, i / 10 * h, w, h);
        film.Save(file);
    }

    /// 設定視窗卡片上的小圖，動物還沒下載時也看得到
    static unsafe void Thumbs(string folder)
    {
        const int n = 352; uint* px = (uint*)Marshal.AllocHGlobal(n * n * 4);
        foreach (var a in Animal.All)
        {
            new Gfx.Renderer(a).Draw(px, n, new Pose(Act.Sit, 1), false);
            using var pic = new System.Drawing.Bitmap(n, n, n * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, (IntPtr)px); pic.Save(Path.Combine(folder, a.Id + ".png"));
        }
    }

    static unsafe void Sheet(string file, Animal animal)
    {
        const int c = 130, w = 14;
        Func<double, Pose>[] rows = [q => new(Act.Walk, 1, q * 2 * Math.PI), q => new(Act.Walk, 1, q * 2 * Math.PI, 0, 0, q * Math.PI), q => new(Act.Walk, 1, q * 4 * Math.PI, Turn: 1.2, Run: q), q => new(Act.Walk, 1, q * 2 * Math.PI, Turn: 1.2, Run: 1), q => new(Act.Walk, 1, q * 2 * Math.PI, Turn: 2.3, Run: 1), q => new(Act.Stand, q * 3.5), q => new(Act.Sit, 0, Low: q), q => new(Act.Sit, q * 3.5),
            q => Slap(q, 0), q => Slap(q, 1), q => Slap(q, 2), q => new(Act.Roll, 1, Angle: q * q * 135, Curl: q), q => new(Act.Roll, 1, Angle: -q * q * 135, Turn: 2.3, Curl: q), q => new(Act.Roll, 1, 0, 0, q * 360), q => new(Act.Roll, 1, 0, 0, q * 360, 2.3), q => new(Act.Sit, 0, Low: q, Shut: true), q => new(Act.Sit, 0, Shut: true, Toss: q * 2 - 1), q => new(Act.Dizzy, q, Stars: q, Orbit: q * 5), q => new(Act.Sleep, 0, Lie: q), q => new(Act.Sleep, 0, Turn: 2.2, Lie: q), q => new(Act.Sleep, q * 6), q => new(Act.Sleep, 4, Turn: q * Math.PI)];
        static Pose Slap(double q, int paw) { double h = (q * Brain.SlapTime - Brain.Contact) / .2; return new(Act.Swat, 1, 0, q, 0, .86, paw, h is > 0 and < 1 ? h : 0); }
        using var sheet = new System.Drawing.Bitmap(c * w, c * rows.Length);
        using var g = System.Drawing.Graphics.FromImage(sheet);
        var r = new Gfx.Renderer(animal);
        g.Clear(System.Drawing.Color.FromArgb(0xB9, 0xCD, 0xC6));
        uint* px = (uint*)Marshal.AllocHGlobal(256 * 256 * 4);
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < w; x++)
            {
                r.Draw(px, c, rows[y](x / (double)w), true);
                using var b = new System.Drawing.Bitmap(c, c, c * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, (IntPtr)px);
                g.DrawImage(b, x * c, y * c, c, c);
            }
        sheet.Save(file);
        r.Draw(px, 256, new Pose(Act.Sit, 0), true, false, false);
        using var icon = new System.Drawing.Bitmap(256, 256, 256 * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, (IntPtr)px);
        icon.Save(file + ".icon.png");
    }
}
