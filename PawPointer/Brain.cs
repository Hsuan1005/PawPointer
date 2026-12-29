namespace PawPointer;

/// 動物的行為：只有計算，不碰視窗。座標單位為螢幕像素。
/// 鼠標當成地上的一個點，動物的腳踩在同一片地面上，從後面追到前掌剛好碰到它。
public class Brain
{
    public double X, Y, T; // X,Y 是圖案中心
    public bool FaceRight;
    public Stance Stance = Stance.Default;
    public Act Act { get; private set; } = Act.Stand;
    /// 面向：0 朝向觀眾(往下)，π 背對觀眾(往上)，中間為側面；左右由 FaceRight 決定
    public double Turn => Math.Abs(heading);
    public Pose Pose => new(Act, T, phase, Math.Max(0, slap) / SlapTime, angle, Turn, paw, T - hit < HitTime ? Math.Max(.01, (T - hit) / HitTime) : 0, dotX, dotY);

    public const double SlapTime = .36, Contact = .13; // 拍一下的時間，以及掌落地的時刻
    const double HitTime = .2, DizzyTime = 2.4, SitAfter = 5, NapAfter = 15;
    public const double Flat = .41; // 俯視的地面，上下距離看起來比較短
    double heading = -Math.PI / 2, phase, angle, slap = -1, hit = -9, dizzy, roll, rollDir, idle, still, lastMx = double.NaN, lastMy, downX, downY, travel, dotX, dotY;
    double aside = double.NaN, asideX, asideY;
    int lastDir, paw;
    bool down, drag, going;
    readonly List<double> flips = [];

    /// button：0 左鍵用左掌、1 右鍵用右掌、2 中鍵用雙掌
    public void Down(double x, double y, int button)
    {
        down = true; drag = false; downX = x; downY = y; idle = 0; paw = button;
        slap = slap >= 0 ? .04 : 0; // 連點時不必從頭抬手
    }
    public void Up(int button) { if (button != paw) return; down = drag = false; idle = 0; }
    public void Wheel(int delta) { roll = .45; rollDir = delta > 0 ? 1 : -1; idle = 0; }

    /// mx,my 滑鼠位置；size 動物邊長；left..bottom 所在螢幕範圍
    public void Step(double dt, double mx, double my, double size, double left, double top, double right, double bottom)
    {
        dt = Math.Min(dt, .1);
        T += dt;
        double floor = size * Stance.Floor, reach = size * Stance.Reach;
        if (double.IsNaN(lastMx)) { lastMx = mx; lastMy = my; X = mx + reach; Y = my - floor; Clamp(ref X, ref Y); }

        double dx = mx - lastMx, moved = Math.Abs(dx) + Math.Abs(my - lastMy);
        lastMx = mx; lastMy = my;
        idle = moved > 0 ? 0 : idle + dt;
        if (down && Math.Abs(mx - downX) + Math.Abs(my - downY) > 10) drag = true;
        Shake(dx, size);

        // 以地面座標看鼠標在哪個方向、多遠
        double gx = mx - X, gy = (my - Y - floor) / Flat, d = Math.Sqrt(gx * gx + gy * gy);
        double a = d > reach * .35 ? Math.Atan2(gx, gy) : heading;
        // 停在鼠標正下方時背對著人，身體又擋住鼠標，所以繞到旁邊去
        if (Math.Abs(mx - asideX) + Math.Abs(my - asideY) > size * .08) aside = double.NaN;
        if (double.IsNaN(aside) && still > .2 && slap < 0 && !down && Math.Abs(a) > 1.95) { aside = heading > 0 ? 1.7 : -1.7; asideX = mx; asideY = my; }
        if (!double.IsNaN(aside)) a = aside;

        double tx = mx - reach * Math.Sin(a), ty = my - reach * Math.Cos(a) * Flat - floor;
        double ex = tx - X, ey = (ty - Y) / Flat, off = Math.Sqrt(ex * ex + ey * ey);
        if (off > reach * .4 || slap >= 0 || drag) going = true; else if (off < reach * .06) going = false; // 鼠標小動時留在原地
        double px = X, py = Y;
        if (going && dizzy <= 0)
        {
            double k = 1 - Math.Exp(-dt * (drag ? 26 : slap >= 0 ? 22 : 9));
            Clamp(ref tx, ref ty); X += (tx - X) * k; Y += (ty - Y) * k;
        }
        double step = Math.Sqrt((X - px) * (X - px) + (Y - py) * (Y - py)), speed = step / dt;

        dizzy = Math.Max(0, dizzy - dt); roll = Math.Max(0, roll - dt);
        if (roll > 0) angle += rollDir * dt * 620; else angle = 0;
        if (slap >= 0)
        {
            bool before = slap < Contact; slap += dt;
            if (before && slap >= Contact) hit = T;
            if (down) slap = Math.Min(slap, Contact + .06); // 按住時手掌一直壓在點上
            if (slap > SlapTime) slap = -1;
        }

        double turned = dizzy > 0 || roll > 0 ? 0 : Look(mx - X, (my - Y - floor) / Flat, reach, dt);
        phase += Math.Min(step / size * 9 + turned * 1.6, dt * 24);
        if (speed > size * .3 || turned > dt * 1.5) still = 0; else still += dt;

        Act = dizzy > 0 ? Act.Dizzy : drag ? Act.Hold : slap >= 0 ? Act.Swat : roll > 0 ? Act.Roll
            : still < .1 ? Act.Walk : idle > NapAfter ? Act.Sleep : idle > SitAfter ? Act.Sit : Act.Stand;
        dotX = 100 + (mx - X) / size * 200; dotY = 100 + (my - Y) / size * 200;

        void Clamp(ref double x, ref double y)
        {
            x = Math.Max(left + size * .34, Math.Min(right - size * .34, x)); y = Math.Max(top + size * .4, Math.Min(bottom - size * .36, y));
        }
    }

    // 平順地轉向鼠標，傳回這次轉了多少
    double Look(double gx, double gy, double reach, double dt)
    {
        if (gx * gx + gy * gy < reach * reach * .12) return 0;
        double turn = Math.Atan2(gx, gy) - heading;
        turn = Math.Atan2(Math.Sin(turn), Math.Cos(turn)) * (1 - Math.Exp(-dt * 14));
        heading = Math.Atan2(Math.Sin(heading + turn), Math.Cos(heading + turn));
        if (Math.Abs(Math.Sin(heading)) > .12) FaceRight = heading > 0;
        return Math.Abs(turn);
    }

    // 短時間內左右來回多次 = 搖晃滑鼠
    void Shake(double dx, double size)
    {
        if (dx == 0) return;
        int dir = Math.Sign(dx);
        if (dir != lastDir)
        {
            if (travel > size * .6) flips.Add(T);
            travel = 0; lastDir = dir;
        }
        travel += Math.Abs(dx);
        while (flips.Count > 0 && T - flips[0] > 1) flips.RemoveAt(0);
        if (flips.Count >= 5 && !drag) { dizzy = DizzyTime; flips.Clear(); }
    }
}
