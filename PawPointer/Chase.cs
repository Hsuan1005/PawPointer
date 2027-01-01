namespace PawPointer;

/// 追尾巴：閒著時彎身繞圈圈。彎身的程度(bend)和面向各自平順變化，每個面向都有從站直到彎身的圖，所以隨時都能停下來
public partial class Brain
{
    /// 這種動物會不會追尾巴(有沒有這組圖)
    public bool Chases;
    /// 追完會把自己轉暈的機率
    public double Giddy;
    const double Dash = 7.2; // 最快每秒轉多少弧度
    double bend, whirl, left, plan = -1; // 彎身程度；轉速；還要轉多少；這次閒置到第幾秒時要追(-1 = 還沒決定)
    double fresh = 1; // 站直後經過多久；一開始轉身慢一點，才不會突然甩過去
    bool want, chasing, toLeft, giddy; // 想追(先站起來)；正在追；往牠的左邊轉；這次會轉到頭暈

    /// 馬上想追(檢查與預覽用)
    public void Play() => Play(Trick.Chase);

    /// 跟著鼠標時：每次停下來最多玩一次(追尾巴或其他小動作)，有時站著就玩，有時坐一陣子才起來玩
    void Bored()
    {
        if (Rested >= 0) { idle = Rested; return; }
        if (idle < .5) { plan = -1; want = false; return; }
        if (!Chases && !Tricks || chasing || want || near || Acting) return;
        if (plan < 0) { double p = dice.NextDouble(); plan = p < (Tricks ? .45 : .3) ? Between(2, 4) : p < (Tricks ? .85 : .65) ? Between(8, 12) : 1e9; }
        if (idle >= plan && idle < NapAfter - 1) { Play(Pick(true)); plan = 1e9; }
    }

    /// stop：有別的事要做，立刻收尾
    void Chase(double dt, bool stop, bool quick)
    {
        fresh = bend > 0 ? 0 : Math.Min(1, fresh + dt);
        if (stop) want = chasing = false;
        if (!Chases) { bend = 0; chasing = false; if (wish == Trick.Chase) want = false; return; }
        if (want && wish == Trick.Chase && play <= 0 && Act == Act.Stand && low == 0 && lie == 0 && curl == 0 && run == 0 && still > .15 && Math.Abs(Math.Sin(sway * Wag)) < .15)
        {
            want = false; chasing = true; bend = 1e-6; whirl = 0; toLeft = !FaceRight; // 往哪邊轉看面向，開始和結束的圖才會和站著時一模一樣
            left = 2 * Math.PI * dice.Next(2, 5); giddy = Giddy > 0 && dice.NextDouble() < Giddy; if (giddy) left = 2 * Math.PI * dice.Next(4, 6); // 轉太多圈
        }
        if (bend <= 0) return;
        idle = Math.Max(0, idle - dt); // 玩的時候不算閒置
        if (chasing)
        {
            whirl = Math.Min(Math.Min(Dash, whirl + dt * 9), Math.Max(.7, Math.Sqrt(2 * 8 * left))); // 慢慢加速，剩沒多少時減速
            double turn = Math.Min(left, whirl * dt); left -= turn; heading += toLeft ? turn : -turn;
            bend = left > 1.25 ? Math.Min(1, bend + dt / .55) : Math.Max(0, bend - dt / .5);
            if (giddy && left < 1.6) { giddy = false; vx = vy = 0; Faint(); } // 還沒站穩就暈了，接到 Dizzy.cs
            if (bend <= 0 && left > 0) bend = 1e-6; // 轉回原來的面向才算結束
        }
        else
        {
            whirl *= Math.Exp(-dt * 10); heading += (toLeft ? whirl : -whirl) * dt; bend = Math.Max(0, bend - dt / (quick ? .14 : .22));
        }
        heading = Math.Atan2(Math.Sin(heading), Math.Cos(heading));
        FaceRight = bend > 0 ? !toLeft : heading > 0;
        if (bend > 0) return;
        chasing = false; phase = sway = 0; still = 1; if (idle > SitAfter - 1.2) idle = SitAfter - 1.2; Act = Act.Stand; // 站好喘口氣再坐下
    }
}
