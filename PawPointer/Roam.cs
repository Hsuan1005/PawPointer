namespace PawPointer;

/// 自由走動：動物自己決定去哪、做什麼，不理會鼠標；可以點牠、拖牠、在牠身上滾滾輪。
/// 走路、坐下、睡覺、翻滾的過程和跟著鼠標時共用同一套(Brain.cs)
public partial class Brain
{
    readonly Random dice;
    public Brain(int? seed = null) => dice = seed is int s ? new(s) : new();

    double goalX = double.NaN, goalY, face = double.NaN, wait, pace, pressX, pressY, grabX, grabY;
    double lift, tilt, tiltV, lastX, calm, skew, swoon; // 抱起來的程度；懸空時搖晃的角度與速度；頭暈回穩的程度；放下時把晃頭的節拍調到剛好接上；已經坐著暈了多久
    double daze; // 抱著搖晃過頭，還要暈幾秒；時間到就恢復，提早放下則坐著暈完
    bool dash, pressed, free, fromSit, woozy, landing; // woozy：眼睛正在打轉；landing：正在放下
    static double Ease(double t) => t * t * (3 - 2 * t);
    /// 正被抱著
    public bool Held { get; private set; }

    public bool Placed => !double.IsNaN(lastMx);
    /// 正在轉身、被按著等，需要跟著螢幕更新
    public bool Busy => pressed || want || bend > 0 || free && (lift > 0 || !double.IsNaN(face) || !double.IsNaN(goalX) || roll > 0);

    double Between(double a, double b) => a + (b - a) * dice.NextDouble();
    void Stay(double seconds) { goalX = double.NaN; dash = false; pace = 0; wait = seconds; }

    /// 滑鼠按在牠身上；移動一小段才算拎起來，不然就是點一下
    public void Press(double x, double y) { pressed = true; pressX = x; pressY = y; Stay(1); }
    public void Release()
    {
        if (!pressed) return;
        pressed = false; idle = 0;
        if (Held) { Held = false; Stay(3); return; }
        bool asleep = Act == Act.Sleep || lie > 0; Stay(asleep ? 5 : 3); // 睡著時點牠：醒來爬起來；醒著：面向你揮掌
        if (asleep || dizzy > 0 || curl > 0 || slap >= 0) return;
        face = heading > 0 ? .6 : -.6; paw = dice.Next(3); slap = 0;
    }

    /// mx,my 滑鼠位置(只有拎著時用到)；範圍是扣掉工作列的桌面
    public void Roam(double dt, double mx, double my, double size, double left, double top, double right, double bottom)
    {
        dt = Math.Min(dt, .1); T += dt;
        if (double.IsNaN(lastMx)) { X = Between(left + size, right - size); Y = Between((top + bottom) / 2, bottom - size); heading = -.8; Stay(1.5); }
        else if (!free) Stay(1);
        if (!free) { free = true; down = drag = hurry = false; idle = 0; aside = double.NaN; }
        double shake = double.IsNaN(lastMx) ? 0 : mx - lastMx; lastMx = mx; lastMy = my;
        idle += dt; dizzy = Math.Max(0, dizzy - dt); Tumble(dt); Slap(dt);
        Chase(dt, pressed || Held || lift > 0 || slap >= 0 || roll > 0 || dizzy > 0, pressed || slap >= 0);

        double px = X, py = Y, turned = 0;
        if (pressed && !Held && Math.Abs(mx - pressX) + Math.Abs(my - pressY) > 6) { Held = true; grabX = pressX - X; grabY = pressY - Y; lastX = mx; tiltV = 0; roll = Math.Min(roll, 0); hurry = false; face = double.NaN; travel = 0; flips.Clear(); }
        if (Held) { idle = 0; X = mx - grabX; Y = my - grabY; Clamp(ref X, ref Y, size, left, top, right, bottom); px = X; py = Y; roll = 0; if (lift > .3) Shake(shake, size); if (dizzy > 0 && lift > 0) { daze = DizzyTime; dizzy = 0; } }
        if (Held || lift > 0) Lift(dt, mx, size);
        else if (dizzy <= 0 && curl == 0 && roll <= 0 && slap < 0 && !pressed && !want && bend <= 0)
        {
            if (double.IsNaN(goalX) && (wait -= dt) <= 0) Choose(size, left, top, right, bottom);
            if (!double.IsNaN(goalX)) { idle = 0; if (lie <= .3) turned = Stroll(dt, size, left, top, right, bottom); } // 睡著時先爬起來再走
        }
        if (!Held && bend <= 0 && !double.IsNaN(face) && dizzy <= 0 && lie <= 0)
        {
            turned += Turning(face, dt, 9 * Math.Min(1, fresh / .3));
            if (Math.Abs(Math.IEEERemainder(face - heading, 2 * Math.PI)) < .03) face = double.NaN;
        }
        calm = dizzy <= 0 ? 0 : Held ? Math.Min(1, calm + dt / .15) : Math.Max(0, 1 - Math.Min(swoon, dizzy) / .2); swoon = dizzy <= 0 ? 0 : swoon + dt;
        run = lift > 0 || dizzy > 0 || curl > 0 || slap >= 0 ? 0 : hurry ? Math.Min(1, run + dt / .3) : Math.Max(0, run - dt / (Held ? .12 : .25));
        Clamp(ref X, ref Y, size, left, top, right, bottom); // 解析度改變或拔掉螢幕時回到畫面內
        double gx = X - px, gy = (Y - py) / Flat;
        Mood(dt, Math.Sqrt(gx * gx + gy * gy), turned, size, false);
        dotX = dotY = 0;
    }

    // 抱起來與放下：先把正在做的動作收好(展開、收掌、醒來、站穩)，再從站姿或坐姿接到懸空的姿勢；放下時倒著回去
    void Lift(double dt, double mx, double size)
    {
        if (Held && lift == 0)
        {
            if (dizzy > 0 && Act == Act.Dizzy) // 頭暈：等晃到中間再接
            {
                dizzy = Math.Max(dizzy, .1); if (calm < 1 || Math.Sin(T * 1.3 * 2 * Math.PI) < .9) { T += dt; return; }
                daze = Math.Max(dizzy, .6); woozy = true; dizzy = 0; low = 1; Act = Act.Sit; heading = FaceRight ? Math.PI / 4 : -Math.PI / 4; // 頭暈的圖是坐著、固定朝這個方向
            }
            if (curl > 0 || slap >= 0 || lie > 0 || bend > 0 || low is > 0 and < 1) return;
            double left = Math.PI - phase % Math.PI; bool mid = left > .35 && left < Math.PI - .35; // 走到一半時，先慢下來把這一步踩完
            if (Act == Act.Walk && (run > 0 || mid)) { still = 0; phase += run > 0 ? dt * 16 : Math.Min(left, dt * 22); return; }
            fromSit = low == 1; phase = 0;
        }
        daze = Math.Max(0, daze - dt); if (Held) landing = false;
        if (daze > 0) Turning(FaceRight ? Math.PI / 4 : -Math.PI / 4, dt, 10); // 暈眩的圖固定朝這個方向
        bool ill = daze > (Held ? 0 : .5), ready = woozy == ill;
        if (lift >= 1 && !landing) // 懸空時輕輕踢腳；要換表情或放下時，踢到中間再換，頭和腳才接得上
        {
            double was = Math.Floor(phase / Math.PI); phase += dt * (!ready || !Held && woozy ? 12 : 5); bool mid = Math.Floor(phase / Math.PI) > was;
            if (mid && !ready && (!ill || Math.Abs(Turn - Math.PI / 4) < .13)) { woozy = ill; ready = true; if (!ill) daze = 0; phase = Math.Floor(phase / Math.PI) * Math.PI; }
            if (!Held && ready && (mid || !woozy)) { landing = true; fromSit = woozy; if (woozy) { phase = 0; double beat = (T + .24) * 1.3 - .25; skew = (Math.Ceiling(beat) - beat) / 1.3; if (skew > .55) skew -= 1 / 1.3; } } // 平常放下來站好；頭暈是坐著的，所以接到坐姿
        }
        if (Held) lift = Math.Min(1, lift + dt / (fromSit ? .26 : .32)); else if (landing || lift < 1) lift = Math.Max(0, lift - dt / (fromSit ? .24 : .3));
        if (landing && woozy) { double part = lift > 0 ? skew * Math.Min(1, dt / (lift * .24 + dt)) : skew; T += part; skew -= part; }
        // 鐘擺：手往一邊移，身體落在後面，停下後晃幾下
        double pull = Held ? (mx - lastX) / dt / size : 0; lastX = mx;
        double want = Math.Max(-20, Math.Min(20, pull * 5)) * (FaceRight ? -1 : 1);
        tiltV += ((want - tilt) * 75 - tiltV * 8) * dt; tilt = Math.Max(-22, Math.Min(22, tilt + tiltV * dt)) * (Held ? 1 : Math.Exp(-dt * 8));
        if (lift > 0) return;
        tilt = tiltV = 0; phase = 0; low = fromSit ? 1 : 0; still = 1; Act = fromSit ? Act.Sit : Act.Stand;
        if (fromSit) { idle = SitAfter + .01; sway = 0; }
        if (woozy) { dizzy = Math.Max(.6, daze); idle = SitAfter; } // 沒暈完的繼續坐著暈
        daze = 0; woozy = landing = false;
    }

    // 往目的地走：先轉向再起步，快到時放慢
    double Stroll(double dt, double size, double left, double top, double right, double bottom)
    {
        Clamp(ref goalX, ref goalY, size, left, top, right, bottom);
        double gx = goalX - X, gy = (goalY - Y) / Flat, d = Math.Sqrt(gx * gx + gy * gy) / size;
        if (d < .06)
        {
            double p = dice.NextDouble(); hurry = false;
            Stay(p < .55 ? Between(1.5, 4) : p < .9 ? Between(8, 13) : Between(25, 45)); // 站一下、坐著休息、睡一覺
            if (Turn > 1.6 || dice.NextDouble() < .4) face = (heading > 0 ? 1 : -1) * Between(.4, 1.4); // 背對時轉過來
            return 0;
        }
        double want = Math.Atan2(gx, gy), turned = Turning(want, dt, 7), ahead = Math.Max(0, Math.Cos(want - heading));
        hurry = dash && d > 1.3;
        double top_ = Math.Min(dash ? 5 : 1.05, .4 + d * 3) * ahead * ahead;
        pace += Math.Max(-9 * dt, Math.Min((dash ? 6 : 4) * dt, top_ - pace));
        double go = Math.Min(d, pace * dt) / d;
        X += gx * go; Y += gy * go * Flat;
        return turned;
    }

    // 休息夠了，決定接下來做什麼
    void Choose(double size, double left, double top, double right, double bottom)
    {
        double p = dice.NextDouble();
        if (p < (Chases ? .72 : .8))
        {
            dash = p > (Chases ? .6 : .66); double far = size * (dash ? Between(5, 11) : Between(1.5, 6));
            for (int i = 0; i < 12; i++) // 找一個夠遠、又在桌面內的地方
            {
                double a = Between(-Math.PI, Math.PI); goalX = X + Math.Sin(a) * far; goalY = Y + Math.Cos(a) * far * Flat;
                double wantX = goalX, wantY = goalY; Clamp(ref goalX, ref goalY, size, left, top, right, bottom);
                if (Math.Abs(wantX - goalX) + Math.Abs(wantY - goalY) < size * .3) break;
            }
            face = double.NaN; pace = 0; idle = 0;
        }
        else if (Chases && p < .9) { Stay(Between(2, 6)); want = true; } // 追尾巴
        else if (p < (Chases ? .95 : .88)) { Stay(Between(2, 5)); Wheel(dice.Next(2) == 0 ? 120 : -120); }
        else { Stay(Between(2, 6)); if (lie <= 0) face = Between(-1.5, 1.5); }
    }
}
