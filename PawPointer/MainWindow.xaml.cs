using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace PawPointer;

/// 顯示一隻動物的控制項
public unsafe class PetView : FrameworkElement
{
    public Pet Pet = Pet.All[0];
    Pose pose = new(Act.Sit, 1);
    public bool Outline = true;
    static readonly Gfx.Renderer big = new(), small = new();
    WriteableBitmap? bmp;
    public void Show(Pet pet, Pose p) { Pet = pet; pose = p; InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc)
    {
        double side = Math.Min(ActualWidth, ActualHeight), k = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int n = (int)Math.Round(side * k);
        if (n <= 0) return;
        if (bmp?.PixelWidth != n) bmp = new WriteableBitmap(n, n, 96, 96, PixelFormats.Pbgra32, null);
        bmp.Lock();
        (side > 130 ? big : small).Draw((uint*)bmp.BackBuffer, n, Pet, pose, Outline);
        bmp.AddDirtyRect(new Int32Rect(0, 0, n, n));
        bmp.Unlock();
        dc.DrawImage(bmp, new Rect((ActualWidth - side) / 2, (ActualHeight - side) / 2, side, side));
    }
}

/// 設定視窗。獨立程序，關閉後記憶體全部還給系統；透過視窗訊息通知常駐程式。
public partial class MainWindow : Window
{
    readonly Settings cfg = Settings.Load();
    readonly DispatcherTimer anim = new() { Interval = TimeSpan.FromMilliseconds(33) }, poll = new() { Interval = TimeSpan.FromMilliseconds(400) };
    readonly List<(RadioButton Card, PetView View, Pet Pet)> cards = [];
    readonly DateTime start = DateTime.Now;
    readonly bool ready;
    int missing;

    public static void Open()
    {
        using var mutex = new Mutex(true, "PawPointer.Settings", out bool first);
        if (!first)
        {
            nint w = Native.FindWindow(null, "爪爪鼠標設定");
            if (w != 0) { Native.ShowWindow(w, 9); Native.SetForegroundWindow(w); }
            return;
        }
        var win = new MainWindow();
        win.poll.Tick += (_, _) => win.Sync();
        win.poll.Start();
        new Application().Run(win);
    }

    public MainWindow()
    {
        InitializeComponent();
        foreach (var g in new[] { "全部" }.Concat(Pet.All.Select(p => p.Group).Distinct()))
        {
            var r = new RadioButton { Content = g, Style = (Style)Resources["Pill"], GroupName = "filter", IsChecked = g == "全部" };
            r.Checked += (_, _) => { foreach (var c in cards) c.Card.Visibility = g == "全部" || c.Pet.Group == g ? Visibility.Visible : Visibility.Collapsed; };
            Filters.Children.Add(r);
        }
        foreach (var p in Pet.All)
        {
            var v = new PetView { Pet = p, Width = 112, Height = 112 };
            var s = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            s.Children.Add(v);
            s.Children.Add(new TextBlock { Text = p.Name, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) });
            var c = new RadioButton { Content = s, Style = (Style)Resources["Card"], GroupName = "pet", IsChecked = p.Id == cfg.Pet };
            System.Windows.Automation.AutomationProperties.SetName(c, p.Name);
            c.Checked += (_, _) => { cfg.Pet = p.Id; Changed(); };
            c.MouseLeave += (_, _) => v.Show(p, new Pose(Act.Sit, 1));
            Cards.Children.Add(c); cards.Add((c, v, p));
        }
        foreach (var (m, text) in new[] { (Marker.Paw, "腳印"), (Marker.Dot, "圓點"), (Marker.Original, "原本鼠標") })
        {
            var r = new RadioButton { Content = text, FontSize = 13, Style = (Style)Resources["Pill"], Background = new SolidColorBrush(Color.FromRgb(0xDC, 0xE8, 0xE3)), GroupName = "marker", IsChecked = m == cfg.Marker };
            r.Checked += (_, _) => { cfg.Marker = m; Changed(); };
            Markers.Children.Add(r);
        }
        SizeBar.Value = cfg.Size; OutlineBox.IsChecked = cfg.Outline;
        anim.Tick += (_, _) => Animate();
        // 視窗不在最前面時停止預覽動畫，省電
        Activated += (_, _) => anim.Start();
        Deactivated += (_, _) => anim.Stop();
        ready = true; ShowConfig(); ShowState(7);
    }

    static nint Pet_ => Native.FindWindow(Resident.ClassName, null);

    void ShowConfig()
    {
        var p = Pet.Find(cfg.Pet);
        PetName.Text = p.Name; SizeText.Text = $"{cfg.Size:0} px";
        Preview.Outline = cfg.Outline; Preview.Show(p, new Pose(Act.Sit, 1));
    }

    void Changed()
    {
        if (!ready) return;
        ShowConfig(); cfg.Save();
        Native.PostMessage(Pet_, Resident.MsgReload, 0, 0);
    }

    // 常駐程式可能從快速鍵或系統匣切換，因此定時同步狀態
    void Sync()
    {
        int state = (int)Native.SendMessage(Pet_, Resident.MsgState, 0, 0);
        if (state != 0) { missing = 0; ShowState(state); }
        else if (++missing > 12) Close(); // 常駐程式已結束
    }

    void ShowState(int s)
    {
        Toggle.Content = (s & 1) != 0 ? "暫停" : "開始";
        Hint.Text = (s & 2) != 0 ? "隨時按 Ctrl + Alt + P 開始或暫停。關閉這個視窗後，動物會繼續陪你；要再開啟設定，請點兩下右下角的系統匣圖示。" : "Ctrl + Alt + P 已被其他程式使用，請用這個按鈕或右下角的系統匣圖示切換。";
    }

    void Animate()
    {
        double t = (DateTime.Now - start).TotalSeconds;
        // 預覽輪流示範每個動作
        int i = (int)(t / 2.5) % 8; double q = t % 2.5;
        Preview.Show(Preview.Pet, Demo((Act)i, t, q));
        foreach (var c in cards) if (c.Card.IsMouseOver) c.View.Show(c.Pet, new Pose(Act.Walk, t, t * 10, 0, 0, (1 - Math.Cos(t)) * Math.PI / 2));
    }

    // 拍地依序示範左掌、右掌、雙掌
    static Pose Demo(Act a, double t, double q)
    {
        double beat = q % .8; int paw = Math.Min(2, (int)(q / .8));
        double hit = (beat - Brain.Contact) / .2;
        return new Pose(a, t, t * 9, a == Act.Swat ? Math.Min(1, beat / Brain.SlapTime) : 0, q * 300, a == Act.Walk ? q / 2.5 * Math.PI : .86, paw, a == Act.Swat && hit is > 0 and < 1 ? hit : 0);
    }

    void OnToggle(object s, RoutedEventArgs e) { Native.PostMessage(Pet_, Resident.MsgToggle, 0, 0); Sync(); }
    void OnQuit(object s, RoutedEventArgs e) { Native.PostMessage(Pet_, Resident.MsgQuit, 0, 0); Close(); }
    void OnOutline(object s, RoutedEventArgs e) { cfg.Outline = OutlineBox.IsChecked == true; Changed(); }
    void OnSize(object s, RoutedPropertyChangedEventArgs<double> e) { if (ready) { cfg.Size = e.NewValue; Changed(); } }
}
