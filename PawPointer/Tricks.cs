namespace PawPointer;

/// 閒著時的小動作：打噴嚏、刨地、咬住鼠標往後拖。都從站姿開始、回到站姿；有事要做時很快收尾
public partial class Brain
{
    public enum Trick { None, Chase, Sneeze, Dig, Bite }
    /// 有沒有這些小動作的圖
    public bool Tricks;
    Trick wish = Trick.Chase, trick, last; // 想做的；正在做的；上次做的
    double play, gait, laps, puff = 9, biteA, wait2; // 進入動作的程度；動作循環；要做幾次；打出噴嚏後經過多久；咬的方向；走去咬花了多久
    int sniff; double held; bool near, ending; // 噴嚏演到第幾步、這一步過了多久；正走到咬得到的地方；正在收尾
    /// 正彎著身或做小動作，要先收尾才能做別的
    bool Acting => bend > 0 || play > 0;
    bool Biting => trick == Trick.Bite && (near || play > 0);

    // 噴嚏的節奏：(第幾格, 停多久)。吸一口、再吸一口，停住，然後猛然打出來
    static readonly (int F, double S)[] achoo = [(0, .08), (1, .08), (2, .09), (3, .13), (2, .11), (3, .08), (4, .09), (5, .32), (6, .035), (7, .035), (8, .28), (9, .06), (10, .06), (11, .06), (12, .06), (13, .07)];

    /// Storybook 用：固定當作閒置了幾秒，也不會自己找事做；NaN = 平常
    public double Rested = double.NaN;
    /// 馬上想做某個動作(檢查與預覽用)
    public void Play(Trick t) { want = true; wish = t; }

    // 選一個和上次不同的；自由走動時不理會鼠標，所以不咬
    Trick Pick(bool mouse)
    {
        var all = new List<Trick>(4); if (Chases) all.Add(Trick.Chase); if (Tricks) { all.Add(Trick.Sneeze); all.Add(Trick.Dig); if (mouse) all.Add(Trick.Bite); }
        if (all.Count > 1) all.Remove(last);
        return last = all[dice.Next(all.Count)];
    }

    // 咬得到鼠標的位置：嘴剛好在點上(數字來自動作圖裡嘴的位置)
    void BiteSpot(double mx, double my, double size, out double x, out double y) { x = mx - .365 * size * Math.Sin(biteA); y = my - (.21 + .149 * Math.Cos(biteA)) * size; }

    /// stop：有別的事要做，立刻收尾；quick：點擊時收得更快
    void Perform(double dt, bool stop, bool quick)
    {
        puff += dt;
        if (!Tricks) { play = 0; near = false; trick = Trick.None; return; }
        bool ready = Act == Act.Stand && low == 0 && lie == 0 && curl == 0 && run == 0 && still > .15 && spell == 0 && Math.Abs(Math.Sin(sway * Wag)) < .15;
        if (stop) { ending = true; if (near) { near = false; trick = Trick.None; } }
        else if (want && wish > Trick.Chase && ready && !Acting)
        {
            want = false; trick = wish; ending = false; gait = held = wait2 = 0; sniff = 0;
            if (trick == Trick.Bite) { near = true; biteA = Math.Max(-7, Math.Min(7, Math.Round(heading * 12 / Math.PI))) * Math.PI / 12; } // 對齊圖的方向，嘴才會準
            else { play = 1e-6; laps = dice.Next(5, 9); }
        }
        else if (near)
        {
            idle = Math.Max(0, idle - dt);
            if ((wait2 += dt) > 3) { near = false; trick = Trick.None; } // 走不到就算了
            else if (ready && !going && Math.Abs(Math.IEEERemainder(heading - biteA, 2 * Math.PI)) < .03) { near = false; heading = biteA; play = 1e-6; laps = dice.Next(3, 6); }
        }
        if (play <= 0) return;
        idle = Math.Max(0, idle - dt); // 玩的時候不算閒置
        if (trick == Trick.Sneeze)
        {
            play = 1; held = ending ? Math.Min(held, .02) + dt : held + dt; bool before = achoo[sniff].F < 6;
            while (held >= (ending ? .02 : achoo[sniff].S))
            {
                held -= ending ? .02 : achoo[sniff].S; sniff += ending && before ? -1 : 1;
                if (sniff < 0 || sniff >= achoo.Length) { sniff = 0; play = 0; break; }
                if (achoo[sniff].F == 7) puff = 0;
            }
        }
        else
        {
            double round = 2 * Math.PI, one = trick == Trick.Dig ? .46 : 1.15; // 一個循環幾秒
            if (ending)
            {
                double to = Math.Round(gait / round) * round, most = dt * round / (quick ? .2 : .3); // 先回到循環的起點，再收回來
                if (Math.Abs(to - gait) > 1e-9) gait += Math.Max(-most, Math.Min(most, to - gait)); else { gait = 0; play = Math.Max(0, play - dt / (quick ? .1 : .16)); }
            }
            else if (gait >= laps * round) { gait = laps * round; play = Math.Max(0, play - dt / .28); }
            else if (play < 1) play = Math.Min(1, play + dt / .28);
            else gait = Math.Min(laps * round, gait + dt * round / one);
        }
        if (play > 0) return;
        if (trick == Trick.Bite) going = true; // 放棄了，退回平常的位置
        trick = Trick.None; phase = sway = 0; still = 1; fresh = after = 0; /* 慢慢轉身、慢慢起步 */ if (idle > SitAfter - 1.2) idle = SitAfter - 1.2; Act = Act.Stand;
    }
}
