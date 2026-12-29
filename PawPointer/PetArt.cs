using PawPointer.Gfx;
namespace PawPointer;

public enum Act { Stand, Walk, Swat, Hold, Roll, Dizzy, Sit, Sleep }

/// T: 時間(秒)；Phase: 走路步伐；Amount: 拍地進度 0..1；Angle: 翻滾角度；Turn: 面向，0 朝向觀眾、π 背對
/// Paw: 0 左掌、1 右掌、2 雙掌；Hit: 拍到地面後的進度(0 = 沒有)；DotX,DotY: 鼠標在畫布上的位置
public record struct Pose(Act Act, double T, double Phase = 0, double Amount = 0, double Angle = 0, double Turn = .86, int Paw = 0, double Hit = 0, double DotX = 0, double DotY = 0);

/// 站姿：Floor 是地面在圖案中心下方多少，Reach 是前掌碰得到的距離，都以動物邊長為 1
public record struct Stance(double Floor, double Reach) { public static readonly Stance Default = new(.265, .21); }

/// 全部以向量繪製，畫布 200x200，預設面向左邊，地面在 y=170。
public static class PetArt
{
    sealed record Part(Geometry G, Color Fill, double Line, Matrix M, Action<DrawingContext>? Detail);

    static bool back; static int headFrom, headTo; // 目前是否畫背面；頭部在零件清單中的範圍

    static readonly Color Ink = Color.FromRgb(0x24, 0x22, 0x2B);
    static readonly Color White = Color.FromRgb(255, 255, 255), Pink = Color.FromRgb(0xF0, 0x9A, 0xA0);

    static Geometry E(double x, double y, double rx, double ry) => Geometry.Ellipse(x, y, rx, ry);
    static Geometry P(string d) => Geometry.Parse(d);
    static Geometry L(double x1, double y1, double x2, double y2) => Geometry.Line(x1, y1, x2, y2);
    static Pen Round(Color c, double w) => new(c, w);
    static Matrix Rot(double deg, double x, double y) => Matrix.Rotate(deg, x, y);
    static Matrix Move(double x, double y) => Matrix.Move(x, y);

    public static Stance StanceOf(Pet p) => p.Kind == Kind.Sprite ? Stance.Default : new(.32, .235);
    /// 拍地的階段：0 抬手、1 舉高、2 壓在地上
    public static int Stage(Pose s) => s.Act == Act.Hold ? 2 : (s.Amount * Brain.SlapTime) switch { < .035 => 0, < Brain.Contact - .02 => 1, < .29 => 2, _ => 0 };

    public static void Draw(DrawingContext dc, Pet p, Pose s, bool outline, bool faceRight = false, bool shadow = true)
    {
        if (s.Hit > 0) Impact(dc, p, s, faceRight);
        if (faceRight && s.Paw < 2) s = s with { Paw = 1 - s.Paw }; // 圖案會左右翻轉，先換手，左鍵才永遠是牠的左掌
        if (p.Kind == Kind.Sprite) { DrawSprite(dc, p, s, outline, faceRight, shadow); return; }
        var parts = new List<Part>();
        double sin = Math.Sin(s.Phase), breathe = Math.Sin(s.T * 2.2);
        double hop = s.Act == Act.Walk ? (p.Kind == Kind.Frog ? Math.Abs(sin) * 20 : Math.Abs(sin) * 4) : 0;
        var all = Matrix.Identity;
        bool turns = s.Act is Act.Walk or Act.Stand or Act.Sit or Act.Swat or Act.Hold;
        back = turns && s.Turn > 2.05; headFrom = headTo = 0;

        switch (s.Act)
        {
            case Act.Roll: Curl(parts, p, s, true); all *= Matrix.Rotate(s.Angle, 100, 132); break;
            case Act.Sleep: Curl(parts, p, s, false); all *= Matrix.Scale(1, 1 + breathe * .02, 100, 170); break;
            case Act.Walk: Walk(parts, p, s); all *= Matrix.Move(0, -hop); break;
            case Act.Stand: Walk(parts, p, s with { Phase = 0 }); all *= Matrix.Scale(1, 1 + breathe * .01, 100, 170); break;
            case Act.Swat or Act.Hold: Slap(parts, p, s); all *= Matrix.Rotate(Tilt(p, s), 138, 164); break;
            default:
                Sit(parts, p, s);
                if (s.Act == Act.Dizzy) all *= Matrix.Rotate(Math.Sin(s.T * 7) * 11, 108, 168);
                else all *= Matrix.Scale(1, 1 + breathe * .01, 100, 170);
                break;
        }

        if (turns)
        {
            Turned(parts, p, s);
            if (s.Act == Act.Walk) all = Matrix.Rotate(Math.Max(-20, Math.Min(20, (s.Turn - Math.PI / 2) * 22)) * Math.Sin(s.Turn), 105, 150) * all; // 往上走抬頭，往下走低頭
        }

        if (faceRight) dc.Push(Matrix.Scale(-1, 1, 100, 0));
        if (shadow) dc.Ground(110, 169, 60 - hop, 11 - hop * .2);
        dc.Push(all);
        if (outline)
            foreach (var q in parts)
            {
                dc.Push(q.M);
                if (q.Line <= 0) dc.Fill(White, q.G);
                dc.Stroke(Round(White, q.Line + 9), q.G);
                dc.Pop();
            }
        foreach (var q in parts)
        {
            dc.Push(q.M);
            if (q.Line > 0) { dc.Stroke(Round(q.Fill, q.Line), q.G); q.Detail?.Invoke(dc); }
            else
            {
                dc.Fill(q.Fill, q.G);
                if (q.Detail != null) { dc.Clip(q.G); q.Detail(dc); dc.Unclip(); }
                dc.Shade(q.G);
            }
            dc.Pop();
        }
        dc.Pop();
        if (s.Act == Act.Dizzy)
            for (int i = 0; i < 3; i++)
            {
                double a = s.T * 5 + i * Math.PI * 2 / 3;
                Star(dc, 88 + Math.Cos(a) * 42, 34 + Math.Sin(a) * 11);
            }
        if (faceRight) dc.Pop();
        if (s.Act == Act.Sleep) Zzz(dc, s.T, faceRight);
    }

    /// 掌拍到地面時，點的周圍冒出短線
    static void Impact(DrawingContext dc, Pet p, Pose s, bool right)
    {
        double x = s.DotX, y = s.DotY;
        if (x == 0 && y == 0) { var f = StanceOf(p); x = 100 + 200 * f.Reach * Math.Sin(s.Turn) * (right ? 1 : -1); y = 100 + 200 * (f.Floor + f.Reach * Math.Cos(s.Turn) * Brain.Flat); }
        byte fade = (byte)(255 * Math.Min(1, 2 * (1 - s.Hit)));
        double near = 15 + 7 * s.Hit, far = near + (s.Paw == 2 ? 12 : 9) * (1 - s.Hit * .5);
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < 7; i++)
            {
                double a = (i - .25) * Math.PI / 5.5, c = Math.Cos(a), q = Math.Sin(a) * .55;
                dc.Stroke(Round(pass == 0 ? Color.FromArgb(fade, 255, 255, 255) : Color.FromArgb(fade, Ink.R, Ink.G, Ink.B), pass == 0 ? 7 : 3.6), L(x + c * near, y + q * near, x + c * far, y + q * far));
            }
    }

    /// 平面動物的轉身：越接近正面或背面，身體越窄、頭越靠中間；背面時身體在頭前面、尾巴在最前面
    static void Turned(List<Part> o, Pet p, Pose s)
    {
        bool four = s.Act != Act.Sit; double side = Math.Sin(s.Turn), squeeze = four ? .62 + .38 * side : .85 + .15 * side, cx = 108;
        if (!back && s.Turn > .8) squeeze = Math.Max(squeeze, .95);
        double center = 0; for (int i = headFrom; i < headTo && center == 0; i++) center = o[i].M.E;
        double shift = (cx - center) * (1 - squeeze) * 1.6, lift = back ? (four ? -13 : p.Ear == Ear.Long ? 0 : -7) : 0;
        for (int i = 0; i < o.Count; i++)
            o[i] = o[i] with { M = o[i].M * (i >= headFrom && i < headTo ? Move(shift, lift) : Matrix.Scale(squeeze, 1, cx, 0)) };
        if (!back) return;
        var head = o.GetRange(headFrom, headTo - headFrom); o.RemoveRange(headFrom, headTo - headFrom); o.InsertRange(0, head);
        if (p.Kind == Kind.Quad && p.Tail != Tail.None) { var t = o[head.Count]; o.RemoveAt(head.Count); o.Add(t); }
    }

    static void DrawSprite(DrawingContext dc, Pet p, Pose s, bool outline, bool faceRight, bool shadow)
    {
        double breathe = Math.Sin(s.T * 2.2);
        if (faceRight) dc.Push(Matrix.Scale(-1, 1, 100, 0));
        if (shadow) dc.Ground(103, s.Act == Act.Roll ? 164 : 157, s.Act == Act.Roll ? 48 : 40 + 18 * Math.Sin(s.Act is Act.Roll or Act.Dizzy or Act.Sleep ? 1.2 : s.Turn), 15);
        dc.Push(s.Act switch
        {
            Act.Dizzy => Matrix.Rotate(Math.Sin(s.T * 7) * 5, 110, 168),
            Act.Sit or Act.Stand => Matrix.Scale(1, 1 + breathe * .008, 100, 168),
            Act.Sleep => Matrix.Scale(1, 1 + breathe * .02, 100, 168),
            _ => Matrix.Identity,
        });
        dc.Sprite(Sprites.Get(p.Id), s, outline);
        dc.Pop();
        if (s.Act == Act.Dizzy)
            for (int i = 0; i < 3; i++) { double a = s.T * 5 + i * Math.PI * 2 / 3; Star(dc, 106 + Math.Cos(a) * 44, 36 + Math.Sin(a) * 11); }
        if (faceRight) dc.Pop();
        if (s.Act == Act.Sleep) Zzz(dc, s.T, faceRight);
    }

    // ---------- 身體 ----------
    static void Walk(List<Part> o, Pet p, Pose s)
    {
        double a = Math.Sin(s.Phase) * 26;
        if (p.Kind == Kind.Frog) { FrogBody(o, p, Math.Abs(Math.Sin(s.Phase))); Head(o, p, s, 82, 112); return; }
        if (p.Kind == Kind.Bird)
        {
            BirdBody(o, p, a, Math.Sin(s.Phase * 2) * 12);
            Head(o, p, s, 90, 86 + Math.Sin(s.Phase * 2));
            return;
        }
        Color far = Mix(p.Paw, Ink, .18);
        TailPart(o, p, 146, 118, Math.Sin(s.Phase) * 10, false);
        Leg(o, far, 92, 138, -a); Leg(o, far, 138, 138, a);
        Add(o, P("M74,122 C78,98 140,94 150,120 C158,150 134,154 112,154 C90,154 70,148 74,122Z"), p.Main, d => BodyMarks(d, p, false));
        Leg(o, p.Paw, 84, 140, a); Leg(o, p.Paw, 132, 140, -a);
        Head(o, p, s, 72, 98 + Math.Sin(s.Phase * 2) * 1.5);
    }

    static void Sit(List<Part> o, Pet p, Pose s)
    {
        if (p.Kind == Kind.Frog) { FrogBody(o, p, 0); Head(o, p, s, 82, 112); return; }
        if (p.Kind == Kind.Bird) { BirdBody(o, p, 0, 0); Head(o, p, s, 90, 86); return; }
        TailPart(o, p, 138, 156, Math.Sin(s.T * 1.8) * 7, true);
        Add(o, P("M84,98 C96,88 116,92 126,108 C142,126 152,150 144,164 C138,172 92,172 84,166 C76,150 76,116 84,98Z"), p.Main, d => BodyMarks(d, p, true));
        Add(o, E(126, 163, 16, 7.5), p.Paw);
        Line(o, L(104, 132, 102, 163), p.Paw, 14); Line(o, L(88, 132, 86, 163), p.Paw, 14);
        Head(o, p, s, 90, 82);
    }

    // 拍地：舉高時前半身抬起，拍下時前半身壓低
    static double Tilt(Pet p, Pose s) => Stage(s) switch { 1 => s.Paw == 2 ? 20 : 10, 2 => p.Kind == Kind.Quad ? -7 : -5, _ => 3 };

    static void Slap(List<Part> o, Pet p, Pose s)
    {
        int stage = Stage(s); bool near = s.Paw != 1, far = s.Paw != 0; // 面向左時，靠近觀眾的是左掌
        if (p.Kind == Kind.Bird)
        {
            double up = stage switch { 0 => -8, 1 => -18, _ => 5 }, ahead = stage switch { 0 => -8, 1 => -14, _ => -24 };
            BirdBody(o, p, 0, 0, stage == 1 ? -105 : stage == 0 ? -50 : 0, near ? (ahead, up) : default, far ? (stage == 2 ? ahead - (near ? 6 : 20) : ahead, up) : default);
            Head(o, p, s, stage == 2 ? 84 : 90, stage == 2 ? 90 : 86); return;
        }
        // 手掌的終點：抬起、舉高、拍在點上
        void Arm(double x, double y, Color c, bool used, double spread)
        {
            if (!used) { Line(o, L(x, y, x, 160), c, p.Kind == Kind.Frog ? 10 : 14); return; }
            var (hx, hy) = stage switch { 0 => (x - 20, 146.0), 1 => p.Kind == Kind.Frog ? (c == p.Accent ? x - 44 : x - 74, c == p.Accent ? 128.0 : 124.0) : (x - 48 - (c == p.Paw ? 0 : 18), c == p.Paw ? 134.0 : 122.0), _ => (c == p.Paw || c == p.Accent ? 58.0 : 68.0, 154.0) };
            Line(o, L(x, y - 4, hx, hy), c, p.Kind == Kind.Frog ? 10 : 14);
        }
        if (p.Kind == Kind.Frog)
        {
            Line(o, L(136, 150, 140, 162), p.Accent, 15);
            Arm(98, 146, Mix(p.Accent, Ink, .15), far, 0);
            FrogTrunk(o, p); Head(o, p, s, 82, 112); Arm(82, 146, p.Accent, near, 4); return;
        }
        Color dark = Mix(p.Paw, Ink, .18);
        TailPart(o, p, 146, 118, -8, false);
        Leg(o, dark, 138, 138, 0); Arm(94, 138, dark, far, 0);
        Add(o, P("M74,122 C78,98 140,94 150,120 C158,150 134,154 112,154 C90,154 70,148 74,122Z"), p.Main, d => BodyMarks(d, p, false));
        Leg(o, p.Paw, 132, 140, 0);
        Arm(84, 140, p.Paw, near, 4);
        Head(o, p, s, stage == 1 ? 76 : 72, stage switch { 0 => 97, 1 => 90, _ => 102 }); // 舉高時抬頭，手從下巴前面伸出來
    }

    static void Curl(List<Part> o, Pet p, Pose s, bool ball)
    {
        double r = ball ? 37 : 26, cy = ball ? 132 : 146, rx = ball ? 38 : 48;
        Add(o, E(ball ? 100 : 108, cy, rx, r), p.Main, d => BodyMarks(d, p, false));
        if (p.Tail is not (Tail.None or Tail.Stub))
        {
            double w = p.Tail is Tail.Bushy ? 20 : p.Tail is Tail.Thick ? 15 : 11;
            Line(o, P(ball ? "M136,136 C136,168 104,176 82,164" : "M150,150 C146,172 108,172 82,166"), p.Tail == Tail.Bushy ? p.Main : p.Mark == Mark.Calico ? p.Accent : p.Main, w);
        }
        else Line(o, L(ball ? 112 : 118, 162, ball ? 96 : 98, 164), p.Paw, 12);
        Head(o, p, s, ball ? 84 : 70, ball ? 126 : 142, .88);
    }

    static void Leg(List<Part> o, Color c, double x, double y, double deg) => o.Add(new(L(x, y, x, 163), c, 14, Rot(deg, x, y), null));

    static void BirdBody(List<Part> o, Pet p, double step, double waddle, double flap = 0, (double X, double Y) footL = default, (double X, double Y) footR = default)
    {
        for (int i = 0; i < 2; i++)
        {
            double x = i == 0 ? 92 : 116, d = i == 0 ? step : -step;
            var f = i == 0 ? footL : footR;
            o.Add(new(E(x - 4, 165, 13, 5.5), p.Accent, 0, Move(-d * .35 + f.X, -Math.Max(0, d) * .3 + f.Y), null));
        }
        bool duck = p.Mark != Mark.Penguin;
        Add(o, P(duck ? "M76,118 C80,92 118,96 124,116 C132,118 148,112 154,102 C160,132 146,164 108,164 C82,164 70,146 76,118Z"
                      : "M76,120 C78,86 128,86 134,122 C140,152 130,165 106,165 C80,165 72,150 76,120Z"), p.Main,
            d => { if (!duck && !back) d.Fill(p.Light, E(88, 138, 24, 34)); });
        Color wing = duck ? Mix(p.Main, p.Accent, .28) : Mix(p.Main, Ink, .2);
        o.Add(new(P("M108,116 C126,114 138,126 134,146 C120,150 106,138 108,116Z"), wing, 0, Rot(flap + waddle, 112, 120), null));
    }

    static void FrogBody(List<Part> o, Pet p, double stretch)
    {
        Line(o, L(136, 150, 140 + stretch * 16, 162 + stretch * 5), p.Accent, 15);
        FrogTrunk(o, p);
        Line(o, L(104, 148, 100, 164), p.Accent, 10);
        Line(o, L(82, 148, 78, 164), p.Accent, 10);
    }

    static void FrogTrunk(List<Part> o, Pet p)
    {
        Add(o, P("M66,128 C78,106 122,108 142,136 C154,158 140,168 106,168 C74,168 58,152 66,128Z"), p.Main,
            d => { if (!back) d.Fill(p.Light, E(82, 156, 26, 22)); });
        Add(o, E(130, 154, 19, 13), Mix(p.Main, p.Accent, .4));
    }

    static void BodyMarks(DrawingContext d, Pet p, bool sit)
    {
        var a = p.Accent;
        switch (p.Mark)
        {
            case Mark.Tabby:
                foreach (var x in sit ? new[] { 0, 16, 32 } : [0, 18, 36])
                    d.Stroke(Round(a, 5), sit ? P($"M156,{112 + x} Q140,{110 + x} 126,{118 + x}") : L(108 + x, 92, 104 + x, 116));
                break;
            case Mark.Calico:
                d.Fill(a, sit ? E(138, 126, 20, 18) : E(116, 106, 16, 15));
                d.Fill(Color.FromRgb(0x45, 0x3D, 0x42), sit ? E(126, 160, 18, 13) : E(148, 122, 17, 18));
                break;
            case Mark.Panda:
                d.Fill(a, sit ? E(98, 104, 44, 21) : E(82, 122, 18, 40));
                break;
            case Mark.Cheeks:
                if (!back) d.Fill(p.Light, sit ? E(84, 128, 20, 34) : E(74, 142, 26, 18));
                break;
        }
        if (p.Id == "puppy") d.Fill(a, sit ? E(140, 122, 20, 20) : E(134, 104, 20, 15));
    }

    static void TailPart(List<Part> o, Pet p, double x, double y, double wag, bool sit)
    {
        var m = Rot(wag * (sit ? .5 : 1), x, y) * Matrix.Identity;
        void T(string d, double w, Color? c = null) => o.Add(new(P(d), c ?? p.Main, w, m, null));
        switch (p.Tail)
        {
            case Tail.Slim: T(sit ? $"M{x},{y} C{x + 18},{y + 8} {x + 30},{y + 2} {x + 38},{y - 12}" : $"M{x},{y} C{x + 18},{y - 4} {x + 8},{y - 34} {x + 22},{y - 46}", 10, p.Mark == Mark.Calico || p.Id == "puppy" ? p.Accent : null); break;
            case Tail.Thick: T(sit ? $"M{x},{y} L{x + 34},{y + 4}" : $"M{x - 2},{y + 4} Q{x + 18},{y + 6} {x + 32},{y + 16}", 14); break;
            case Tail.Stub: T($"M{x},{y - 4} l3,0", 16, p.Mark == Mark.Panda ? p.Main : p.Light); break;
            case Tail.Curl:
                if (sit) y -= 22;
                T($"M{x - 2},{y} C{x + 24},{y - 6} {x + 20},{y - 36} {x + 2},{y - 30}", 15); break;
            case Tail.Bushy:
                Matrix f = sit ? Rot(48 + wag, x, y) * Move(-10, 0) : m;
                o.Add(new(P($"M{x - 6},{y + 2} C{x + 2},{y + 14} {x + 40},{y - 4} {x + 32},{y - 50} C{x + 4},{y - 44} {x - 6},{y - 16} {x - 6},{y + 2}Z"), p.Main, 0, f,
                    d => d.Ellipse(p.Light, new Point(x + 32, y - 46), 24, 18)));
                break;
        }
    }

    // ---------- 頭 ----------
    static void Head(List<Part> o, Pet p, Pose s, double x, double y, double k = 1)
    {
        headFrom = o.Count; HeadParts(o, p, s, x, y, k); headTo = o.Count;
    }
    static void HeadParts(List<Part> o, Pet p, Pose s, double x, double y, double k)
    {
        var m = new Matrix(k, 0, 0, k, x, y);
        void H(Geometry g, Color c, Action<DrawingContext>? d = null) => o.Add(new(g, c, 0, m, back && p.Ear != Ear.Fox ? null : d));
        Color inner = Color.FromRgb(0xF3, 0xB3, 0xB0);
        Color ear2 = p.Mark == Mark.Calico ? Color.FromRgb(0x45, 0x3D, 0x42) : p.Main, ear1 = p.Mark == Mark.Calico ? p.Accent : p.Main;
        switch (p.Ear)
        {
            case Ear.Pointy:
                H(P("M-33,-12 Q-35,-44 -27,-47 Q-14,-42 -6,-27Z"), ear1, d => d.Fill(p.Id == "blackcat" ? p.Accent : inner, P("M-28,-16 L-26,-39 L-13,-26Z")));
                H(P("M2,-28 Q14,-45 27,-48 Q35,-42 34,-10Z"), ear2, d => d.Fill(p.Id == "blackcat" ? p.Accent : inner, P("M11,-26 L26,-40 L29,-16Z")));
                break;
            case Ear.Fox:
                H(P("M-34,-10 Q-40,-54 -30,-58 Q-12,-48 -4,-26Z"), p.Main, d => { if (!back) d.Fill(p.Light, P("M-28,-18 L-29,-46 L-12,-26Z")); d.Box(p.Accent, new Rect(-50, -64, 60, 17)); });
                H(P("M2,-26 Q16,-52 32,-58 Q40,-50 35,-8Z"), p.Main, d => { if (!back) d.Fill(p.Light, P("M12,-26 L30,-46 L30,-16Z")); d.Box(p.Accent, new Rect(0, -64, 60, 17)); });
                break;
            case Ear.Round:
                double r = p.Mark == Mark.Panda ? 13 : 8.5;
                Color c = p.Mark == Mark.Panda ? p.Accent : Mix(p.Main, p.Accent, .6);
                H(E(-25, -25, r, r), c); H(E(26, -25, r, r), c);
                break;
            case Ear.Long:
                double flop = s.Act == Act.Walk ? Math.Sin(s.Phase * 2) * 5 : 0;
                foreach (var (ex, deg) in new[] { (-14.0, -10 + flop), (13.0, 14 + flop) })
                    o.Add(new(E(ex, -46, 10, 27), p.Main, 0, Rot(deg, ex, -22) * m, back ? null : d => d.Ellipse(p.Accent, new Point(ex, -45), 4.5, 19)));
                break;
        }
        if (p.Kind == Kind.Frog) { H(E(-23, -23, 14, 14), p.Main); H(E(13, -23, 14, 14), p.Main); }

        string shape = p.Id switch
        {
            "capybara" => "M-46,2 C-46,-22 -20,-32 8,-31 C30,-30 38,-14 36,4 C34,26 10,30 -16,30 C-38,30 -46,20 -46,2Z",
            "fox" => "M-38,2 C-36,-22 -18,-31 2,-31 C24,-31 38,-18 39,2 C38,18 14,30 -8,32 C-26,30 -38,18 -38,2Z",
            _ => "M-38,2 C-38,-20 -20,-31 0,-31 C22,-31 38,-18 38,2 C38,22 20,30 -1,30 C-24,30 -38,22 -38,2Z",
        };
        o.Add(new(P(shape), p.Main, 0, m, d => { if (back) BackMarks(d, p); else { HeadMarks(d, p); Face(d, p, s); } }));
        if (p.Kind == Kind.Bird && !back)
        {
            bool duck = p.Mark != Mark.Penguin;
            H(P(duck ? "M-48,8 Q-34,-2 -14,4 Q-10,12 -20,17 Q-40,20 -48,8Z" : "M-34,8 Q-22,-2 -9,6 Q-15,18 -21,19 Q-28,17 -34,8Z"), p.Accent,
                d => d.Stroke(Round(Mix(p.Accent, Ink, .35), 1.8), P(duck ? "M-46,9 Q-30,13 -13,9" : "M-33,9 Q-21,12 -10,8")));
        }
        if (p.Ear == Ear.Floppy)
        {
            double sw = s.Act == Act.Walk ? Math.Sin(s.Phase * 2) * 8 : 0;
            o.Add(new(P("M-24,-28 C-42,-28 -48,-4 -42,12 C-32,16 -26,-6 -20,-20Z"), p.Accent, 0, Rot(sw, -24, -26) * m, null));
            o.Add(new(P("M20,-29 C40,-30 48,-6 43,14 C32,18 24,-4 16,-20Z"), p.Accent, 0, Rot(-sw, 22, -26) * m, null));
        }
    }

    static void BackMarks(DrawingContext d, Pet p) // 後腦勺只有花紋，沒有臉
    {
        if (p.Mark == Mark.Tabby) foreach (var g in new[] { "M-12,-34 L-11,-12", "M0,-34 L0,-8", "M12,-34 L11,-12" }) d.Stroke(Round(p.Accent, 4.5), P(g));
        if (p.Mark == Mark.Calico) { d.Fill(p.Accent, E(-26, -18, 21, 20)); d.Fill(Color.FromRgb(0x45, 0x3D, 0x42), E(26, -16, 21, 21)); }
    }

    static void HeadMarks(DrawingContext d, Pet p)
    {
        Color a = p.Accent, l = p.Light;
        switch (p.Mark)
        {
            case Mark.Tabby:
                foreach (var g in new[] { "M-9,-34 L-9,-18", "M-20,-32 L-18,-20", "M2,-34 L0,-20", "M42,-2 L28,0", "M42,9 L29,9" }) d.Stroke(Round(a, 4.5), P(g));
                d.Fill(l, E(-10, 17, 19, 13)); break;
            case Mark.Calico:
                d.Fill(a, E(-32, -22, 21, 20)); d.Fill(Color.FromRgb(0x45, 0x3D, 0x42), E(28, -20, 21, 21)); break;
            case Mark.Cheeks:
                d.Fill(l, p.Id == "fox" ? P("M-40,4 Q-18,-2 -10,8 Q0,2 34,10 Q14,36 -8,36 Q-34,32 -40,4Z") : E(-9, 19, 26, 15));
                if (p.Id == "shiba") { d.Ellipse(l, new Point(-20, -13), 5, 3.5); d.Ellipse(l, new Point(7, -13), 5, 3.5); }
                break;
            case Mark.Panda:
                d.Push(Matrix.Rotate(24, -21, 1)); d.Ellipse(a, new Point(-21, 1), 10, 12.5); d.Pop();
                d.Push(Matrix.Rotate(-24, 9, 1)); d.Ellipse(a, new Point(9, 1), 10.5, 12.5); d.Pop(); break;
            case Mark.Penguin: d.Fill(l, E(-22, 7, 17, 19)); d.Fill(l, E(6, 7, 18, 19)); break;
            default:
                if (p.Id == "capybara") d.Fill(l, E(-34, 10, 20, 20));
                else if (p.Id is "puppy") d.Fill(l, E(-9, 17, 19, 13));
                break;
        }
        if (p.Id is not ("blackcat" or "capybara" or "otter" or "frog"))
        {
            var blush = Color.FromArgb(90, 0xF2, 0x7C, 0x7C);
            d.Ellipse(blush, new Point(-31, 13), 6, 4); d.Ellipse(blush, new Point(20, 13), 7, 4);
        }
    }

    static void Face(DrawingContext d, Pet p, Pose s)
    {
        bool frog = p.Kind == Kind.Frog;
        double ex1 = frog ? -24 : -21, ex2 = frog ? 12 : 8, ey = frog ? -14 : p.Id == "capybara" ? -7 : 0;
        bool dark = p.Mark == Mark.Panda || p.Id == "blackcat";
        Color line = dark ? p.Iris!.Value : Ink;
        bool closed = s.Act is Act.Sleep or Act.Roll || (s.Act is Act.Sit or Act.Stand or Act.Walk && s.T % 4.3 < .14);
        foreach (var x in new[] { ex1, ex2 })
        {
            if (s.Act == Act.Dizzy) { d.Stroke(Round(line, 2.6), P($"M{x - 4.5},{ey - 4.5} l9,9 M{x + 4.5},{ey - 4.5} l-9,9")); continue; }
            if (closed) { d.Stroke(Round(line, 2.6), P($"M{x - 5.5},{ey} q5.5,5 11,0")); continue; }
            double big = s.Act is Act.Swat or Act.Hold ? 1.18 : 1;
            if (p.Iris is Color iris)
            {
                double w = p.Mark == Mark.Panda ? 5.2 : 7.4;
                d.Ellipse(iris, new Point(x, ey), w * big, w * big);
                d.Ellipse(Ink, new Point(x - 1, ey), (w - 2.4) * big, (w - 1.6) * big);
            }
            else d.Ellipse(Ink, new Point(x, ey), 5 * big, 6 * big);
            d.Ellipse(White, new Point(x - 2.2, ey - 2.4), 1.9, 1.9);
        }
        if (p.Kind == Kind.Bird) return;
        bool cat = p.Group == "貓咪", oh = s.Act == Act.Dizzy || s.Act == Act.Swat && Stage(s) == 1;
        if (frog)
        {
            if (oh) d.Ellipse(Ink, new Point(-8, 10), 5, 5);
            else d.Stroke(Round(Ink, 2.6), P("M-28,4 Q-8,18 16,4"));
            return;
        }
        double nx = p.Id == "capybara" ? -34 : -9, ny = p.Id == "capybara" ? 4 : 9;
        if (cat || p.Ear == Ear.Long) d.Fill(Pink, P($"M{nx - 4},{ny - 2} L{nx + 4},{ny - 2} L{nx},{ny + 3}Z"));
        else d.Ellipse(Ink, new Point(nx, ny), 5, 3.6);
        Color mouth = p.Id == "blackcat" ? Color.FromRgb(0x9A, 0x8A, 0x9C) : Ink;
        if (oh) d.Ellipse(mouth, new Point(nx, ny + 10), 3.6, 4.6);
        else d.Stroke(Round(mouth, 2), P($"M{nx - 7},{ny + 6} Q{nx - 3},{ny + 11} {nx},{ny + 5} Q{nx + 3},{ny + 11} {nx + 7},{ny + 6}"));
    }

    // ---------- 特效 ----------
    static void Star(DrawingContext dc, double x, double y)
    {
        dc.Push(Matrix.Move(x, y));
        var g = P("M0,-9 L2.6,-3 9,-2.6 4,1.6 5.6,8 0,4.4 -5.6,8 -4,1.6 -9,-2.6 -2.6,-3Z");
        dc.Fill(Color.FromRgb(0xFF, 0xD2, 0x3F), g); dc.Stroke(Round(Color.FromRgb(0xC9, 0x86, 0x12), 1.5), g);
        dc.Pop();
    }

    static void Zzz(DrawingContext dc, double t, bool right)
    {
        for (int i = 0; i < 3; i++)
        {
            double q = (t * .35 + i / 3.0) % 1, x = 52 - q * 16, a = Math.Sin(q * Math.PI);
            if (right) x = 190 - x;
            double y = 104 - q * 62, w = 8 + q * 7;
            byte al = (byte)(a * 255);
            var g = P($"M{x:0.##},{y:0.##} L{x + w:0.##},{y:0.##} {x:0.##},{y + w:0.##} {x + w:0.##},{y + w:0.##}");
            dc.Stroke(Round(Color.FromArgb(al, 255, 255, 255), 9), g); dc.Stroke(Round(Color.FromArgb(al, 0x5B, 0x6C, 0xB8), 3.6), g);
        }
    }

    static void Add(List<Part> o, Geometry g, Color c, Action<DrawingContext>? d = null) => o.Add(new(g, c, 0, Matrix.Identity, d));
    static void Line(List<Part> o, Geometry g, Color c, double w) => o.Add(new(g, c, w, Matrix.Identity, null));
    static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}

