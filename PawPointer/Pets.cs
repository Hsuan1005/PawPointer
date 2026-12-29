using PawPointer.Gfx;
namespace PawPointer;

public enum Kind { Quad, Bird, Frog, Sprite }
public enum Ear { None, Pointy, Fox, Floppy, Round, Long }
public enum Tail { None, Slim, Bushy, Curl, Stub, Thick }
public enum Mark { None, Tabby, Calico, Cheeks, Panda, Penguin }

/// 一隻動物的外觀。要新增動物，在 All 加一行即可。
public record Pet(string Id, string Name, string Group, Kind Kind, Color Main, Color Light, Color Accent,
    Color Paw, Ear Ear, Tail Tail, Mark Mark = Mark.None, Color? Iris = null)
{
    static Color C(string hex) => Color.Hex(hex);

    public static readonly Pet[] All =
    [
        new("blackcat", "黑貓", "貓咪", Kind.Quad, C("#2B2B36"), C("#3A3A48"), C("#6B5566"), C("#2B2B36"), Ear.Pointy, Tail.Slim, Mark.None, C("#8FE3B0")),
        new("orange", "橘貓", "貓咪", Kind.Quad, C("#F2A04B"), C("#FFF0DC"), C("#D97B26"), C("#FFF0DC"), Ear.Pointy, Tail.Slim, Mark.Tabby),
        new("calico", "三花貓", "貓咪", Kind.Quad, C("#FFF8EE"), C("#FFFFFF"), C("#EE9A4D"), C("#FFF8EE"), Ear.Pointy, Tail.Slim, Mark.Calico),
        new("graycat", "灰虎斑", "貓咪", Kind.Quad, C("#9AA5B5"), C("#EEF1F5"), C("#667388"), C("#EEF1F5"), Ear.Pointy, Tail.Slim, Mark.Tabby, C("#F4D35E")),
        new("shiba", "柴犬", "狗狗", Kind.Quad, C("#DE9150"), C("#FFF3E2"), C("#B96C31"), C("#FFF3E2"), Ear.Pointy, Tail.Curl, Mark.Cheeks),
        new("puppy", "垂耳狗", "狗狗", Kind.Quad, C("#F3E3CB"), C("#FFFFFF"), C("#9A6440"), C("#F3E3CB"), Ear.Floppy, Tail.Slim),
        new("panda", "熊貓", "野生動物", Kind.Quad, C("#FBFBF8"), C("#FFFFFF"), C("#33343D"), C("#33343D"), Ear.Round, Tail.Stub, Mark.Panda, C("#FFFFFF")),
        new("fox", "狐狸", "野生動物", Kind.Quad, C("#E8743B"), C("#FFF6EC"), C("#4A2E2A"), C("#4A2E2A"), Ear.Fox, Tail.Bushy, Mark.Cheeks),
        new("wolf", "小狼", "野生動物", Kind.Sprite, C("#7A4D56"), C("#E2D2BF"), C("#49362F"), C("#49362F"), Ear.Pointy, Tail.Bushy, Mark.None, C("#E0A03A")), // 3D 模型拍成的動作圖
        new("otter", "水獺", "野生動物", Kind.Quad, C("#8A6147"), C("#E3C9AE"), C("#64432F"), C("#6F4C37"), Ear.Round, Tail.Thick, Mark.Cheeks),
        new("capybara", "水豚", "野生動物", Kind.Quad, C("#B58356"), C("#A06F45"), C("#835735"), C("#7C5334"), Ear.Round, Tail.None),
        new("penguin", "企鵝", "野生動物", Kind.Bird, C("#3B4A66"), C("#FFFFFF"), C("#F5A62F"), C("#F5A62F"), Ear.None, Tail.None, Mark.Penguin),
        new("rabbit", "兔子", "小寵物", Kind.Quad, C("#F1E9E6"), C("#FFFFFF"), C("#F2AFB6"), C("#F1E9E6"), Ear.Long, Tail.Stub),
        new("duck", "小鴨", "小寵物", Kind.Bird, C("#FFD34E"), C("#FFE58C"), C("#F28A2E"), C("#F28A2E"), Ear.None, Tail.None),
        new("frog", "青蛙", "小寵物", Kind.Frog, C("#76BE59"), C("#E3F3C4"), C("#5AA041"), C("#5AA041"), Ear.None, Tail.None),
    ];
    public static Pet Find(string id) => Array.Find(All, p => p.Id == id) ?? All[0];
}
