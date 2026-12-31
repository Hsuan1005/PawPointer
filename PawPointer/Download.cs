using System.Net;
using System.Security.Cryptography;
namespace PawPointer;

/// 從 GitHub 下載。只在短暫執行的獨立程序裡使用，常駐程式不載入網路功能
public static class Download
{
    public static string Site = Update.Text("Site") ?? "https://github.com/Hsuan1005/PawPointer/releases/"; // 檢查時換成本機資料夾；建置時填的 Site 只用在發布前試更新的那份「舊版」

    /// 連不上、寫不進去、內容不對都算下載失敗，之後再試
    public static bool Failed(Exception e) => e is WebException or IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException;

    static WebResponse Open(string url, long from = 0)
    {
        var q = WebRequest.Create(url);
        if (q is HttpWebRequest h) { h.UserAgent = "PawPointer"; h.Timeout = h.ReadWriteTimeout = 30000; h.CachePolicy = new(System.Net.Cache.RequestCacheLevel.BypassCache); if (from > 0) h.AddRange(from); }
        return q.GetResponse();
    }

    /// 小段文字；超過 64 KB 就不是我們要的東西
    public static string Text(string url)
    {
        using var r = Open(url); using var s = new StreamReader(r.GetResponseStream()!); var buf = new char[65536]; int n = s.ReadBlock(buf, 0, buf.Length);
        return n < buf.Length ? new string(buf, 0, n) : throw new InvalidDataException(url);
    }

    /// 下載並核對雜湊值，對了才改成正式檔名。中斷時留著已下載的部分，下次接著下載
    public static void File(string url, string to, string hash)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        using var one = new Mutex(false, "PawPointer.Download." + hash);
        try { one.WaitOne(); } catch (AbandonedMutexException) { }
        try
        {
            if (System.IO.File.Exists(to)) { if (HashOf(to) == hash) return; System.IO.File.Delete(to); }
            string? part = null; long have = 0;
            foreach (var f in Directory.GetFiles(Path.GetDirectoryName(to)!, Path.GetFileName(to) + ".*.part")) { part = f; have = new FileInfo(f).Length; }
            if (part != null && part.EndsWith($".{have}.part")) { if (HashOf(part) == hash) { System.IO.File.Move(part, to); return; } System.IO.File.Delete(part); part = null; have = 0; }
            using (var r = Open(url, have))
            {
                bool more = have > 0 && r is HttpWebResponse { StatusCode: HttpStatusCode.PartialContent };
                if (!more) { if (part != null) System.IO.File.Delete(part); part = $"{to}.{r.ContentLength}.part"; }
                using var from = r.GetResponseStream()!; using var file = new FileStream(part!, more ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read);
                from.CopyTo(file, 1 << 16);
            }
            if (HashOf(part!) != hash) { System.IO.File.Delete(part!); throw new InvalidDataException(url); }
            System.IO.File.Move(part!, to);
        }
        finally { one.ReleaseMutex(); }
    }

    public static string HashOf(string file)
    {
        using var s = System.IO.File.OpenRead(file); using var h = SHA256.Create();
        return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
    }

    /// 動物的圖都放在同一個發布頁，各版本共用
    public static void Animal(string id, string hash) => File(Site + "download/animals/" + Store.Name(id, hash), Store.PathOf(id, hash), hash);

    /// --fetch：下載一隻動物，好了就通知常駐程式。傳回 0 表示成功
    public static int Fetch(string id)
    {
        if (!Store.Known.TryGetValue(id, out var hash)) return 1;
        try { Animal(id, hash); } catch (Exception e) when (Failed(e)) { return 1; }
        Native.PostMessage(Native.FindWindow(Resident.ClassName, null), Resident.MsgReload, 0, 0);
        return 0;
    }
}
