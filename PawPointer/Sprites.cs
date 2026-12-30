using System.IO.Compression;
namespace PawPointer;

/// 用 3D 模型預先拍好的動作圖。圖留在程式檔裡，需要哪一格才解開哪一格，只保留目前這格，所以幾乎不佔記憶體。
/// 檔案由 Wolf3D/sprites.sh 產生；每格 200x200 畫布，面向左邊。
public sealed unsafe class Sprites : IDisposable
{
    public readonly Animal Animal;
    public const int Size = 224, Pad = 8, Side = Size + 2 * Pad; // 四周留白，取樣時不必逐點檢查邊界
    const int Kinds = 32;
    public readonly uint[] Pixels = new uint[Side * Side]; public int X, Y, W, H; // 目前這格與它的範圍
    enum Set { Sit, Walk, Stand, SwatL, SwatR, SwatB, Roll, Dizzy, Sleep, Blink, StandBlink, SitDown, LieDown, Jog1, Jog2, Run, RollIn, LiftStand, LiftSit, Carry, ChaseIn, Chase, RollOut, CarryDizzy, LiftSitDizzy, SitDownShut, HeadShake, Sneeze, DigIn, Dig, BiteIn, Bite } // 檔案裡的順序
    const double Wag = Brain.Wag;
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
        if (s.Act == Act.Chase)
        {
            if (!Chases) s = s with { Act = Act.Stand };
            else
            {
                double lap = s.Yaw / (2 * Math.PI); lap -= Math.Floor(lap); int c = (int)Set.ChaseIn, m = count[(int)Set.Chase], step = (int)(s.Bend * (count[c] + 1)); // 0 = 還幾乎站直，最後一級 = 完全彎身
                return s.Bend >= 1 ? first[(int)Set.Chase] + (int)Math.Round(lap * m) % m : first[c] + (int)Math.Round(lap * dirs[c]) % dirs[c] * count[c] + Math.Min(count[c] - 1, step);
            }
        }
        if (s.Act is Act.Sneeze or Act.Dig or Act.Bite)
        {
            if (!Tricks) s = s with { Act = Act.Stand };
            else
            {
                var part = s.Act == Act.Sneeze ? Set.Sneeze : s.Act == Act.Dig ? s.Bend < 1 ? Set.DigIn : Set.Dig : s.Bend < 1 ? Set.BiteIn : Set.Bite; int k = (int)part, m = count[k]; double lap = s.Phase / (2 * Math.PI);
                int at = part is Set.Dig or Set.Bite ? (int)Math.Floor((lap - Math.Floor(lap)) * m + 1e-6) % m : Math.Min(m - 1, (int)((s.Act == Act.Sneeze ? s.Amount : s.Bend) * m));
                return first[k] + Math.Min(dirs[k] - 1, (int)Math.Round(Math.Abs(s.Turn) / Math.PI * 12)) * m + at; // 咬的圖沒有背對的方向，但每個方向一樣是 15 度
            }
        }
        bool slap = s.Act is Act.Swat or Act.Hold;
        var set = slap ? Set.SwatL + s.Paw : s.Act switch { Act.Walk => s.Run < .17 ? Set.Walk : s.Run < .5 ? Set.Jog1 : s.Run < .84 ? Set.Jog2 : Set.Run, Act.Stand => Set.Stand, Act.Roll => Set.Roll, Act.Dizzy => Set.Dizzy, Act.Sleep => Set.Sleep, Act.Carry => s.Woozy ? Set.CarryDizzy : Set.Carry, _ => Set.Sit };
        int act = (int)set, n = count[act];
        if (s.Act == Act.Carry && s.Lift < 1) { act = (int)(s.Woozy ? Set.LiftSitDizzy : s.FromSit ? Set.LiftSit : Set.LiftStand); }
        double turn = Math.Max(0, Math.Min(1, s.Turn / Math.PI));
        double cycle = s.Act switch { Act.Walk => s.Phase / (2 * Math.PI), Act.Roll => s.Angle / 360, Act.Dizzy => s.T * 1.3, Act.Carry => s.Phase / (2 * Math.PI), _ => 0 };
        int i = (int)Math.Floor((cycle - Math.Floor(cycle)) * n) % n; // 循環動作
        if (slap) i = SlapFrame(s);
        if (s.Act == Act.Carry && s.Lift < 1) i = Math.Min(count[act] - 1, (int)(s.Lift * count[act]));
        if (s.Act == Act.Roll && s.Curl >= 0) { act = (int)(s.Angle < 0 ? Set.RollOut : Set.RollIn); i = Math.Min(count[act] - 1, (int)(s.Curl * count[act])); }
        else if (s.Lie >= 0 && (s.Act is Act.Stand or Act.Walk or Act.Sleep)) { act = (int)Set.LieDown; i = Math.Min(count[act] - 1, (int)(s.Lie * count[act])); }
        else if (s.Low >= 0 && (s.Act is Act.Sit or Act.Stand or Act.Walk)) { act = (int)(s.Shut ? Set.SitDownShut : Set.SitDown); double low = s.Shut ? s.Low : s.Low + (s.Low * s.Low * (3 - 2 * s.Low) - s.Low) * .5; /* 緩起緩停 */ i = Math.Min(count[act] - 1, (int)(low * count[act])); }
        else if (s.Shut && s.Act == Act.Sit && s.Toss != 0) { act = (int)Set.HeadShake; i = Swing(s.Toss, count[act]); }
        else if (s.Shut && (s.Act is Act.Sit or Act.Stand)) { act = (int)(s.Act == Act.Sit ? Set.Blink : Set.StandBlink); i = count[act] / 2; }
        else if (s.Act is Act.Sit or Act.Stand)
        {
            i = Swing(Math.Sin(s.T * Wag), n);
            int shut = (int)(s.Act == Act.Sit ? Set.Blink : Set.StandBlink), off = i - n / 2, half = count[shut] / 2;
            if (Math.Abs(off) <= half && Math.Round(s.T * Wag / Math.PI) % 3 == 2) { act = shut; i = off + half; } // 尾巴經過中間時偶爾眨眼
        }
        return first[act] + (int)Math.Round(turn * (dirs[act] - 1)) * count[act] + i;
    }
    /// 有沒有打噴嚏、刨地、咬鼠標的圖
    public bool Tricks => count[(int)Set.Bite] > 0;
    /// 有沒有追尾巴的圖
    public bool Chases => count[(int)Set.Chase] > 0;
    static int Swing(double sin, int n) => (int)Math.Round((sin + 1) / 2 * (n - 1));

    /// 站著或坐著搖尾巴時，再過幾秒才輪到下一張圖；中間不必醒來
    public double Next(Pose s)
    {
        double a = s.T * Wag, sin = Math.Sin(a), m = (count[(int)Set.Sit] - 1) / 2.0; bool up = Math.Cos(a) > 0;
        double edge = (Math.Round((sin + 1) * m) + (up ? .5 : -.5)) / m - 1; // 換圖的分界
        double turn = Math.Asin(Math.Max(-1, Math.Min(1, edge))) - Math.Asin(sin); // 擺到底之前都不會換時，算到擺到底為止
        return Math.Abs(turn) / Wag;
    }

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
