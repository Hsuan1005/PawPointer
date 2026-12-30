namespace PawPointer;

/// 動物的行為：只有計算，不碰視窗。座標單位為螢幕像素。
/// 鼠標當成地上的一個點，動物的腳踩在同一片地面上，追到旁邊停下，留一點空隙不遮住它；點擊時才撲上前拍。
public partial class Brain
{
    public double X, Y, T; // X,Y 是圖案中心
    public bool FaceRight;
    public Act Act { get; private set; } = Act.Stand;
    /// 面向：0 朝向觀眾(往下)，π 背對觀眾(往上)，中間為側面；左右由 FaceRight 決定
    public double Turn => Math.Abs(heading);
    public Pose Pose => new(Act, Act is Act.Stand or Act.Sit ? sway : Act == Act.Sleep ? nap : Act == Act.Dizzy ? beat / 1.3 : T, Act is Act.Dig or Act.Bite ? gait : phase, Act == Act.Sneeze ? (achoo[sniff].F + .5) / 14 : Math.Max(0, slap) / SlapTime, angle, Turn, paw, Act == Act.Sneeze ? puff < .45 ? Math.Max(.01, puff / .45) : 0 : T - hit < HitTime ? Math.Max(.01, (T - hit) / HitTime) : 0, dotX, dotY, low > 0 && (low < 1 || Act is Act.Stand or Act.Walk || spell == Spell.Sink) ? Math.Min(low, .999) : -1, lie > 0 && lie < 1 ? lie : -1, run, curl > 0 && curl < 1 ? curl : -1, Ease(lift), fromSit, Act == Act.Carry ? tilt * Ease(lift) : rock, glow, T * 5, Act == Act.Carry && woozy, Closed, toss, Bounce, Act is Act.Dig or Act.Bite ? play : Ease(bend), FaceRight ? heading : -heading);
    public double Running => run;

    public const double SlapTime = .4, Contact = .13; // 拍一下的時間，以及掌落地的時刻
    public const double Wag = 1.8; // 搖尾巴的快慢(每秒弧度)
    const double HitTime = .2, DizzyTime = 2.4, ShakeTime = 2, SitAfter = 5, NapAfter = 15;
    public const double Floor = .265, Reach = .21; // 地面在圖案中心下方多少、前掌碰得到多遠，以動物邊長為 1
    public const double Flat = .41; // 俯視的地面，上下距離看起來比較短
    public double Mark = 8.5; // 鼠標圖案的半徑(像素)
    /// 平常停在離點多遠：連躺下時都不會碰到鼠標圖案；朝下時地面看起來較短，要多留一些
    public double Rest(double a, double size) => .42 + (Mark / size * 200 - 14) * (.006 + .007 * Math.Max(0, Math.Cos(a)));
    double heading = -Math.PI / 2, phase, angle, slap = -1, hit = -9, roll, rollDir, idle, still, lastMx = double.NaN, lastMy, downX, downY, travel, dotX, dotY, sway, low, lie, nap, run, curl, spin;
    double aside = double.NaN, asideX, asideY, goX, goY, pull; // pull：目前移動的速度(每秒幾倍身長)； goX,goY：鼠標在地面上的移動速度(平滑過)
    int lastDir, paw;
    bool down, drag, going, hurry;
    readonly List<double> flips = [];

    /// button：0 左鍵用左掌、1 右鍵用右掌、2 中鍵用雙掌
    public void Down(double x, double y, int button)
    {
        down = true; drag = false; downX = x; downY = y; idle = 0; if (spell > 0) return; paw = button;
        slap = slap >= 0 ? .04 : 0; // 連點時不必從頭抬手
    }
    public void Up(int button) { if (button != paw) return; down = drag = false; idle = 0; }
    public void Wheel(int delta) { roll = .35; rollDir = delta > 0 ? -1 : 1; idle = 0; }

    /// mx,my 滑鼠位置；size 動物邊長；left..bottom 所在螢幕範圍
    public void Step(double dt, double mx, double my, double size, double left, double top, double right, double bottom)
    {
        dt = Math.Min(dt, .1);
        T += dt;
        double floor = size * Floor, reach = size * Reach;
        if (free) { free = Held = pressed = hurry = woozy = false; lift = tilt = daze = 0; face = double.NaN; lastMx = mx; lastMy = my; idle = 0; } // 從自由走動切換回來：從原地跑向鼠標
        if (double.IsNaN(lastMx)) { lastMx = mx; lastMy = my; X = mx + size * Rest(Math.PI / 2, size); Y = my - floor; Clamp(ref X, ref Y, size, left, top, right, bottom); }

        double dx = mx - lastMx, moved = Math.Abs(dx) + Math.Abs(my - lastMy);
        double ease = 1 - Math.Exp(-dt * 10); goX += (dx / dt - goX) * ease; goY += ((my - lastMy) / Flat / dt - goY) * ease;
        lastMx = mx; lastMy = my;
        idle = moved > 0 ? 0 : idle + dt;
        if (down && Math.Abs(mx - downX) + Math.Abs(my - downY) > 10) drag = true;
        Shake(dx, size);

        // 以地面座標看鼠標在哪個方向、多遠
        double gx = mx - X, gy = (my - Y - floor) / Flat, d = Math.Sqrt(gx * gx + gy * gy);
        double a = d > reach * .35 ? Math.Atan2(gx, gy) : heading;
        double rate = Math.Sqrt(goX * goX + goY * goY); bool rush = rate > size;
        if (rush && gx * goX + gy * goY < reach * .8 * rate) a = Math.Atan2(goX, goY); // 擋在鼠標前進的路上時，讓到後面再追，才不會被頂著走
        // 從下方追上來時身體會擋住鼠標，所以直接往旁邊繞；靠螢幕邊緣時選有空間的那一側
        if (Math.Abs(mx - asideX) + Math.Abs(my - asideY) > size * .08) aside = double.NaN;
        if (double.IsNaN(aside) && Math.Abs(a) > 1.95)
        {
            double room = size * (.34 + Rest(1.7, size)); asideX = mx; asideY = my;
            aside = mx - left < room ? -1.7 : right - mx < room ? 1.7 : (rush && Math.Abs(goX) > size * .5 ? goX > 0 : Math.Abs(gx) > reach * .3 ? gx > 0 : heading > 0) ? 1.7 : -1.7;
        }
        if (!double.IsNaN(aside)) a = aside;

        double gap = slap >= 0 || drag ? reach : size * Rest(a, size); // 拍地和拖曳時才靠近到手掌碰得到
        double tx = mx - gap * Math.Sin(a), ty = my - gap * Math.Cos(a) * Flat - floor;
        if (Biting)
        {
            BiteSpot(mx, my, size, out tx, out ty); double wx = tx, wy = ty; Clamp(ref wx, ref wy, size, left, top, right, bottom);
            if (near && Math.Abs(wx - tx) + Math.Abs(wy - ty) > 1) { near = false; trick = Trick.None; Play(Trick.Dig); } // 太靠近螢幕邊緣，咬不到
        }
        double ex = tx - X, ey = (ty - Y) / Flat, off = Math.Sqrt(ex * ex + ey * ey);
        if (off > reach * .4 || slap >= 0 || drag) going = true; else if (off < reach * .06) going = false; // 鼠標小動時留在原地
        if (Biting) going = off > (near ? .8 : size * .03);
        double px = X, py = Y;
        double turned = 0; after += dt; lastSize = size;
        if (spell > 0) { turned = Reel(dt, size, mx - X, (my - Y - floor) / Flat); Clamp(ref X, ref Y, size, left, top, right, bottom); }
        else if (play > 0) hurry = false; // 先收尾再走
        else if (going && slap < 0 && !drag && (low > 0 || lie > 0)) { after = 0; hurry = false; idle = Math.Min(idle, SitAfter); } // 坐著或睡著時先站起來，站好才起步
        else if (going)
        {
            double k = 1 - Math.Exp(-dt * (drag ? 26 : slap >= 0 ? 22 : 9));
            Clamp(ref tx, ref ty, size, left, top, right, bottom);
            double sx = (tx - X) * k, sy = (ty - Y) * k, far = Math.Sqrt((tx - X) * (tx - X) + (ty - Y) * (ty - Y)) / size, most = size * dt * Math.Min(8 + 24 * run, pull + dt * (after < 1 ? 25 : 90)), len = Math.Sqrt(sx * sx + sy * sy);
            hurry = after > .25 && far > (hurry ? .45 : .85); // 離得遠就跑，快追到才慢下來；兩個門檻不同，才不會在走和跑之間來回跳
            if (!drag && slap < 0 && len > most) { sx *= most / len; sy *= most / len; } // 走路有極速，要快就得先跑起來；起步要加速，剛從坐著站起來時更慢
            X += sx; Y += sy;
        }
        else hurry = false;
        run = drag && spell == 0 || slap >= 0 || curl > 0 ? 0 : hurry ? Math.Min(1, run + dt / .3) : Math.Max(0, run - dt / .25);
        double step = Math.Sqrt((X - px) * (X - px) + (Y - py) * (Y - py));
        pull = step / dt / size;

        if (spell == 0) { vx = (X - px) / dt; vy = (Y - py) / dt; }
        Glow(dt); Tumble(dt); Slap(dt);
        Bored(); Perform(dt, going && !near || down || drag || slap >= 0 || roll > 0 || spell > 0, slap >= 0); Chase(dt, going || down || drag || slap >= 0 || roll > 0 || spell > 0, slap >= 0);

        if (near) turned = Turning(biteA, dt, 10);
        else if (spell == 0 && !Acting && !(lie > .3 && slap < 0 && !drag)) turned = Look(mx - X, (my - Y - floor) / Flat, reach, dt);
        bool back = (X - px) * Math.Sin(heading) + (Y - py) * Math.Cos(heading) < 0; // 面向鼠標往後退時，腳步倒著走
        Mood(dt, step, turned, size, back);
        dotX = 100 + (mx - X) / size * 200; dotY = 100 + (my - Y) / size * 200;
    }

    static void Clamp(ref double x, ref double y, double size, double left, double top, double right, double bottom)
    {
        x = Math.Max(left + size * .34, Math.Min(right - size * .34, x)); y = Math.Max(top + size * .4, Math.Min(bottom - size * .36, y));
    }

    void Slap(double dt)
    {
        if (slap < 0 || Acting) return; // 正在追尾巴或做小動作時先站直再拍
        bool before = slap < Contact; slap += dt;
        if (before && slap >= Contact) hit = T;
        if (down && spell == 0) slap = Math.Min(slap, Contact + .06); // 按住時手掌一直壓在點上
        if (slap > SlapTime) slap = -1;
    }

    // 依這一格走了多遠、轉了多少，決定腳步與動作：站、走、坐下、躺下
    void Mood(double dt, double step, double turned, double size, bool back)
    {
        double speed = step / dt;
        phase += Math.Min(step / size * (9 - 6 * run) + turned * 1.6, dt * (24 - 5 * run)) * (back && run == 0 ? -1 : 1); // 跑步的步幅大，同樣距離踏的步數少
        if (speed > size * .3 || turned > dt * 1.5) still = 0; else still += dt;

        bool rest = Act == Act.Sit && low == 1;
        Act = lift > 0 ? Act.Carry : bend > 0 ? Act.Chase : play > 0 ? trick switch { Trick.Sneeze => Act.Sneeze, Trick.Dig => Act.Dig, _ => Act.Bite } : spell == Spell.Spin ? Act.Dizzy : spell is Spell.Sink or Spell.Recover ? Act.Sit : spell == Spell.Rise ? Act.Stand : drag && spell == 0 ? Act.Hold : slap >= 0 ? Act.Swat : curl > 0 ? Act.Roll : roll > 0 || want || near ? Act.Stand // 坐著或睡著時先起身再翻滾
            : still < .1 ? Act.Walk : spell > 0 ? Act.Stand : idle > NapAfter && (Act == Act.Sleep || Act == Act.Sit && low == 1 && Math.Abs(Math.Sin(sway * Wag)) < .15) ? Act.Sleep : idle > SitAfter && (Act == Act.Sit || Math.Abs(Math.Sin(sway * Wag)) < .15) ? Act.Sit : Act.Stand; // 尾巴擺回中間才坐下，動作才接得上
        if (rest && spell == 0 && (Act is Act.Stand or Act.Walk) && Math.Sin(sway * Wag) is var tail && Math.Abs(tail) > .08) { Act = Act.Sit; sway = Math.Asin(tail - Math.Sign(tail) * Math.Min(Math.Abs(tail), dt / .1)) / Wag - dt; } // 起身前先把尾巴收回中間，動作才接得上
        if (Act == Act.Sit) low = spell == Spell.Sink ? Math.Max(1e-6, Math.Min(1, reel / Fall * (.35 + .65 * reel / Fall))) : Math.Min(1, low + dt / .35); /* 跌坐：越來越快 */ else if (Act is Act.Sleep or Act.Dizzy) low = 1; /* 頭暈的圖也是坐著 */ else if (Act is Act.Stand or Act.Walk) low = lie > 0 ? 1 : Math.Max(0, low - dt / (roll > 0 ? .16 : spell == Spell.Rise ? .32 : .28)); else low = 0;
        if (low > 0 && spell == 0 && lift == 0) phase = 0; // 站起來後從併腿開始踏步
        if (Act == Act.Sleep) { lie = Math.Min(1, lie + dt / 1.1); nap = lie < 1 ? 0 : nap + dt; }
        else { nap = 0; lie = Act is Act.Stand or Act.Walk ? Math.Max(0, lie - dt / (roll > 0 ? .18 : .35)) : 0; }
        if (Act is not (Act.Stand or Act.Sit) || spell > 0) sway = 0; else if (low is 0 or 1) sway += dt; else sway = 0; // 每次站定都從尾巴在中間開始
    }

    // 翻滾：低頭往前栽，一邊捲一邊滾 → 縮成球滾動 → 一邊滾一邊展開，剛好站好。沒縮成球時角度由捲起的程度(curl)決定，圖才接得上
    const double Tip = 135; // 轉到幾度時剛好縮成球
    double curlV; int side; bool open; // 捲起的速度；從哪一側捲(1 = 角度為正)；正在展開
    void Tumble(double dt)
    {
        if (spell > Spell.Stagger || drag && spell == 0 || slap >= 0) { roll = curl = curlV = angle = spin = 0; return; }
        if (Held || spell > 0) dt *= 2; // 要被抱起來或頭暈了，快點滾完
        if (curl == 0)
        {
            if (roll <= 0 || low > 0 || lie > 0 || Acting) return;
            side = (int)rollDir; open = false; curlV = 0; curl = 1e-6;
        }
        if (curl < 1)
        {
            if (roll > 0) { open = rollDir != side; if (!open) roll -= dt; } // 方向相同就繼續捲；不同就先展開，再往另一邊滾
            double most = dt * (open ? 12 : 28); curlV += Math.Max(-most, Math.Min(most, (open ? -1 / .42 : 1 / .34) - curlV));
            curl += curlV * dt;
            if (curl <= 0) { curl = curlV = angle = spin = 0; return; }
            angle = side * Tip * curl * curl;
            if (curl >= 1) { curl = 1; spin = side * 2 * Tip * curlV; }
            return;
        }
        if (roll > 0) roll -= dt;
        spin += Math.Max(-dt * 6000, Math.Min(dt * 6000, rollDir * 780 - spin));
        double was = angle; angle += spin * dt;
        if (roll > 0 || spin * rollDir <= 0) return;
        double exit = rollDir * (Math.Ceiling((rollDir * was + Tip) / 360) * 360 - Tip); // 再轉 135 度就滿一圈的地方，從那裡開始展開
        if (rollDir * (angle - exit) < 0) return;
        side = -(int)rollDir; open = true; curl = Math.Min(.9999, Math.Sqrt(Math.Max(0, 1 - Math.Abs(angle - exit) / Tip))); angle = side * Tip * curl * curl; curlV = -Math.Abs(spin) / (2 * Tip);
    }

    // 平順地轉向鼠標，傳回這次轉了多少
    double Look(double gx, double gy, double reach, double dt)
    {
        if (gx * gx + gy * gy < reach * reach * .12) return 0;
        return Turning(Math.Atan2(gx, gy), dt, 14 * Math.Min(1, fresh / .3));
    }
    double Turning(double to, double dt, double rate)
    {
        double turn = to - heading;
        turn = Math.Atan2(Math.Sin(turn), Math.Cos(turn)) * (1 - Math.Exp(-dt * rate));
        double most = slap >= 0 || drag || spell > 0 ? 99 : low > 0 ? 3 + 4 * (1 - low) : after < 1 ? 7 + 60 * after : 99; // 起身時慢慢轉，站好才轉得快
        turn = Math.Max(-most * dt, Math.Min(most * dt, turn));
        heading = Math.Atan2(Math.Sin(heading + turn), Math.Cos(heading + turn));
        if (Math.Abs(Math.Sin(heading)) > .12) FaceRight = heading > 0;
        return Math.Abs(turn);
    }

    // 不停地左右來回，搖得夠久才會頭暈；中間停下來就重新算
    void Shake(double dx, double size)
    {
        if (dx == 0) return;
        int dir = Math.Sign(dx);
        if (dir != lastDir)
        {
            if (travel > size * .6)
            {
                if (flips.Count > 0 && T - flips[flips.Count - 1] > .4) flips.Clear();
                flips.Add(T); while (T - flips[0] > ShakeTime + 1) flips.RemoveAt(0);
                double time = T - flips[0];
                if (time >= ShakeTime && flips.Count > time * 3.5 && !drag) { Faint(); flips.Clear(); }
            }
            travel = 0; lastDir = dir;
        }
        travel += Math.Abs(dx);
    }
}
