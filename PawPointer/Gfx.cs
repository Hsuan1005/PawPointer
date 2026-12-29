using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using D = System.Drawing;
namespace PawPointer.Gfx;

// 薄薄一層 GDI+ 包裝。常駐程式只靠它畫圖，不必載入 WPF。

public readonly record struct Color(byte A, byte R, byte G, byte B)
{
    public static Color FromRgb(byte r, byte g, byte b) => new(255, r, g, b);
    public static Color FromArgb(byte a, byte r, byte g, byte b) => new(a, r, g, b);
    public static Color Hex(string s) { int v = Convert.ToInt32(s.Substring(1), 16); return new(255, (byte)(v >> 16), (byte)(v >> 8), (byte)v); }
    public D.Color Gdi => D.Color.FromArgb(A, R, G, B);
}
public readonly record struct Point(double X, double Y);
public readonly record struct Rect(double X, double Y, double W, double H);
public readonly record struct Pen(Color Color, double Width);

/// 與 WPF 相同的慣例：A * B 代表先套用 A 再套用 B
public readonly record struct Matrix(double A, double B, double C, double D, double E, double F)
{
    public static readonly Matrix Identity = new(1, 0, 0, 1, 0, 0);
    public static Matrix operator *(Matrix m, Matrix n) => new(
        m.A * n.A + m.B * n.C, m.A * n.B + m.B * n.D, m.C * n.A + m.D * n.C, m.C * n.B + m.D * n.D,
        m.E * n.A + m.F * n.C + n.E, m.E * n.B + m.F * n.D + n.F);
    public static Matrix Move(double x, double y) => new(1, 0, 0, 1, x, y);
    public static Matrix Rotate(double deg, double x, double y)
    {
        double r = deg * Math.PI / 180, c = Math.Cos(r), s = Math.Sin(r);
        return new(c, s, -s, c, x - x * c + y * s, y - x * s - y * c);
    }
    public static Matrix Scale(double sx, double sy, double x, double y) => new(sx, 0, 0, sy, x - x * sx, y - y * sy);
}

public sealed class Geometry
{
    public readonly GraphicsPath Path = new();
    // 這一張畫面用到的路徑，畫完立刻釋放，不等記憶體回收
    static readonly List<Geometry> live = [];
    Geometry() => live.Add(this);
    public static void FreeAll() { foreach (var g in live) g.Path.Dispose(); live.Clear(); }

    public static Geometry Ellipse(double x, double y, double rx, double ry)
    {
        var g = new Geometry(); g.Path.AddEllipse((float)(x - rx), (float)(y - ry), (float)(2 * rx), (float)(2 * ry)); return g;
    }
    public static Geometry Line(double x1, double y1, double x2, double y2)
    {
        var g = new Geometry(); g.Path.AddLine((float)x1, (float)y1, (float)x2, (float)y2); return g;
    }

    /// 支援 M L C Q Z 與相對座標 l q
    public static Geometry Parse(string s)
    {
        var g = new Geometry(); int i = 0; char cmd = 'M'; float x = 0, y = 0;
        bool More() { while (i < s.Length && (s[i] == ' ' || s[i] == ',')) i++; return i < s.Length; }
        float Num()
        {
            More(); int a = i;
            if (s[i] == '-') i++;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' || s[i] == 'E' || (s[i] == '-' && s[i - 1] == 'E'))) i++;
            return float.Parse(s.Substring(a, i - a), NumberStyles.Float, CultureInfo.InvariantCulture);
        }
        while (More())
        {
            if (char.IsLetter(s[i])) cmd = s[i++];
            float ox = char.IsLower(cmd) ? x : 0, oy = char.IsLower(cmd) ? y : 0;
            switch (cmd)
            {
                case 'Z': g.Path.CloseFigure(); break;
                case 'M': g.Path.StartFigure(); x = Num(); y = Num(); cmd = 'L'; break;
                case 'L': case 'l': { float a = ox + Num(), b = oy + Num(); g.Path.AddLine(x, y, a, b); x = a; y = b; break; }
                case 'Q': case 'q':
                {
                    float a = ox + Num(), b = oy + Num(), c = ox + Num(), d = oy + Num();
                    g.Path.AddBezier(x, y, x + (a - x) * 2 / 3, y + (b - y) * 2 / 3, c + (a - c) * 2 / 3, d + (b - d) * 2 / 3, c, d); x = c; y = d; break;
                }
                case 'C': { float a = Num(), b = Num(), c = Num(), d = Num(), e = Num(), f = Num(); g.Path.AddBezier(x, y, a, b, c, d, e, f); x = e; y = f; break; }
                default: throw new FormatException(s);
            }
        }
        return g;
    }
}

public sealed class DrawingContext(D.Graphics g)
{
    readonly Stack<Matrix> stack = new();
    Matrix m = Matrix.Identity;
    static readonly ColorBlend shade = new()
    {
        Colors = [D.Color.FromArgb(46, 255, 255, 255), D.Color.FromArgb(0, 148, 138, 153), D.Color.FromArgb(38, 40, 20, 50)],
        Positions = [0, .45f, 1],
    };

    void Use(Matrix n) { m = n; using var t = new D.Drawing2D.Matrix((float)n.A, (float)n.B, (float)n.C, (float)n.D, (float)n.E, (float)n.F); g.Transform = t; }
    public void Push(Matrix t) { stack.Push(m); Use(t * m); }
    public void Pop() => Use(stack.Pop());
    public void Clip(Geometry p) => g.SetClip(p.Path);
    public void Sprite(Sprites s, Pose pose, bool outline) => s.Draw(g, pose, outline);
    public void Unclip() => g.ResetClip();

    public void Fill(Color c, Geometry p) { using var b = new D.SolidBrush(c.Gdi); g.FillPath(b, p.Path); }
    public void Stroke(Pen pen, Geometry p)
    {
        using var q = new D.Pen(pen.Color.Gdi, (float)pen.Width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawPath(q, p.Path);
    }
    public void Ellipse(Color c, Point p, double rx, double ry) { using var b = new D.SolidBrush(c.Gdi); g.FillEllipse(b, (float)(p.X - rx), (float)(p.Y - ry), (float)(2 * rx), (float)(2 * ry)); }
    public void Box(Color c, Rect r) { using var b = new D.SolidBrush(c.Gdi); g.FillRectangle(b, (float)r.X, (float)r.Y, (float)r.W, (float)r.H); }

    /// 上亮下暗的立體感
    public void Shade(Geometry p)
    {
        var r = p.Path.GetBounds(); r.Inflate(1, 1);
        using var b = new LinearGradientBrush(r, D.Color.White, D.Color.White, 90f) { InterpolationColors = shade };
        g.FillPath(b, p.Path);
    }
    public void Ground(double x, double y, double rx, double ry)
    {
        using var p = new GraphicsPath(); p.AddEllipse((float)(x - rx), (float)(y - ry), (float)(2 * rx), (float)(2 * ry));
        using var b = new PathGradientBrush(p) { CenterColor = D.Color.FromArgb(70, 30, 25, 45), SurroundColors = [D.Color.FromArgb(0, 30, 25, 45)] };
        g.FillPath(b, p);
    }
}

/// 以兩倍大小繪製再縮小，讓剪裁邊緣也平滑
public sealed unsafe class Renderer : IDisposable
{
    D.Bitmap? big; D.Graphics? g;

    public void Draw(uint* dst, int n, Pet pet, Pose pose, bool outline, bool right = false, bool shadow = true)
    {
        if (big == null || big.Width != 2 * n)
        {
            Dispose();
            big = new D.Bitmap(2 * n, 2 * n, PixelFormat.Format32bppPArgb);
            g = D.Graphics.FromImage(big);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half;
        }
        g!.Clear(D.Color.Transparent);
        var dc = new DrawingContext(g);
        double k = n / 100.0;
        dc.Push(new Matrix(k, 0, 0, k, 0, 0));
        PetArt.Draw(dc, pet, pose, outline, right, shadow);
        dc.Pop();
        Geometry.FreeAll();

        var d = big.LockBits(new D.Rectangle(0, 0, 2 * n, 2 * n), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        for (int y = 0; y < n; y++)
        {
            uint* a = (uint*)((byte*)d.Scan0 + 2 * y * d.Stride), b = (uint*)((byte*)a + d.Stride);
            for (int x = 0; x < n; x++, a += 2, b += 2)
            {
                const uint k2 = 0x00FF00FF;
                uint lo = (a[0] & k2) + (a[1] & k2) + (b[0] & k2) + (b[1] & k2) + 0x00020002;
                uint hi = (a[0] >> 8 & k2) + (a[1] >> 8 & k2) + (b[0] >> 8 & k2) + (b[1] >> 8 & k2) + 0x00020002;
                *dst++ = lo >> 2 & k2 | (hi >> 2 & k2) << 8;
            }
        }
        big.UnlockBits(d);
    }
    public void Dispose() { g?.Dispose(); big?.Dispose(); g = null; big = null; }
}
