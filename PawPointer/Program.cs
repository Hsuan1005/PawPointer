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
            case "--sheet": Sheet(args[1], Animal.Find(args.Length > 2 ? args[2] : null)); return;
            case "--bench": Check.Bench(args[1]); return;
            case "--check": RunCheck(args[1]); return;
        }
        using var mutex = new Mutex(true, "PawPointer.Single", out bool first);
        if (args.Length == 0) Launch("--settings"); // --tray：安靜啟動，不開設定視窗
        if (!first) return; // 已在執行：只要打開設定視窗
        try { File.Delete(typeof(Program).Assembly.Location.Replace(".exe", ".old.exe")); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // 更新時留下的舊版
        Launch("--watch " + Process.GetCurrentProcess().Id);
        try { Resident.Run(); }
        finally { SystemCursor.Restore(); }
    }

    public static void Launch(string arg)
    {
        using var p = Process.Start(new ProcessStartInfo(typeof(Program).Assembly.Location, arg) { UseShellExecute = false, CreateNoWindow = true });
    }

    // 主程式不論怎麼結束(包含被強制關閉)，都把系統鼠標還原
    static void Watch(int pid)
    {
        try { using var p = Process.GetProcessById(pid); Native.Trim(); p.WaitForExit(); } catch (ArgumentException) { }
        SystemCursor.Restore();
    }

    // WPF 只在這兩個方法裡用到；不內嵌才能確保常駐程式不會載入它
    [MethodImpl(MethodImplOptions.NoInlining)] static void ShowSettings() => MainWindow.Open();
    [MethodImpl(MethodImplOptions.NoInlining)] static void RunCheck(string f) => Environment.ExitCode = Check.Run(f);

    /// 開發用：把每個動作依時間順序畫成一排，另存圖示底圖
    static unsafe void Sheet(string file, Animal animal)
    {
        const int c = 130, w = 14;
        Func<double, Pose>[] rows = [q => new(Act.Walk, 1, q * 2 * Math.PI), q => new(Act.Walk, 1, q * 2 * Math.PI, 0, 0, q * Math.PI), q => new(Act.Walk, 1, q * 4 * Math.PI, Turn: 1.2, Run: q), q => new(Act.Walk, 1, q * 2 * Math.PI, Turn: 1.2, Run: 1), q => new(Act.Walk, 1, q * 2 * Math.PI, Turn: 2.3, Run: 1), q => new(Act.Stand, q * 3.5), q => new(Act.Sit, 0, Low: q), q => new(Act.Sit, q * 3.5),
            q => Slap(q, 0), q => Slap(q, 1), q => Slap(q, 2), q => new(Act.Roll, 1, Curl: q), q => new(Act.Roll, 1, Turn: 2.3, Curl: q), q => new(Act.Roll, 1, 0, 0, q * 360), q => new(Act.Roll, 1, 0, 0, q * 360, 2.3), q => new(Act.Dizzy, q), q => new(Act.Sleep, 0, Lie: q), q => new(Act.Sleep, 0, Turn: 2.2, Lie: q), q => new(Act.Sleep, q * 6), q => new(Act.Sleep, 4, Turn: q * Math.PI)];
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
