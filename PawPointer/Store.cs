namespace PawPointer;

/// 動物的動作圖放在程式旁邊的 animals 資料夾，沒有的才下載。檔名帶有內容的雜湊值，所以圖改了就是另一個檔，新舊版不會混用。
/// 常駐程式也會用到，這裡不可以連網路(見 Download.cs)
public static class Store
{
    public static string Root = AppDomain.CurrentDomain.BaseDirectory; // 檢查時換成別的位置
    static string Dir => Path.Combine(Root, "animals");
    /// 這一版程式需要的圖：代號 → SHA-256。建置時由 csproj 產生
    public static readonly Dictionary<string, string> Known = Read(new StreamReader(typeof(Store).Assembly.GetManifestResourceStream("animals.txt")!).ReadToEnd());

    /// 每行「代號 雜湊值」
    public static Dictionary<string, string> Read(string text)
    {
        var all = new Dictionary<string, string>();
        foreach (var line in text.Split('\n')) { var p = line.Trim().Split(' '); if (p.Length == 2 && Hash(p[1]) && Plain(p[0])) all[p[0]] = p[1]; }
        return all;
    }
    public static bool Hash(string s) { foreach (char c in s) if (c is not (>= '0' and <= '9' or >= 'a' and <= 'f')) return false; return s.Length == 64; }
    static bool Plain(string s) { foreach (char c in s) if (c is < 'a' or > 'z') return false; return s.Length > 0; }

    public static string Name(string id, string hash) => $"{id}-{hash.Substring(0, 8)}.sprites";
    public static string PathOf(string id, string hash) => Path.Combine(Dir, Name(id, hash));
    public static string PathOf(Animal a) => PathOf(a.Id, Known[a.Id]);
    /// 下載完核對過才會改成正式檔名，所以檔案在就是好的
    public static bool Has(Animal a) => File.Exists(PathOf(a));

    /// 已經接來的動物(代號)。圖是舊版的也算，更新時才會一起換新
    public static List<string> Here()
    {
        var all = new List<string>();
        try { if (Directory.Exists(Dir)) foreach (var a in Animal.All) foreach (var f in Directory.GetFiles(Dir, a.Id + "-*.sprites")) if (Path.GetFileName(f).Length == Name(a.Id, Known[a.Id]).Length) { all.Add(a.Id); break; } }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return all;
    }

    /// 送回家：清掉牠的圖，之後可以再接來
    public static void Home(Animal a)
    {
        try { if (Directory.Exists(Dir)) foreach (var f in Directory.GetFiles(Dir, a.Id + "-*.sprites*")) Delete(f); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// 下載到一半的檔名帶有總長度，設定視窗才知道進度。0..1，沒在下載時為 0
    public static double Progress(Animal a)
    {
        try
        {
            foreach (var f in Directory.GetFiles(Dir, Path.GetFileName(PathOf(a)) + ".*.part"))
            { var p = f.Split('.'); if (long.TryParse(p[p.Length - 2], out long all) && all > 0) return Math.Min(1, new FileInfo(f).Length / (double)all); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return 0;
    }

    /// 清掉更新後留下的舊程式，以及這一版用不到的舊圖。只刪自己命名的檔案
    public static void Tidy()
    {
        try
        {
            foreach (var f in Directory.GetFiles(Root, "PawPointer.old*.exe")) Delete(f);
            if (!Directory.Exists(Dir)) return;
            foreach (var f in Directory.GetFiles(Dir, "*.sprites*"))
            {
                string n = Path.GetFileName(f); int dash = n.IndexOf('-'), dot = n.IndexOf(".sprites");
                if (dash < 1 || dot != dash + 9) continue;
                bool used = Known.TryGetValue(n.Substring(0, dash), out var h) && n.StartsWith(Name(n.Substring(0, dash), h));
                if (!used) Delete(f);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    static void Delete(string f) { try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
}
