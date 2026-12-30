using System.Security;
using Microsoft.Win32;
namespace PawPointer;

/// 開機自動啟動：登記在目前使用者的「啟動應用程式」，不需要系統管理員權限。只有設定視窗會用到，不影響常駐程式的記憶體
public static class Startup
{
    const string Name = "PawPointer";
    public static string Root = @"Software\Microsoft\Windows\CurrentVersion"; // 檢查時換成別的位置，才不會動到真正的設定
    static string Run => Root + @"\Run";
    static string Approved => Root + @"\Explorer\StartupApproved\Run"; // 工作管理員裡的開關記在這裡
    static string Me => typeof(Startup).Assembly.Location;
    public static string Command(string exe) => $"\"{exe}\" --tray"; // 安靜啟動，不開設定視窗

    /// 登記的程式位置，沒登記時為 null
    static string? Registered()
    {
        using var k = Registry.CurrentUser.OpenSubKey(Run);
        var t = (k?.GetValue(Name) as string)?.Split('"'); return t?.Length > 1 ? t[1] : null;
    }

    public static bool Enabled
    {
        get
        {
            try
            {
                if (!string.Equals(Registered(), Me, StringComparison.OrdinalIgnoreCase)) return false;
                using var k = Registry.CurrentUser.OpenSubKey(Approved);
                return !(k?.GetValue(Name) is byte[] { Length: > 0 } b && (b[0] & 1) != 0); // 奇數 = 在工作管理員裡關掉了
            }
            catch (Exception e) when (Denied(e)) { return false; }
        }
        set
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Run)) if (value) k.SetValue(Name, Command(Me)); else k.DeleteValue(Name, false);
                using (var k = Registry.CurrentUser.OpenSubKey(Approved, true)) k?.DeleteValue(Name, false);
            }
            catch (Exception e) when (Denied(e)) { } // 被公司政策等擋住：開關會跳回原本的狀態
        }
    }

    /// 程式被搬到別的地方時，把登記改成現在的位置；原本的檔案還在就不動
    public static void Repair()
    {
        try
        {
            if (Registered() is not string old || File.Exists(old)) return;
            using var k = Registry.CurrentUser.CreateSubKey(Run); k.SetValue(Name, Command(Me));
        }
        catch (Exception e) when (Denied(e)) { }
    }
    static bool Denied(Exception e) => e is SecurityException or UnauthorizedAccessException or IOException;
}
