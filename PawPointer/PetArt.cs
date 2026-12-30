using PawPointer.Gfx;
namespace PawPointer;

public enum Act { Stand, Walk, Swat, Hold, Roll, Dizzy, Sit, Sleep, Carry, Chase }

/// T: 時間(秒)；Phase: 走路步伐；Amount: 拍地進度 0..1；Angle: 翻滾角度；Turn: 面向，0 朝向觀眾、π 背對
/// Paw: 0 左掌、1 右掌、2 雙掌；Hit: 拍到地面後的進度(0 = 沒有)；DotX,DotY: 鼠標在畫布上的位置；Low: 坐下的過程 0..1(-1 = 不在過程中)；Lie: 躺下的過程，同上；Run: 走(0)到跑(1)；Curl: 站著(0)邊滾邊縮成球(1)的過程，Angle 的正負表示往哪邊滾，-1 = 已經是球
/// Lift: 被抱起來的程度 0..1；FromSit: 從坐姿抱起來(否則從站姿)；Swing: 懸空時像鐘擺一樣晃的角度，在地上時是站不穩左右搖的角度；Stars: 頭上星星的濃淡 0..1；Orbit: 星星繞到哪裡；Woozy: 被抱著時眼睛打轉；Shut: 閉著眼睛；Toss: 閉眼坐著時把頭甩到哪一邊 -1..1；Squash: 上下壓扁的倍率
/// Bend: 追尾巴時彎身的程度 0..1；Yaw: 追尾巴時的面向，0..2π 整圈都有圖，不靠左右翻轉
public record struct Pose(Act Act, double T, double Phase = 0, double Amount = 0, double Angle = 0, double Turn = .86, int Paw = 0, double Hit = 0, double DotX = 0, double DotY = 0, double Low = -1, double Lie = -1, double Run = 0, double Curl = -1, double Lift = 0, bool FromSit = false, double Swing = 0, double Stars = 0, double Orbit = 0, bool Woozy = false, bool Shut = false, double Toss = 0, double Squash = 1, double Bend = 0, double Yaw = 0);

/// 畫出動物與特效。畫布 200x200，預設面向左邊。
public static unsafe class PetArt
{
    const uint Ink = 0x24222B, White = 0xFFFFFF;

    /// 圖案左右翻轉時先換手，左鍵才永遠是牠的左掌
    public static Pose Mirror(Pose s, bool faceRight) => faceRight && s.Paw < 2 ? s with { Paw = 1 - s.Paw } : s;

    public static void Draw(Renderer g, Pose s, bool outline, bool right, bool shadow)
    {
        if (s.Hit > 0) Impact(g, s, right);
        s = Mirror(s, right);
        double ball = s.Act != Act.Roll ? 0 : s.Curl < 0 ? 1 : s.Curl, wide = 40 + 18 * Math.Sin(s.Act == Act.Dizzy ? 1.2 : s.Turn);
        if (shadow && s.Lift < 1) g.Ground(right ? 97 : 103, 157 + 7 * ball, wide + (48 - wide) * ball, 15, 0x1E192D, 70 * (1 - s.Lift)); // 離地越高影子越淡
        if (s.Act == Act.Carry) g.Sprite(g.Art, s, outline, right, s.Swing, 1, 100, 84); // 以後頸為軸搖晃
        else g.Sprite(g.Art, s, outline, right, s.Swing, s.Act == Act.Sleep && s.Lie < 0 ? 1 + Math.Sin(s.T * 2.2) * .02 : s.Squash, 110, 168);
        if (s.Stars > 0)
            for (int i = 0; i < 3; i++) { double a = s.Orbit + i * Math.PI * 2 / 3, x = 106 + Math.Cos(a) * 44; Star(g, right ? 200 - x : x, 36 + Math.Sin(a) * 11, 255 * s.Stars); }
        if (s.Act == Act.Sleep && s.Lie < 0) Zzz(g, s.T, s.Turn, right);
    }

    /// 掌拍到地面時，點的周圍冒出短線
    static void Impact(Renderer g, Pose s, bool right)
    {
        double x = s.DotX, y = s.DotY;
        if (x == 0 && y == 0) { x = 100 + 200 * Brain.Reach * Math.Sin(s.Turn) * (right ? 1 : -1); y = 100 + 200 * (Brain.Floor + Brain.Reach * Math.Cos(s.Turn) * Brain.Flat); }
        double fade = 255 * Math.Min(1, 2 * (1 - s.Hit)), near = 15 + 7 * s.Hit, far = near + (s.Paw == 2 ? 12 : 9) * (1 - s.Hit * .5);
        double* p = stackalloc double[4];
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < 7; i++)
            {
                double a = (i - .25) * Math.PI / 5.5, c = Math.Cos(a), q = Math.Sin(a) * .55; // 只在前方散開
                p[0] = x + c * near; p[1] = y + q * near; p[2] = x + c * far; p[3] = y + q * far;
                g.Lines(p, 2, pass == 0 ? 7 : 3.6, pass == 0 ? White : Ink, fade);
            }
    }

    static readonly double[] star = [0, -9, 2.6, -3, 9, -2.6, 4, 1.6, 5.6, 8, 0, 4.4, -5.6, 8, -4, 1.6, -9, -2.6, -2.6, -3];
    static void Star(Renderer g, double x, double y, double fade)
    {
        double* p = stackalloc double[20];
        for (int i = 0; i < 20; i++) p[i] = star[i] + (i % 2 == 0 ? x : y);
        g.Lines(p, 10, 0, 0xFFD23F, fade, true, true); g.Lines(p, 10, 1.5, 0xC98612, fade, true);
    }

    static void Zzz(Renderer g, double t, double turn, bool right)
    {
        double* p = stackalloc double[8];
        for (int i = 0; i < 3; i++)
        {
            double q = t * .35 - i / 3.0; if (q < 0) continue; // 睡著後一個一個冒出來
            q %= 1; double x = 48 - 9 * Math.Sin(turn) - q * 16, a = Math.Sin(q * Math.PI) * 255;
            if (right) x = 190 - x;
            double y = 104 - q * 62, w = 8 + q * 7;
            p[0] = p[4] = x; p[1] = p[3] = y; p[2] = p[6] = x + w; p[5] = p[7] = y + w;
            g.Lines(p, 4, 9, White, a); g.Lines(p, 4, 3.6, 0x5B6CB8, a);
        }
    }
}
