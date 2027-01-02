using System.IO.Compression;
namespace PawPointer;

/// 在 Windows 上檢查動作與畫面：用假的鼠標走一遍，再把經過畫成一張圖。碰不到的只有 Mac 的系統功能(ObjC.cs、Program.cs)
static class Check
{
    public static int Run(string file)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        string root = AppContext.BaseDirectory; while (!Directory.Exists(Path.Combine(root, "PawPointer", "animals"))) root = Path.GetDirectoryName(root.TrimEnd('/', '\\')) ?? throw new DirectoryNotFoundException("PawPointer/animals");
        Store.Root = Directory.CreateTempSubdirectory("PawPointerMac").FullName; var wolf = Animal.All[0];
        Directory.CreateDirectory(Path.Combine(Store.Root, "animals")); File.Copy(Path.Combine(root, "PawPointer", "animals", "wolf.sprites"), Store.PathOf(wolf));
        int fails = 0; void Test(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) fails++; }

        const int Cell = 180; var shots = new List<(uint[] Px, int Dx, int Dy)>();
        var pet = new Pet(wolf, 3); double t = 0, mx = 700, my = 450; var seen = new HashSet<Act>(); bool inside = true, whole = true;
        void Go(double seconds, Func<double, (double, double)>? move = null, int every = 0)
        {
            double end = t + seconds; int i = 0;
            while (t < end)
            {
                if (move != null) (mx, my) = move(1 - (end - t) / seconds);
                pet.Step(t, mx, my, 0, 0, 1440, 900, 2); seen.Add(pet.Brain.Act); t += pet.Wait;
                inside &= pet.X > -Pet.Size && pet.Y > -Pet.Size && pet.X < 1440 && pet.Y < 900;
                foreach (uint p in pet.Pixels) { uint a = p >> 24; if ((p & 255) > a || (p >> 8 & 255) > a || (p >> 16 & 255) > a) whole = false; }
                if (every > 0 && i++ % every == 0) shots.Add(((uint[])pet.Pixels.Clone(), (int)((mx - pet.X) * 2), (int)((my - pet.Y) * 2)));
            }
        }
        double Gap() => Math.Abs(mx - pet.X - Pet.Size / 2) + Math.Abs(my - pet.Y - Pet.Size / 2);

        Go(1, null, 20); Test("一開始站在鼠標旁邊", Gap() < Pet.Size * 1.5 && pet.Draws > 0); Test("Retina 的圖是 180 像素", pet.N == Cell);
        Go(1.2, q => (700 - 500 * q, 450 + 200 * q), 9); Go(2, null, 30); Test("會追上鼠標", Gap() < Pet.Size * 1.5); Test("有走路或跑步", seen.Contains(Act.Walk));
        foreach (int b in (int[])[0, 1, 2]) { seen.Clear(); pet.Brain.Down(mx, my, b); pet.Fast = true; Go(.1); pet.Brain.Up(b); Go(.25, null, 6); Test($"按鍵 {b} 會拍地", seen.Contains(Act.Swat)); Go(.8); }
        seen.Clear(); pet.Brain.Wheel(120); Go(1, null, 10); Test("滾輪會翻滾", seen.Contains(Act.Roll));
        foreach (var (x, y) in new[] { (0.0, 0.0), (1439.9, 0), (0, 899.9), (1439.9, 899.9) }) Go(2, q => q < .5 ? (x, y) : (x, y));
        Test("到螢幕四個角落都留在畫面內", inside);
        (mx, my) = (700, 450); Go(4); int before = pet.Draws; seen.Clear(); Go(90); Test("沒人動時會睡著", seen.Contains(Act.Sleep)); shots.Add(((uint[])pet.Pixels.Clone(), (int)((mx - pet.X) * 2), (int)((my - pet.Y) * 2)));
        Console.WriteLine($"INFO 沒人動時每秒畫 {(pet.Draws - before) / 90.0:0.0} 次");
        Go(1, q => (700 + 300 * q, 450), 10); Go(2); Test("滑鼠一動就醒來跟上", Gap() < Pet.Size * 1.5 && pet.Brain.Act != Act.Sleep);
        Test("每個像素的顏色都不超過透明度", whole);
        // 圓點是鼠標的位置
        int cols = 8, rows = (shots.Count + cols - 1) / cols; var all = new byte[rows * Cell * (cols * Cell * 3 + 1)];
        for (int y = 0; y < rows * Cell; y++) for (int x = 0; x < cols * Cell; x++)
        {
            int i = y / Cell * cols + x / Cell, u = x % Cell, v = y % Cell, o = y * (cols * Cell * 3 + 1) + 1 + 3 * x; uint p = i < shots.Count ? shots[i].Px[v * Cell + u] : 0; uint q = 255 - (p >> 24);
            bool dot = i < shots.Count && Math.Pow(u - shots[i].Dx, 2) + Math.Pow(v - shots[i].Dy, 2) < 20;
            for (int c = 0; c < 3; c++) all[o + c] = dot ? (byte)(c == 0 ? 230 : 40) : (byte)((p >> 16 - 8 * c & 255) + 0xC8 * q / 255);
        }
        Png(file, cols * Cell, rows * Cell, all);
        Console.WriteLine(fails == 0 ? "全部通過" : $"{fails} 項沒過"); try { Directory.Delete(Store.Root, true); } catch (IOException) { }
        return fails;
    }

    static void Png(string file, int w, int h, byte[] rows)
    {
        using var f = File.Create(file); f.Write([0x89, 0x50, 0x4E, 0x47, 13, 10, 26, 10]);
        static byte[] Big(uint v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];
        void Part(string name, byte[] data)
        {
            byte[] all = [.. System.Text.Encoding.ASCII.GetBytes(name), .. data]; uint c = ~0u; foreach (byte b in all) { c ^= b; for (int i = 0; i < 8; i++) c = (c & 1) != 0 ? c >> 1 ^ 0xEDB88320 : c >> 1; }
            f.Write(Big((uint)data.Length)); f.Write(all); f.Write(Big(~c));
        }
        var m = new MemoryStream(); using (var z = new ZLibStream(m, CompressionLevel.Fastest, true)) z.Write(rows);
        Part("IHDR", [.. Big((uint)w), .. Big((uint)h), 8, 2, 0, 0, 0]); Part("IDAT", m.ToArray()); Part("IEND", []);
    }
}
