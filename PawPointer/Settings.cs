using System.Globalization;
using System.Text;
namespace PawPointer;

public class Settings
{
    public string Pet = "orange";
    public double Size = 90;
    public Marker Marker = Marker.Paw;
    public bool Outline = true;

    static string FilePath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json");

    // 格式固定且只有四個欄位，手動解析可以省下載入 JSON 函式庫的記憶體
    public static Settings Load()
    {
        var s = new Settings();
        try
        {
            var t = File.ReadAllText(FilePath).Split(['{', '}', ':', ',', '"', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i + 1 < t.Length; i += 2)
                switch (t[i])
                {
                    case "Pet": s.Pet = t[i + 1]; break;
                    case "Size": if (double.TryParse(t[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) s.Size = Math.Max(50, Math.Min(180, d)); break;
                    case "Marker": if (Enum.TryParse<Marker>(t[i + 1], out var m)) s.Marker = m; break;
                    case "Outline": s.Outline = t[i + 1] == "true"; break;
                }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return s;
    }

    public void Save()
    {
        try { File.WriteAllText(FilePath, FormattableString.Invariant($"{{\"Pet\":\"{Pet}\",\"Size\":{Size:0},\"Marker\":{(int)Marker},\"Outline\":{(Outline ? "true" : "false")}}}"), new UTF8Encoding(false)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // 唯讀資料夾：只是不記住設定
    }
}
