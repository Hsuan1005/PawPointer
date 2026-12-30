namespace PawPointer;

/// 頭暈：原地踉蹌 → 閉眼跌坐 → 眼睛打轉、同時冒出星星，越晃越慢 → 閉眼甩甩頭清醒 → 睜眼起身。
/// 每一段都從前一段結束時的姿勢接下去；抱著時的頭暈在 Roam.cs，放下後接到這裡的「眼睛打轉」
public partial class Brain
{
    enum Spell { None, Stagger, Sink, Spin, Recover, Rise }
    const double Still = .25; // 晃頭晃到這裡時，頭和坐著時的位置相同，從這裡開始和結束
    const double Shut = .85;  // 閉眼甩頭多久
    const double Fall = .15;  // 跌坐多久
    Spell spell;
    double dizzy, reel;       // 還要暈幾秒；這一段經過多久
    double beat, until;       // 晃頭晃了幾圈；要晃到第幾圈
    double lean, rock, rocking; // 左右搖晃的幅度、目前角度、經過時間
    double glow, after = 9;   // 星星的濃淡；恢復後經過多久
    double vx, vy;            // 頭暈前移動的速度，用來順順地停下
    double thud = 9, toss;    // 跌坐後經過多久，身體會壓扁再彈回；甩頭甩到哪一邊(-1..1)
    double Bounce => thud < .5 ? 1 - .2 * Math.Sin(thud * 20) * Math.Exp(-thud * 9) * Math.Min(1, (.5 - thud) * 10) : 1;
    /// 頭暈的過程中，或星星還沒消失，需要一直更新
    public bool Reeling => spell > 0 || glow > 0;
    bool Closed => spell == Spell.Sink || spell == Spell.Recover && reel < Shut;

    // 搖太久了
    void Faint()
    {
        if (lift > 0) { daze = DizzyTime; return; } // 抱著時由 Lift 處理
        dizzy = DizzyTime;
        if (spell == Spell.Spin) until = Math.Ceiling(beat - Still) + Still + 2; // 已經在暈，多晃幾圈
        if (spell is not (Spell.None or Spell.Rise)) return;
        if (spell == Spell.None)
        {
            lean = rock = rocking = 0; double v = Math.Sqrt(vx * vx + vy * vy), most = lastSize * 1.5;
            if (v > most) { vx *= most / v; vy *= most / v; }
        }
        else vx = vy = 0;
        spell = Spell.Stagger; reel = 0;
    }
    double lastSize = 90;

    // 坐著，眼睛開始打轉
    void Swoon(double seconds) { spell = Spell.Spin; dizzy = seconds; beat = Still; until = Still + Math.Max(1, Math.Round(seconds * 1.05)); low = 1; }

    // 每一格呼叫一次，傳回轉身轉了多少。gx,gy：鼠標的方向，恢復後不必轉身就直接坐著休息
    double Reel(double dt, double size, double gx, double gy)
    {
        double most = 0, wiggle = 0, turned = 0; toss = 0; thud += dt; roll = 0; hurry = false; reel += dt;
        switch (spell)
        {
            case Spell.Stagger: // 先把正在做的動作做完，同時在原地左右踉蹌，轉到坐下的方向
                bool busy = curl > 0 || slap >= 0 || bend > 0 || lie > 0 || low > 0; if (busy) reel = 0;
                if (Held) { if (!busy && lean <= 0) { daze = dizzy; spell = Spell.None; } break; } // 還沒坐下就被抱起來，抱著繼續暈
                double slow = Math.Exp(-dt * 18);
                vx *= slow; vy *= slow; X += vx * dt; Y += vy * dt;
                if (bend <= 0 && lie <= 0) turned = Turning(FaceRight ? Math.PI / 4 : -Math.PI / 4, dt, 9 * Math.Min(1, reel / .2));
                if (busy) break;
                most = 7; if (reel < .55) { still = 0; phase += dt * 13 * Math.Cos(reel * 10); break; } // 腳來回踩，站不穩
                double rest = Math.PI - (phase - Math.Floor(phase / Math.PI) * Math.PI); // 把這一步踩完
                if (Act == Act.Walk && rest > .02 && rest < Math.PI - .02) { still = 0; phase += Math.Min(rest, dt * 24); }
                else if (Act == Act.Walk) still = 1; // 踩完就倒，不再站定
                else if (Act == Act.Stand && run == 0 && Math.Abs(Turn - Math.PI / 4) < .1) { spell = Spell.Sink; reel = 0; }
                break;
            case Spell.Sink: most = 4; wiggle = 9 * Math.Min(1, reel * reel / Fall / Fall); /* 往後倒 */ if (Act == Act.Sit && low >= 1) { Swoon(dizzy); thud = 0; wiggle = 9; } break;
            case Spell.Spin:
                dizzy = Math.Max(0, dizzy - dt); if (thud < .8) wiggle = 9 * Math.Exp(-thud * 7) * Math.Cos(thud * 10) * Math.Min(1, (.8 - thud) * 5); most = Held || dizzy < .5 ? 0 : 5;
                double mark = Math.Ceiling(beat - Still - 1e-6) + Still; // 下一次晃到可以接的位置
                if (Held) // 等晃到中間再抱起來，圖才接得上
                {
                    beat = Math.Min(mark, beat + dt * 2.2); until = Math.Max(until, mark);
                    if (beat < mark || lean > 0) break;
                    daze = Math.Max(dizzy, .6); woozy = true; dizzy = 0; spell = Spell.None; low = 1; Act = Act.Sit; heading = FaceRight ? Math.PI / 4 : -Math.PI / 4;
                    break;
                }
                beat += (until - beat) * Math.Min(1, 1.2 * dt / (dizzy + dt)); // 越晃越慢，時間到時剛好停在中間
                if (dizzy <= 0) { beat = until; spell = Spell.Recover; reel = 0; heading = FaceRight ? Math.PI / 4 : -Math.PI / 4; }
                break;
            case Spell.Recover:
                if (reel < Shut) { double p = reel / Shut, much = Ease(Math.Min(1, Math.Min(p / .2, (1 - p) / .4))); toss = much * Math.Sin(p * 6 * Math.PI); wiggle = -2 * much * Math.Sin(p * 6 * Math.PI - .8); break; } // 來回甩三下，越甩越小
                if (dizzy > 0) { Swoon(dizzy); break; } // 又被搖了
                if (Held) { spell = Spell.None; break; }
                if (reel < Shut + .28) break;
                if (free || !going && !down && Math.Abs(Math.IEEERemainder(Math.Atan2(gx, gy) - heading, 2 * Math.PI)) < .1) { spell = Spell.None; idle = Math.Max(idle, SitAfter + .01); }
                else spell = Spell.Rise;
                break;
            case Spell.Rise: if (low <= 0) { spell = Spell.None; after = fresh = 0; } break;
        }
        double change = dt * (Held ? 60 : 16); lean += Math.Max(-change, Math.Min(change, most - lean));
        rocking += dt * (spell == Spell.Stagger ? 1.7 : 1); rock = spell == Spell.None ? 0 : lean * Math.Sin(rocking * 7) + wiggle;
        return turned;
    }

    // 星星和打轉的眼睛同時出現、同時消失
    void Glow(double dt)
    {
        bool on = lift > 0 ? woozy && (daze > 0 || !Held || Math.PI - (phase - Math.Floor(phase / Math.PI) * Math.PI) > 1.4) : spell == Spell.Spin && (dizzy > .12 || Held);
        glow = on ? Math.Min(1, glow + dt / .1) : Math.Max(0, glow - dt / .12);
    }
}
