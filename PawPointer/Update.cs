using System.Diagnostics;
using System.Linq;
using System.Reflection;
namespace PawPointer;

/// 自動更新：由常駐程式定時用 --update 啟動，做完就結束。
/// 先把新程式和已接來的動物的新圖都下載核對好，才換掉程式並重新啟動，所以中途失敗也不影響使用
public static class Update
{
    public const int Latest = 0, Failed = 1, Busy = 2, Done = 3; // 結束代碼
    /// 建置時間(yyyyMMddHHmm，UTC)，越大越新。自己在電腦上建置的為 0，不會自動更新，以免蓋掉
    public static readonly long Build = Meta("Build");
    public static string Version => (Edition.Formal || Build == 0 ? "版本 " : "測試 ") + typeof(Update).Assembly.GetName().Version.ToString(3) + (Build == 0 ? "（自行建置）" : $"（{Build}）");
    static string Me => typeof(Update).Assembly.Location;
    static long Meta(string key) => long.TryParse(Text(key), out long v) ? v : 0;
    public static string? Text(string key) { foreach (var a in typeof(Update).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()) if (a.Key == key) return a.Value; return null; }

    /// 新版的說明檔：第一行「build 建置時間」、第二行「exe 雜湊值」，其餘和 animals.txt 相同
    public static (long Build, string Exe, Dictionary<string, string> Animals)? Read(string text)
    {
        long build = 0; string exe = "";
        foreach (var line in text.Split('\n')) { var p = line.Trim().Split(' '); if (p.Length != 2) continue; if (p[0] == "build") long.TryParse(p[1], out build); else if (p[0] == "exe" && Store.Hash(p[1])) exe = p[1]; }
        var animals = Store.Read(text); animals.Remove("exe");
        return build > 0 && exe != "" && animals.Count > 0 ? (build, exe, animals) : null;
    }

    /// 有新版就下載好，放在 PawPointer.new.exe。傳回是否有新版可換
    public static bool Prepare(long mine, bool test, IEnumerable<string> animals, string fresh)
    {
        string at = Download.Site + (test ? "download/dev/" : "latest/download/");
        string text; try { text = Download.Text(at + "manifest.txt"); } catch (System.Net.WebException e) when (e.Response is System.Net.HttpWebResponse { StatusCode: System.Net.HttpStatusCode.NotFound }) { return false; } // 還沒有支援自動更新的版本
        var m = Read(text) ?? throw new InvalidDataException(at);
        if (m.Build <= mine) return false;
        if (File.Exists(fresh)) File.Delete(fresh);
        Download.File(at + "PawPointer.exe", fresh, m.Exe);
        foreach (var id in animals) if (m.Animals.TryGetValue(id, out var hash)) Download.Animal(id, hash); // 圖沒改的已經在，不會重新下載
        return true;
    }

    /// 執行中的程式不能刪除，但可以改名；換不成就改回來
    public static void Swap(string exe, string fresh)
    {
        string old = exe.Replace(".exe", ".old.exe");
        try { File.Delete(old); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { old = exe.Replace(".exe", $".old{DateTime.UtcNow.Ticks}.exe"); }
        File.Move(exe, old);
        try { File.Move(fresh, exe); } catch { File.Move(old, exe); throw; }
    }

    /// asked：使用者自己按的，設定視窗開著也照樣更新，更新後再打開
    public static int Run(bool asked)
    {
        using var one = new Mutex(true, Names.Update, out bool first); if (!first) return Busy;
        var cfg = Settings.Load(); if (Build == 0) return Latest;
        nint window = Native.FindWindow(null, Names.Title); if (window != 0 && !asked) return Busy;
        try
        {
            string fresh = Me.Replace(".exe", ".new.exe");
            if (!Prepare(Build, !Edition.Formal, cfg.Fresh ? Store.Here() : Store.Here().Union([cfg.Animal.Id]), fresh)) return Latest;
            nint pet = Native.FindWindow(Resident.ClassName, null); int state = 0; Process? running = null;
            if (pet != 0)
            {
                Native.GetWindowThreadProcessId(pet, out int id); running = Process.GetProcessById(id);
                if (!string.Equals(running.MainModule.FileName, Me, StringComparison.OrdinalIgnoreCase)) running = null; // 執行中的是放在別處的另一份，不去動它
                else state = (int)Native.SendMessage(pet, Resident.MsgState, 0, 0);
            }
            Swap(Me, fresh);
            if (window != 0) Native.PostMessage(window, 0x10, 0, 0); // WM_CLOSE
            if (running != null) { Native.PostMessage(pet, Resident.MsgQuit, 0, 0); if (!running.WaitForExit(10000)) return Done; } // 關不掉就等下次啟動再換新
            Thread.Sleep(600); // 等舊的看守程序還原完鼠標
            if (window != 0) Program.Launch(""); else if (running != null) Program.Launch((state & 1) != 0 ? "--tray" : "--tray --paused");
            return Done;
        }
        catch (Exception e) when (Download.Failed(e) || e is System.ComponentModel.Win32Exception or InvalidOperationException or ArgumentException) { return Failed; }
    }
}
