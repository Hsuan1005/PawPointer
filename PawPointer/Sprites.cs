using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO.Compression;
using PawPointer.Gfx;
using D = System.Drawing;
namespace PawPointer;

/// 用 3D 模型預先拍好的動作圖。圖留在程式檔裡，需要哪一格才解開哪一格，只保留目前這格，所以幾乎不佔記憶體。
/// 檔案由 Wolf3D/sprites.sh 產生；每格 200x200 畫布，面向左邊。
public sealed unsafe class Sprites
{
    static readonly Dictionary<string, Sprites> loaded = [];
    public static Sprites Get(string id) => loaded.TryGetValue(id, out var s) ? s : loaded[id] = new(id);

    const int Size = 224, Kinds = 11;
    enum Set { Sit, Walk, Stand, SwatL, SwatR, SwatB, Roll, Dizzy, Sleep, Blink, StandBlink } // 檔案裡的順序
    readonly Stream file;
    readonly int[] first, count, dirs, offset;
    readonly D.Bitmap image = new(Size, Size, PixelFormat.Format32bppPArgb);
    readonly byte[] row = new byte[5 * Size];
    int current = -1; bool edged;

    Sprites(string id)
    {
        file = typeof(Sprites).Assembly.GetManifestResourceStream(id + ".sprites") ?? throw new FileNotFoundException(id);
        using var r = new BinaryReader(file, System.Text.Encoding.UTF8, true);
        int n = r.ReadInt32(); first = new int[Kinds]; count = new int[Kinds]; dirs = new int[Kinds];
        for (int i = 0; i < Kinds; i++) { first[i] = r.ReadInt32(); count[i] = r.ReadInt32(); dirs[i] = r.ReadInt32(); }
        offset = new int[n + 1];
        for (int i = 0; i < offset.Length; i++) offset[i] = r.ReadInt32();
    }

    /// 這個姿勢該用哪一格
    public int Frame(Pose s)
    {
        bool slap = s.Act is Act.Swat or Act.Hold;
        var set = slap ? Set.SwatL + s.Paw : s.Act switch { Act.Walk => Set.Walk, Act.Stand => Set.Stand, Act.Roll => Set.Roll, Act.Dizzy => Set.Dizzy, Act.Sleep => Set.Sleep, _ => Set.Sit };
        int act = (int)set, n = count[act];
        double turn = Math.Max(0, Math.Min(1, s.Turn / Math.PI));
        double cycle = s.Act switch { Act.Walk => s.Phase / (2 * Math.PI), Act.Roll => s.Angle / 360, Act.Dizzy => s.T * 1.3, _ => 0 };
        int i = (int)Math.Floor((cycle - Math.Floor(cycle)) * n) % n; // 循環動作
        if (slap) i = PetArt.Stage(s);
        if (s.Act is Act.Sit or Act.Stand)
        {
            i = Swing(Math.Sin(s.T * 1.8), n);
            if (i == n / 2 && Math.Round(s.T * 1.8 / Math.PI) % 3 == 0) { act = (int)(s.Act == Act.Sit ? Set.Blink : Set.StandBlink); i = 0; } // 尾巴擺到中間時偶爾眨眼
        }
        return first[act] + (int)Math.Round(turn * (dirs[act] - 1)) * count[act] + i;
    }
    static int Swing(double sin, int n) => (int)Math.Round((sin + 1) / 2 * (n - 1));

    public void Draw(D.Graphics g, Pose pose, bool outline)
    {
        int f = Frame(pose);
        if (f != current || outline != edged) { Load(f, outline); current = f; edged = outline; }
        var old = g.InterpolationMode; g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        using var t = g.Transform; float k = t.Elements[0];
        g.DrawImage(image, new D.RectangleF(k < 0 ? -1 / k : 0, 0, 200, 200)); // GDI+ 左右翻轉時會偏一個像素，補回來
        g.InterpolationMode = old;
    }

    /// 解開一格，並把白色外框墊在底下
    void Load(int f, bool outline)
    {
        file.Position = offset[f];
        int I16() => (short)(file.ReadByte() | file.ReadByte() << 8);
        int x0 = I16(), y0 = I16(), w = I16(), h = I16();
        using var z = new DeflateStream(file, CompressionMode.Decompress, true);
        var d = image.LockBits(new D.Rectangle(0, 0, Size, Size), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        for (int y = 0; y < Size; y++)
        {
            var p = (uint*)((byte*)d.Scan0 + y * d.Stride);
            for (int x = 0; x < Size; x++) p[x] = 0;
            if (y < y0 || y >= y0 + h) continue;
            for (int got = 0, n; got < 5 * w; got += n) if ((n = z.Read(row, got, 5 * w - got)) == 0) throw new EndOfStreamException();
            byte b = 0, g = 0, r = 0, a = 0, m = 0;
            for (int x = 0; x < w; x++)
            {
                b += row[x]; g += row[w + x]; r += row[2 * w + x]; a += row[3 * w + x]; m += row[4 * w + x];
                uint e = outline ? (uint)(m * (255 - a) / 255) : 0;
                p[x0 + x] = (a + e) << 24 | (r + e) << 16 | (g + e) << 8 | (b + e);
            }
        }
        image.UnlockBits(d);
    }
}
