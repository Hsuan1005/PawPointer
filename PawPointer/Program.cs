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
            case "--sheet": Sheet(args[1]); return;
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
        try { using var p = Process.GetProcessById(pid); p.WaitForExit(); } catch (ArgumentException) { }
        SystemCursor.Restore();
    }

    // WPF 只在這兩個方法裡用到；不內嵌才能確保常駐程式不會載入它
    [MethodImpl(MethodImplOptions.NoInlining)] static void ShowSettings() => MainWindow.Open();
    [MethodImpl(MethodImplOptions.NoInlining)] static void RunCheck(string f) => Environment.ExitCode = Check.Run(f);

    /// 開發用：把每隻動物的每個動作畫成一張總覽圖
    static unsafe void Sheet(string file)
    {
        const int c = 130;
        Pose[] poses = [new(Act.Sit, 1), new(Act.Walk, 1, .9), new(Act.Stand, 1), new(Act.Swat, 1, 0, .2), new(Act.Swat, 1, 0, .6, 0, .86, 0, .2), new(Act.Swat, 1, 0, .2, 0, .86, 1), new(Act.Swat, 1, 0, .6, 0, .86, 1, .2), new(Act.Swat, 1, 0, .2, 0, .86, 2), new(Act.Swat, 1, 0, .6, 0, .86, 2, .2), new(Act.Swat, 1, 0, .6, 0, 2.6, 2, .2), new(Act.Roll, 1, 0, 0, 40), new(Act.Dizzy, 1), new(Act.Sleep, 1),
            new(Act.Walk, 1, .9, 0, 0, 0), new(Act.Walk, 1, .9, 0, 0, .8), new(Act.Walk, 1, .9, 0, 0, 1.57), new(Act.Walk, 1, .9, 0, 0, 2.4), new(Act.Walk, 1, .9, 0, 0, 3.14), new(Act.Sit, 1, 0, 0, 0, 0), new(Act.Sit, 1, 0, 0, 0, 2.5)];
        using var sheet = new System.Drawing.Bitmap(c * Pet.All.Length, c * poses.Length);
        using var g = System.Drawing.Graphics.FromImage(sheet);
        using var r = new Gfx.Renderer();
        g.Clear(System.Drawing.Color.FromArgb(0xB9, 0xCD, 0xC6));
        uint* px = (uint*)Marshal.AllocHGlobal(c * c * 4);
        for (int y = 0; y < poses.Length; y++)
            for (int x = 0; x < Pet.All.Length; x++)
            {
                r.Draw(px, c, Pet.All[x], poses[y], true);
                using var b = new System.Drawing.Bitmap(c, c, c * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, (IntPtr)px);
                g.DrawImage(b, x * c, y * c, c, c);
            }
        sheet.Save(file);
        // 程式圖示的底圖
        const int k = 256; px = (uint*)Marshal.AllocHGlobal(k * k * 4);
        r.Draw(px, k, Pet.Find("orange"), new Pose(Act.Sit, 1), true, false, false);
        using var icon = new System.Drawing.Bitmap(k, k, k * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, (IntPtr)px);
        icon.Save(file + ".icon.png");
    }
}
