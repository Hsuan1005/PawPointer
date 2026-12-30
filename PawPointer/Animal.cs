namespace PawPointer;

/// 可以選的動物。新增一種：把 Wolf3D 產生的 <代號>.sprites 放進 animals 資料夾、用 --thumbs 產生小圖，再到這裡加一行，設定畫面就會出現
public record Animal(string Id, string Name)
{
    public static readonly Animal[] All =
    [
        new("wolf", "波萬"),
        new("dog", "貝莉"),
        new("shiba", "小魯"),
        new("gray", "溫尼"),
    ];
    /// 找不到時(例如設定檔寫了已移除的動物)用第一種
    public static Animal Find(string? id) => Array.Find(All, a => a.Id == id) ?? All[0];
}
