using System.IO.Compression;
namespace PawPointer;

/// 用 3D 模型預先拍好的動作圖。圖留在程式檔裡，需要哪一格才解開哪一格，只保留目前這格，所以幾乎不佔記憶體。
/// 檔案由 Wolf3D/sprites.sh 產生；每格 200x200 畫布，面向左邊。
public sealed unsafe class Sprites : IDisposable
{
    public readonly Animal Animal;
    public const int Size = 224, Pad = 8, Side = Size + 2 * Pad; // 四周留白，取樣時不必逐點檢查邊界
    const int Kinds = 17;
    public readonly uint[] Pixels = new uint[Side * Side]; public int X, Y, W, H; // 目前這格與它的範圍
    enum Set { Sit, Walk, Stand, SwatL, SwatR, SwatB, Roll, Dizzy, Sleep, Blink, StandBlink, SitDown, LieDown, Jog1, Jog2, Run, Curl } // 檔案裡的順序
    readonly Stream file; readonly long start; // 圖在程式檔裡的位置
    readonly int[] first, count, dirs, offset;
    readonly byte[] row = new byte[5 * Size], head = new byte[8];
    int current = -1; bool edged;

    public void Dispose() => file.Dispose();
    public Sprites(Animal animal)
    {
        Animal = animal; string id = animal.Id;
        var all = typeof(Sprites).Assembly.GetManifestResourceStream(id + ".sprites") ?? throw new FileNotFoundException(id);
        file = FromDisk(all, out start) ?? all;
        file.Position = start;
        using var r = new BinaryReader(file, System.Text.Encoding.UTF8, true);
        int n = r.ReadInt32(); first = new int[Kinds]; count = new int[Kinds]; dirs = new int[Kinds];
        for (int i = 0; i < Kinds; i++) { first[i] = r.ReadInt32(); count[i] = r.ReadInt32(); dirs[i] = r.ReadInt32(); }
        offset = new int[n + 1];
        for (int i = 0; i < offset.Length; i++) offset[i] = r.ReadInt32();
    }

    /// 內嵌的圖會隨程式載入記憶體，用過的部分會一直佔著；改成直接讀程式檔，幾十 MB 的圖就不佔記憶體
    static Stream? FromDisk(Stream all, out long at)
    {
        at = 0;
        if (all is not UnmanagedMemoryStream u) return null;
        byte* p = u.PositionPointer, m = (byte*)Native.GetModuleHandle(null), pe = m + *(int*)(m + 0x3C), sec = pe + 24 + *(ushort*)(pe + 20);
        long rva = p - m;
        for (int i = 0; i < *(ushort*)(pe + 6); i++, sec += 40)
        {
            uint size = *(uint*)(sec + 16), va = *(uint*)(sec + 12);
            if (rva < va || rva + all.Length > (long)va + size) continue;
            at = rva - va + *(uint*)(sec + 20);
            var f = new FileStream(typeof(Sprites).Assembly.Location, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            f.Position = at; // 核對開頭，不符就退回原本的讀法
            for (int k = 0; k < 64; k++) if (f.ReadByte() != p[k]) { f.Dispose(); at = 0; return null; }
            return f;
        }
        return null;
    }
    public bool OnDisk => file is FileStream;

    /// 拍地的影格：抬手 0-1、舉高 2-3、拍下 4-5、壓在地上 6、收回 7-9
    static readonly double[] beats = [.02, .04, .06, .1, .115, Brain.Contact, .22, .28, .34];
    public static int SlapFrame(Pose s)
    {
        if (s.Act == Act.Hold) return 6;
        int i = 0; while (i < beats.Length && s.Amount * Brain.SlapTime >= beats[i] - 1e-6) i++;
        return i;
    }

    /// 這個姿勢該用哪一格
    public int Frame(Pose s)
    {
        bool slap = s.Act is Act.Swat or Act.Hold;
        var set = slap ? Set.SwatL + s.Paw : s.Act switch { Act.Walk => s.Run < .17 ? Set.Walk : s.Run < .5 ? Set.Jog1 : s.Run < .84 ? Set.Jog2 : Set.Run, Act.Stand => Set.Stand, Act.Roll => Set.Roll, Act.Dizzy => Set.Dizzy, Act.Sleep => Set.Sleep, _ => Set.Sit };
        int act = (int)set, n = count[act];
        double turn = Math.Max(0, Math.Min(1, s.Turn / Math.PI));
        double cycle = s.Act switch { Act.Walk => s.Phase / (2 * Math.PI), Act.Roll => s.Angle / 360, Act.Dizzy => s.T * 1.3, _ => 0 };
        int i = (int)Math.Floor((cycle - Math.Floor(cycle)) * n) % n; // 循環動作
        if (slap) i = SlapFrame(s);
        if (s.Act == Act.Roll && s.Curl >= 0) { act = (int)Set.Curl; i = Math.Min(count[act] - 1, (int)(s.Curl * count[act])); }
        else if (s.Lie >= 0 && (s.Act is Act.Stand or Act.Walk or Act.Sleep)) { act = (int)Set.LieDown; i = Math.Min(count[act] - 1, (int)(s.Lie * count[act])); }
        else if (s.Low >= 0 && (s.Act is Act.Sit or Act.Stand or Act.Walk)) { act = (int)Set.SitDown; i = Math.Min(count[act] - 1, (int)(s.Low * count[act])); }
        else if (s.Act is Act.Sit or Act.Stand)
        {
            i = Swing(Math.Sin(s.T * 1.8), n);
            if (i == n / 2 && Math.Round(s.T * 1.8 / Math.PI) % 3 == 2) { act = (int)(s.Act == Act.Sit ? Set.Blink : Set.StandBlink); i = 0; } // 尾巴擺到中間時偶爾眨眼
        }
        return first[act] + (int)Math.Round(turn * (dirs[act] - 1)) * count[act] + i;
    }
    static int Swing(double sin, int n) => (int)Math.Round((sin + 1) / 2 * (n - 1));

    /// 備妥這個姿勢的圖；和上次同一格就不必再解
    public void Prepare(Pose pose, bool outline)
    {
        int f = Frame(pose);
        if (f != current || outline != edged) { Load(f, outline); current = f; edged = outline; }
    }

    /// 解開一格，並把白色外框墊在底下
    void Load(int f, bool outline)
    {
        for (int y = Y; y < Y + H; y++) Array.Clear(Pixels, (y + Pad) * Side + X + Pad, W);
        file.Position = start + offset[f];
        for (int got = 0; got < 8; ) got += file.Read(head, got, 8 - got);
        X = head[0]; Y = head[2]; W = head[4]; H = head[6]; // 都小於 256
        using var z = new DeflateStream(file, CompressionMode.Decompress, true);
        int w = W;
        fixed (uint* all = Pixels) fixed (byte* s = row)
            for (int y = 0; y < H; y++)
            {
                for (int got = 0, n; got < 5 * w; got += n) if ((n = z.Read(row, got, 5 * w - got)) == 0) throw new EndOfStreamException();
                uint* p = all + (y + Y + Pad) * Side + X + Pad; uint b = 0, g = 0, r = 0, a = 0, m = 0;
                for (int x = 0; x < w; x++)
                {
                    b = b + s[x] & 255; g = g + s[w + x] & 255; r = r + s[2 * w + x] & 255; a = a + s[3 * w + x] & 255; m = m + s[4 * w + x] & 255;
                    uint e = outline && a < 255 ? m * (255 - a) / 255 : 0;
                    p[x] = ((a << 24 | r << 16 | g << 8 | b) + e * 0x01010101);
                }
            }
    }
}
