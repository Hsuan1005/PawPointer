namespace PawPointer.Gfx;

/// 直接寫入像素的小畫布。常駐程式只靠它畫圖，不載入 GDI+ 或 WPF，又快又省記憶體。
/// 座標一律以 200x200 為準；顏色為 0xRRGGBB，像素為已乘透明度的 BGRA。
public sealed unsafe class Renderer
{
    uint* dst; int n; double k;
    public Sprites Art { get; private set; }
    public Renderer(Animal animal) => Art = new(animal);
    /// 換一種動物；只留著目前這種，記憶體不會隨動物數量增加
    public void Use(Animal animal) { if (animal == Art.Animal) return; var old = Art; Art = new(animal); old.Dispose(); }

    public void Draw(uint* pixels, int size, Pose pose, bool outline, bool right = false, bool shadow = true)
    {
        dst = pixels; n = size; k = size / 200.0;
        for (int i = 0; i < n * n; i++) dst[i] = 0;
        PetArt.Draw(this, pose, outline, right, shadow);
    }

    // 疊上一個純色像素，a 為 0..255
    void Blend(int x, int y, uint rgb, double a)
    {
        uint al = (uint)(a + .5); if (al == 0) return;
        uint lo = (rgb & 0xFF00FF) * al + 0x800080, g = (rgb >> 8 & 0xFF) * al + 0x80;
        uint s = al << 24 | (lo + (lo >> 8 & 0xFF00FF)) >> 8 & 0xFF00FF | (g + (g >> 8)) >> 8 << 8;
        Over(dst + y * n + x, s);
    }
    static void Over(uint* d, uint s)
    {
        uint q = 255 - (s >> 24), v = *d;
        if (q == 0 || v == 0) { *d = s; return; }
        uint lo = (v & 0xFF00FF) * q + 0x800080, hi = (v >> 8 & 0xFF00FF) * q + 0x800080;
        *d = s + ((lo + (lo >> 8 & 0xFF00FF)) >> 8 & 0xFF00FF | (hi + (hi >> 8 & 0xFF00FF)) & 0xFF00FF00);
    }
    int Low(double v) => Math.Max(0, (int)Math.Floor(v * k)); int High(double v) => Math.Min(n - 1, (int)Math.Ceiling(v * k));

    /// 地上的影子：中間深、邊緣淡
    public void Ground(double cx, double cy, double rx, double ry, uint rgb, double alpha)
    {
        for (int y = Low(cy - ry); y <= High(cy + ry); y++)
            for (int x = Low(cx - rx); x <= High(cx + rx); x++)
            {
                double dx = ((x + .5) / k - cx) / rx, dy = ((y + .5) / k - cy) / ry, d = dx * dx + dy * dy;
                if (d < 1) Blend(x, y, rgb, alpha * (1 - Math.Sqrt(d)));
            }
    }

    /// 圓頭線條；p 為 x,y 交錯的頂點。fill 時填滿封閉的多邊形
    public void Lines(double* p, int count, double width, uint rgb, double alpha, bool closed = false, bool fill = false)
    {
        double l = 1e9, t = 1e9, r = -1e9, b = -1e9, half = fill ? 0 : width / 2;
        for (int i = 0; i < count; i++) { l = Math.Min(l, p[2 * i]); r = Math.Max(r, p[2 * i]); t = Math.Min(t, p[2 * i + 1]); b = Math.Max(b, p[2 * i + 1]); }
        double pad = half + 1 / k;
        for (int y = Low(t - pad); y <= High(b + pad); y++)
            for (int x = Low(l - pad); x <= High(r + pad); x++)
            {
                double px = (x + .5) / k, py = (y + .5) / k, near = 1e18; bool inside = false;
                for (int i = closed ? 0 : 1, j = closed ? count - 1 : 0; i < count; j = i++)
                {
                    double ax = p[2 * j], ay = p[2 * j + 1], ex = p[2 * i] - ax, ey = p[2 * i + 1] - ay, qx = px - ax, qy = py - ay;
                    double h = Math.Max(0, Math.Min(1, (qx * ex + qy * ey) / (ex * ex + ey * ey))), dx = qx - ex * h, dy = qy - ey * h;
                    near = Math.Min(near, dx * dx + dy * dy);
                    if (ay > py != ay + ey > py && qx < ex * qy / ey) inside = !inside;
                }
                double d = Math.Sqrt(near); if (fill && inside) d = -d;
                double cover = (half - d) * k + .5;
                if (cover > 0) Blend(x, y, rgb, alpha * Math.Min(1, cover));
            }
    }

    /// 畫出動作圖：先繞 (ax,ay) 旋轉與上下縮放，再視需要左右翻轉
    public void Sprite(Sprites art, Pose pose, bool outline, bool flip, double deg, double sy, double ax, double ay)
    {
        art.Prepare(pose, outline);
        double c = Math.Cos(deg * Math.PI / 180), s = Math.Sin(deg * Math.PI / 180), q = Sprites.Size / 200.0;
        // 圖在畫布上的範圍
        double l = 1e9, t = 1e9, r = -1e9, b = -1e9;
        for (int i = 0; i < 4; i++)
        {
            double x = (art.X + (i & 1) * art.W) / q - ax, y = ((art.Y + (i >> 1) * art.H) / q - ay) * sy, u = ax + x * c - y * s, v = ay + x * s + y * c;
            if (flip) u = 200 - u;
            l = Math.Min(l, u); r = Math.Max(r, u); t = Math.Min(t, v); b = Math.Max(b, v);
        }
        int x0 = Math.Max(0, Low(l) - 1), x1 = Math.Min(n - 1, High(r)), y0 = Math.Max(0, Low(t) - 1), y1 = Math.Min(n - 1, High(b));
        // 反推每個像素在原圖的位置(16.16 定點數)；縮小時每個像素取 2x2 個點平均
        double f = flip ? -1 : 1, one = 65536 * q / k; bool two = one > 65536 * 1.25;
        int ux = (int)(one * c * f), vx = (int)(-one * s * f / sy), uy = (int)(one * s), vy = (int)(one * c / sy);
        fixed (uint* src = art.Pixels)
            for (int y = y0; y <= y1; y++)
            {
                double px = (x0 + .5) / k, py = (y + .5) / k - ay; px = (flip ? 200 - px : px) - ax;
                int u = (int)(((ax + px * c + py * s) * q - .5 + Sprites.Pad) * 65536), v = (int)(((ay + (py * c - px * s) / sy) * q - .5 + Sprites.Pad) * 65536);
                uint* d = dst + y * n + x0;
                for (int x = x0; x <= x1; x++, d++, u += ux, v += vx)
                {
                    uint o;
                    if (two)
                    {
                        uint lo = 0x00020002, hi = 0x00020002;
                        int du = (ux + uy) >> 2, dv = (vx + vy) >> 2, eu = (ux - uy) >> 2, ev = (vx - vy) >> 2;
                        Tap(src, u - du, v - dv, ref lo, ref hi); Tap(src, u + eu, v + ev, ref lo, ref hi); Tap(src, u - eu, v - ev, ref lo, ref hi); Tap(src, u + du, v + dv, ref lo, ref hi);
                        o = lo >> 2 & 0xFF00FF | (hi >> 2 & 0xFF00FF) << 8;
                    }
                    else { uint lo = 0, hi = 0; Tap(src, u, v, ref lo, ref hi); o = lo | hi << 8; }
                    if (o != 0) Over(d, o);
                }
            }
    }

    // 雙線性取樣，把紅藍、綠與透明度分兩組累加
    static void Tap(uint* src, int u, int v, ref uint lo, ref uint hi)
    {
        const int Side = Sprites.Side;
        if ((uint)(u >> 16) >= Side - 1 || (uint)(v >> 16) >= Side - 1) return;
        uint* p = src + (v >> 16) * Side + (u >> 16);
        uint a = p[0], b = p[1], c = p[Side], d = p[Side + 1];
        if (a == b && c == d && a == c) { lo += a & 0xFF00FF; hi += a >> 8 & 0xFF00FF; return; } // 空白與同色區
        uint fx = (uint)(u >> 8 & 255), fy = (uint)(v >> 8 & 255), w3 = fx * fy >> 8, w1 = fx - w3, w2 = fy - w3, w0 = 256 - fx - fy + w3;
        lo += (((a & 0xFF00FF) * w0 + (b & 0xFF00FF) * w1 + (c & 0xFF00FF) * w2 + (d & 0xFF00FF) * w3) >> 8) & 0xFF00FF;
        hi += (((a >> 8 & 0xFF00FF) * w0 + (b >> 8 & 0xFF00FF) * w1 + (c >> 8 & 0xFF00FF) * w2 + (d >> 8 & 0xFF00FF) * w3) >> 8) & 0xFF00FF;
    }
}
