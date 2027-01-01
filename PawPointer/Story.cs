using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
namespace PawPointer;

/// 一個動作的示範。Play 每一格呼叫一次，照真的操作移動鼠標或按鍵，動作由 Brain 接，所以和平常看到的完全一樣。
/// Seconds：操作要幾秒(之後等牠站好才重複)；Free：用自由走動的玩法；新增動作時在 All 加一行就會出現
public record Story(string Name, string How, Act Shows, double Seconds, Action<Stage> Play, bool Free = false)
{
    public static readonly Story[] All =
    [
        new("站著搖尾巴", "停下來的時候", Act.Stand, 3, _ => { }),
        new("走路", "慢慢移動鼠標", Act.Walk, 7, s => { double a = Math.Min(1, s.T / 6.5) * 2 * Math.PI; s.X = s.HomeX - 1.4 * Stage.Size * Math.Sin(a); s.Y = s.HomeY + 1.4 * Stage.Size * Brain.Flat * (1 - Math.Cos(a)); }), // 繞一圈，每個方向都看得到
        new("跑步", "快速移動鼠標", Act.Walk, 3.5, s => { if (s.T < 2) s.X -= 10 * Stage.Size * s.Dt; }),
        new("左掌拍地", "按左鍵", Act.Swat, 1.5, s => Click(s, 0)),
        new("右掌拍地", "按右鍵", Act.Swat, 1.5, s => Click(s, 1)),
        new("雙掌拍地", "按中鍵", Act.Swat, 1.5, s => Click(s, 2)),
        new("壓著鼠標走", "按住拖曳", Act.Hold, 3.5, s => { if (s.At(.4)) s.Pet.Down(s.X, s.Y, 0); if (s.T is > .5 and < 2.5) s.X -= 1.3 * Stage.Size * s.Dt; if (s.At(2.6)) s.Pet.Up(0); }),
        new("翻滾", "滾輪，方向跟著滾輪", Act.Roll, 4, s => { if (s.At(.4)) s.Pet.Wheel(-120); if (s.At(2.3)) s.Pet.Wheel(120); }),
        new("坐下", "停下來 5 秒", Act.Sit, 4.2, s => s.Pet.Rested = s.T is > .4 and < 4 ? 6 : 0),
        new("躺下睡覺", "停下來 15 秒", Act.Sleep, 8.2, s => s.Pet.Rested = s.T is > .4 and < 8 ? 16 : 0),
        new("頭暈", "快速左右搖晃約 2 秒", Act.Dizzy, 3.2, s => s.X = s.HomeX + (s.T is > .4 and < 3 ? .42 * Stage.Size * Math.Sin((s.T - .4) * 26) : 0)),
        new("被抱起來", "自由走動時按住拖動", Act.Carry, 3.2, s => { Lift(s, 3); if (s.T is > 1.2 and < 2.7) s.X = s.HomeX + .3 * Stage.Size * Math.Sin((s.T - 1.2) / 1.5 * 2 * Math.PI); }, true),
        new("抱著搖到頭暈", "自由走動時抱著左右搖晃約 2 秒", Act.Carry, 5.2, s => { Lift(s, 5); if (s.T is > 1.2 and < 3.9) s.X = s.HomeX + .42 * Stage.Size * Math.Sin((s.T - 1.2) * 26); else if (s.At(3.9)) s.X = s.HomeX; }, true),
        new("打噴嚏", "閒著時偶爾出現", Act.Sneeze, 2.5, s => Trick(s, Brain.Trick.Sneeze)),
        new("刨地", "閒著時偶爾出現", Act.Dig, 2.5, s => Trick(s, Brain.Trick.Dig)),
        new("咬鼠標", "跟著鼠標、閒著時偶爾出現", Act.Bite, 4.5, s => Trick(s, Brain.Trick.Bite)),
        new("追尾巴", "閒著時偶爾出現", Act.Chase, 2.5, s => Trick(s, Brain.Trick.Chase)),
        new("追尾巴追到頭暈", "追尾巴時偶爾出現", Act.Chase, 2.5, s => { s.Pet.Giddy = 1; Trick(s, Brain.Trick.Chase); }),
    ];
    /// 這隻動物會做的動作；沒有那組圖的不列出來
    public static Story[] For(Sprites art) => Array.FindAll(All, s => s.Shows switch { Act.Chase => art.Chases, Act.Sneeze or Act.Dig or Act.Bite => art.Tricks, _ => true });

    static void Click(Stage s, int button) { if (s.At(.4)) s.Pet.Down(s.X, s.Y, button); if (s.At(.5)) s.Pet.Up(button); }
    static void Trick(Stage s, Brain.Trick t) { if (s.At(.4)) s.Pet.Play(t); }
    // 按住、抬高、放回原處
    static void Lift(Stage s, double end)
    {
        if (s.At(.4)) s.Pet.Press(s.X, s.Y); if (s.At(end)) s.Pet.Release();
        double up = Math.Max(0, Math.Min(1, Math.Min((s.T - .5) / .6, (end - s.T) / .5))); s.Y = s.HomeY - .2 * Stage.Size * up * up * (3 - 2 * up);
    }
}

/// 示範用的動物和看不見的滑鼠。做完停一下，再從頭示範
public class Stage
{
    public const double Size = 90, Pause = 2;
    public readonly Brain Pet; public readonly Story Story;
    public double X = 5000, Y = 5000, HomeX, HomeY, T, Dt; public int Rounds;
    double before, rest; // rest：做完後站好多久了
    public Stage(Story story, Sprites art)
    {
        Story = story; Pet = new(3) { Rested = 0, Tricks = art.Tricks, Chases = art.Chases };
        for (int i = 0; i < 60; i++) Move(1 / 60.0);
        if (story.Free) { X = Pet.X; Y = Pet.Y; }
        HomeX = X; HomeY = Y;
    }
    /// 剛好經過這個時刻，每一輪只有一次
    public bool At(double t) => before < t && T >= t;
    public void Step(double dt)
    {
        Dt = dt; before = T; T += dt;
        rest = T > Story.Seconds && Pet.Pose is { Act: Act.Stand, Low: < 0, Lie: < 0 } ? rest + dt : 0;
        if (rest > Pause) { before = T = rest = 0; Rounds++; if (!Story.Free) { HomeX = X; HomeY = Y; } }
        Story.Play(this); Move(dt);
    }
    void Move(double dt) { if (Story.Free) Pet.Roam(dt, X, Y, Size, 0, 0, 1e4, 1e4); else Pet.Step(dt, X, Y, Size, -1e9, -1e9, 1e9, 1e9); }
}

/// Storybook：一個一個看每隻動物會做的動作。只有測試版有，和設定視窗一樣是獨立程序，關掉後不占記憶體
public class StoryWindow : Window
{
    const double Side = 300;
    internal readonly PetView view = new() { Width = Side, Height = Side };
    internal readonly Ellipse dot = new() { Width = 34, Height = 34, Fill = Brushes.DarkSlateGray, Stroke = Brushes.White, StrokeThickness = 8 };
    internal readonly TextBlock name = Text(20, true), how = Text(13), soon = Text(16);
    internal readonly WrapPanel kinds = new() { HorizontalAlignment = HorizontalAlignment.Center }, pets = new() { HorizontalAlignment = HorizontalAlignment.Center, MinHeight = 44 };
    internal readonly Button back, next;
    readonly DispatcherTimer anim = new() { Interval = TimeSpan.FromMilliseconds(16) }; readonly Stopwatch clock = Stopwatch.StartNew(); double last;
    readonly TranslateTransform lifted = new();
    internal Story[] list = []; internal int at; internal Stage? stage;

    static TextBlock Text(double size, bool bold = false) => new() { FontSize = size, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

    public static void Open()
    {
        using var mutex = new Mutex(true, Names.Story, out bool first);
        if (!first) { nint w = Native.FindWindow(null, Names.Story); if (w != 0) { Native.ShowWindow(w, 9); Native.SetForegroundWindow(w); } return; }
        var win = new StoryWindow(); if (Names.Test) { win.ShowActivated = false; win.WindowStartupLocation = WindowStartupLocation.Manual; win.Left = -9000; } // 檢查時不打擾使用者
        new Application().Run(win);
    }

    public StoryWindow()
    {
        Title = Names.Story; Width = 520; Height = 610; MinWidth = 420; MinHeight = 560; WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true;
        Background = new SolidColorBrush(Color.FromRgb(0xDC, 0xE8, 0xE3)); Foreground = new SolidColorBrush(Color.FromRgb(0x1E, 0x34, 0x32)); FontFamily = new("Microsoft JhengHei UI"); FontSize = 15;
        Resources = (ResourceDictionary)Application.LoadComponent(new Uri("/PawPointer;component/Styles.xaml", UriKind.Relative));
        foreach (var k in Animal.Kinds) Pill(kinds, k, "kind", true, () => Kind(k));

        Button Arrow(string text, string label, int way) { var b = new Button { Content = text, Style = (Style)Resources["Btn"], FontSize = 18, Width = 64 }; System.Windows.Automation.AutomationProperties.SetName(b, label); b.Click += (_, _) => Go(way); return b; }
        back = Arrow("◀", "上一個動作", -1); next = Arrow("▶", "下一個動作", 1); how.Foreground = new SolidColorBrush(Color.FromRgb(0x4A, 0x66, 0x62));
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(name); words.Children.Add(how);
        var bar = new DockPanel { Margin = new Thickness(0, 14, 0, 0) }; DockPanel.SetDock(back, Dock.Left); DockPanel.SetDock(next, Dock.Right); bar.Children.Add(back); bar.Children.Add(next); bar.Children.Add(words);

        view.RenderTransform = lifted; var layer = new Canvas { Width = Side, Height = Side }; layer.Children.Add(view); layer.Children.Add(dot);
        var box = new Grid { ClipToBounds = true }; box.Children.Add(layer); box.Children.Add(soon);
        var show = new Border { Background = new SolidColorBrush(Color.FromRgb(0xF3, 0xF8, 0xF5)), CornerRadius = new(16), Padding = new(8), Child = box };

        var all = new DockPanel { Margin = new Thickness(18) }; foreach (var top in new[] { kinds, pets }) { DockPanel.SetDock(top, Dock.Top); all.Children.Add(top); }
        DockPanel.SetDock(bar, Dock.Bottom); all.Children.Add(bar); all.Children.Add(show); Content = all;

        PreviewKeyDown += (_, e) => { if (e.Key is Key.Left or Key.Right) { Go(e.Key == Key.Left ? -1 : 1); e.Handled = true; } else if (e.Key == Key.Escape) Close(); };
        anim.Tick += (_, _) => { double now = clock.Elapsed.TotalSeconds, dt = Math.Min(.05, now - last); last = now; if (WindowState != WindowState.Minimized) Tick(dt); }; anim.Start();
        ((RadioButton)kinds.Children[0]).IsChecked = true;
    }

    void Pill(Panel to, string text, string group, bool can, Action pick)
    {
        var r = new RadioButton { Content = text, GroupName = group, Style = (Style)Resources["Pill"], IsEnabled = can, Opacity = can ? 1 : .5 };
        r.Checked += (_, _) => pick(); to.Children.Add(r);
    }

    void Kind(string kind)
    {
        pets.Children.Clear(); stage = null; var all = Array.FindAll(Animal.All, a => a.Kind == kind);
        foreach (var a in all) Pill(pets, Store.Has(a) ? a.Name : a.Name + "（在家裡）", "pet", Store.Has(a), () => { view.Animal = a; list = Story.For(view.Art!); Show(Math.Max(0, Array.FindIndex(list, s => s.Name == name.Text))); });
        var mine = Settings.Load().Animal; int i = Array.FindIndex(all, a => a == mine && Store.Has(a)); if (i < 0) i = Array.FindIndex(all, Store.Has);
        bool any = i >= 0; view.Visibility = dot.Visibility = any ? Visibility.Visible : Visibility.Hidden; back.IsEnabled = next.IsEnabled = any; back.Opacity = next.Opacity = any ? 1 : .4;
        soon.Text = any ? "" : all.Length > 0 ? "還沒接來任何一隻，請先到設定接牠來。" : $"「{kind}」還沒有推出，之後會加進來。";
        if (any) ((RadioButton)pets.Children[i]).IsChecked = true; else name.Text = how.Text = "";
    }

    void Go(int way) { if (stage != null) Show((at + way + list.Length) % list.Length); }
    void Show(int i) { at = i; var s = list[i]; name.Text = s.Name; how.Text = $"{s.How}　{i + 1} / {list.Length}"; stage = new(s, view.Art!); Tick(0); }

    internal void Tick(double dt)
    {
        if (stage == null) return;
        if (dt > 0) stage.Step(dt); var p = stage.Pet.Pose; view.Show(p, stage.Pet.FaceRight); const double k = Side / Stage.Size;
        lifted.X = stage.Story.Free ? (stage.Pet.X - stage.HomeX) * k : 0; lifted.Y = stage.Story.Free ? (stage.Pet.Y - stage.HomeY) * k : 0;
        double x = stage.Story.Free ? (stage.X - stage.HomeX) * k + Side / 2 : p.DotX * Side / 200, y = stage.Story.Free ? (stage.Y - stage.HomeY) * k + Side / 2 : p.DotY * Side / 200;
        Canvas.SetLeft(dot, x - dot.Width / 2); Canvas.SetTop(dot, y - dot.Height / 2); dot.Visibility = stage.Story.Free ? Visibility.Hidden : Visibility.Visible;
    }
}
