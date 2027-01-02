using PawPointer.Gfx;
namespace PawPointer;

/// 一隻跟著鼠標的動物：算動作、決定要不要重畫、把圖畫進 Pixels。不碰任何系統功能，所以在 Windows 上也能檢查。
/// 座標以螢幕左上角為原點、往下為正，單位是 Mac 的「點」；Scale 是一點有幾個像素(Retina 為 2)
public sealed unsafe class Pet
{
    public const double Size = 90;
    public readonly Brain Brain;
    public uint[] Pixels = []; public int N; // 已乘透明度的 BGRA
    public double X, Y; // 圖的左上角
    public bool Fast = true;
    public int Draws;
    readonly Renderer art;
    double last = double.NaN, lastDraw = double.MinValue;
    int drawnFrame = -1; Act drawnAct; bool drawnRight;

    public Pet(Animal animal, int? seed = null) { art = new(animal); Brain = seed is { } s ? new(s) : new(); }

    /// 往前算一步，傳回要不要更新畫面上的圖
    public bool Step(double now, double mx, double my, double left, double top, double right, double bottom, double scale)
    {
        double dt = double.IsNaN(last) ? 1 / 60.0 : now - last;
        if (dt < .004) return false;
        last = now;
        Brain.Mark = 16; // Mac 保留原本的箭頭，往右下延伸，要多留一點空隙
        Brain.Chases = art.Art.Chases; Brain.Tricks = art.Art.Tricks; Brain.Giddy = .35;
        Brain.Step(dt, mx, my, Size, left, top, right, bottom);
        var act = Brain.Act; var pose = Brain.Pose;
        Fast = Brain.Busy || act is not (Act.Stand or Act.Sit or Act.Sleep) || pose.Low >= 0 || pose.Lie >= 0;
        X = Math.Round((Brain.X - Size / 2) * scale) / scale; Y = Math.Round((Brain.Y - Size / 2) * scale) / scale; // 對齊像素才不會糊

        // 換到下一格圖就重畫；特效和睡覺的呼吸另外定時畫
        int n = (int)Math.Round(Size * scale), frame = art.Art.Frame(PetArt.Mirror(pose, Brain.FaceRight));
        double gap = Brain.Reeling || act is Act.Swat or Act.Dizzy or Act.Carry or Act.Sneeze or Act.Dig ? .015 : act == Act.Sleep ? .12 : 9;
        if (n == N && frame == drawnFrame && act == drawnAct && Brain.FaceRight == drawnRight && now - lastDraw < gap) return false;
        if (n != N) { N = n; Pixels = new uint[n * n]; }
        fixed (uint* p = Pixels) art.Draw(p, n, pose, true, Brain.FaceRight);
        lastDraw = now; drawnFrame = frame; drawnAct = act; drawnRight = Brain.FaceRight;
        if (++Draws % 60 == 0) GC.Collect(0); // 主動清掉繪圖暫存，不讓它累積
        return true;
    }

    /// 過多久再算下一步：有動作時每秒 60 次，站著坐著時睡到尾巴該換下一張圖
    public double Wait => Fast ? 1 / 60.0 : Brain.Act is Act.Stand or Act.Sit ? Math.Clamp(art.Art.Next(Brain.Pose), .01, .066) : .066;
}
