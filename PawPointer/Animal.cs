namespace PawPointer;

/// 可以選的動物。新增一種：把 Wolf3D 產生的 <代號>.sprites 放進 animals 資料夾、用 --thumbs 產生小圖，再到這裡加一行(圖檔大小以 MB 計，檢查時會核對)，設定畫面就會出現
public record Animal(string Id, string Name, int MB, string Intro, string Kind = "狗")
{
    /// Storybook 的分類；還沒有動物的分類會顯示尚未推出
    public static readonly string[] Kinds = ["狗", "貓", "兔子"];
    public static readonly Animal[] All =
    [
        new("wolf", "波萬", 71, "紅棕色的小狼，有一條蓬蓬的長尾巴"),
        new("dog", "貝莉", 65, "垂耳朵的黑色小狗，閒著會追自己的尾巴"),
        new("shiba", "小魯", 82, "黃黑相間的米克斯，閒著會追自己的尾巴"),
        new("gray", "溫尼", 77, "臉頰蓬蓬的灰狼，閒著會追自己的尾巴"),
    ];
    /// 找不到時(例如設定檔寫了已移除的動物)用第一種
    public static Animal Find(string? id) => Array.Find(All, a => a.Id == id) ?? All[0];
}
