using System.Globalization;
using System.Text;
namespace PawPointer;

public class Settings
{
    public double Size = 90;
    public Animal Animal = Animal.All[0];
    public Marker Marker = Marker.Paw;
    public bool Outline = true;
    public bool Update = true, Test; // 自動更新；也收測試版(每次修改都有)
    public bool Fresh = true; // 還沒存過設定，也就是第一次使用
    public bool Free; // 自由走動，不跟著鼠標

    static string FilePath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json");

    // 格式固定且只有幾個欄位，手動解析可以省下載入 JSON 函式庫的記憶體
    public static Settings Load()
    {
        var s = new Settings();
        try
        {
            var t = File.ReadAllText(FilePath).Split(['{', '}', ':', ',', '"', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            s.Fresh = false;
            for (int i = 0; i + 1 < t.Length; i += 2)
                switch (t[i])
                {
                    case "Size": if (double.TryParse(t[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) s.Size = Math.Max(50, Math.Min(180, d)); break;
                    case "Animal": s.Animal = Animal.Find(t[i + 1]); break;
                    case "Marker": if (Enum.TryParse<Marker>(t[i + 1], out var m)) s.Marker = m; break;
                    case "Update": s.Update = t[i + 1] == "true"; break;
                    case "Test": s.Test = t[i + 1] == "true"; break;
                    case "Free": s.Free = t[i + 1] == "true"; break;
                    case "Outline": s.Outline = t[i + 1] == "true"; break;
                }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return s;
    }

    public void Save()
    {
        Fresh = false;
        try { File.WriteAllText(FilePath, FormattableString.Invariant($"{{\"Animal\":\"{Animal.Id}\",\"Size\":{Size:0},\"Marker\":{(int)Marker},\"Outline\":{(Outline ? "true" : "false")},\"Free\":{(Free ? "true" : "false")},\"Update\":{(Update ? "true" : "false")},\"Test\":{(Test ? "true" : "false")}}}"), new UTF8Encoding(false)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // 唯讀資料夾：只是不記住設定
    }
}
