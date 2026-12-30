using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace PawPointer;

/// 顯示動物的控制項。還沒下載的動物先顯示小圖
public unsafe class PetView : FrameworkElement
{
    Pose pose = new(Act.Sit, 1);
    public bool Outline = true;
    Gfx.Renderer? art; Animal? animal; ImageSource? thumb; public bool Moving => thumb == null && art != null;
    public Animal? Animal
    {
        get => animal;
        set
        {
            if (value == null) return; animal = value; thumb = null;
            if (!Store.Has(value)) thumb = Thumb(value); else if (art == null) art = new(value); else art.Use(value);
            InvalidateVisual();
        }
    }
    public static ImageSource Thumb(Animal a)
    {
        using var s = typeof(PetView).Assembly.GetManifestResourceStream(a.Id + ".png")!;
        return BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    }
    WriteableBitmap? bmp;
    public void Show(Pose p) { pose = p; InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc)
    {
        double side = Math.Min(ActualWidth, ActualHeight), k = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int n = (int)Math.Round(side * k);
        if (thumb != null) { dc.DrawImage(thumb, new Rect((ActualWidth - side) / 2, (ActualHeight - side) / 2, side, side)); return; }
        if (n <= 0 || art == null) return;
        if (bmp?.PixelWidth != n) bmp = new WriteableBitmap(n, n, 96, 96, PixelFormats.Pbgra32, null);
        bmp.Lock();
        art.Draw((uint*)bmp.BackBuffer, n, pose, Outline);
        bmp.AddDirtyRect(new Int32Rect(0, 0, n, n));
        bmp.Unlock();
        dc.DrawImage(bmp, new Rect((ActualWidth - side) / 2, (ActualHeight - side) / 2, side, side));
    }
}

/// 設定視窗。獨立程序，關閉後記憶體全部還給系統；透過視窗訊息通知常駐程式。
public partial class MainWindow : Window
{
    readonly Settings cfg = Settings.Load();
    readonly DispatcherTimer anim = new() { Interval = TimeSpan.FromMilliseconds(16) }, poll = new() { Interval = TimeSpan.FromMilliseconds(400) };
    readonly DateTime start = DateTime.Now;
    readonly bool ready;
    readonly Dictionary<Animal, TextBlock> notes = []; // 卡片上的「尚未下載」
    System.Diagnostics.Process? checking; int missing;

    public static void Open()
    {
        using var mutex = new Mutex(true, "PawPointer.Settings", out bool first);
        if (!first)
        {
            nint w = Native.FindWindow(null, "爪爪鼠標設定");
            if (w != 0) { Native.ShowWindow(w, 9); Native.SetForegroundWindow(w); }
            return;
        }
        Startup.Repair();
        var win = new MainWindow();
        win.poll.Tick += (_, _) => win.Sync();
        win.poll.Start();
        new Application().Run(win);
    }

    public MainWindow()
    {
        InitializeComponent();
        foreach (var a in Animal.All)
        {
            var box = new StackPanel(); // 名稱在下、坐著的樣子在上
            box.Children.Add(new Image { Source = PetView.Thumb(a), Width = 176, Height = 176, Margin = new Thickness(-24, -38, -24, -22) });
            box.Children.Add(new TextBlock { Text = a.Name, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
            var note = notes[a] = new TextBlock { Text = "尚未下載", FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(0x4A, 0x66, 0x62)), HorizontalAlignment = HorizontalAlignment.Center }; box.Children.Add(note);
            var card = new RadioButton { Content = box, Style = (Style)Resources["Card"], GroupName = "animal", IsChecked = a == cfg.Animal && !cfg.Fresh };
            System.Windows.Automation.AutomationProperties.SetName(card, a.Name);
            card.Checked += (_, _) => { cfg.Animal = a; Changed(); };
            Cards.Children.Add(card);
        }
        foreach (var (free, text) in new[] { (false, "跟著鼠標"), (true, "自由走動") })
        {
            var r = new RadioButton { Content = text, FontSize = 13, Style = (Style)Resources["Pill"], Background = new SolidColorBrush(Color.FromRgb(0xDC, 0xE8, 0xE3)), GroupName = "mode", IsChecked = free == cfg.Free };
            r.Checked += (_, _) => { if (cfg.Free != free) { cfg.Free = free; Changed(); } };
            Modes.Children.Add(r);
        }
        foreach (var (m, text) in new[] { (Marker.Paw, "腳印"), (Marker.Dot, "圓點"), (Marker.Original, "原本鼠標") })
        {
            var r = new RadioButton { Content = text, FontSize = 13, Style = (Style)Resources["Pill"], Background = new SolidColorBrush(Color.FromRgb(0xDC, 0xE8, 0xE3)), GroupName = "marker", IsChecked = m == cfg.Marker };
            r.Checked += (_, _) => { cfg.Marker = m; Changed(); };
            Markers.Children.Add(r);
        }
        SizeBar.Value = cfg.Size; OutlineBox.IsChecked = cfg.Outline; UpdateBox.IsChecked = cfg.Update; TestBox.IsChecked = cfg.Test; UpdateHint.Text = "目前版本 " + Update.Version; ShowStartup(true);
        anim.Tick += (_, _) => Animate();
        // 視窗不在最前面時停止預覽動畫，省電
        Activated += (_, _) => { anim.Start(); ShowStartup(true); }; // 可能剛在工作管理員裡改過
        Deactivated += (_, _) => anim.Stop();
        ready = true; ShowConfig(); ShowState(7 | 16);
    }

    static nint Pet_ => Native.FindWindow(Resident.ClassName, null);

    void ShowConfig()
    {
        SizeText.Text = $"{cfg.Size:0} px";
        FreeHint.Visibility = cfg.Free ? Visibility.Visible : Visibility.Collapsed; MarkerRow.Visibility = cfg.Free ? Visibility.Collapsed : Visibility.Visible;
        if (cfg.Fresh) { AnimalName.Text = "先選一隻動物"; return; }
        AnimalName.Text = cfg.Animal.Name; Preview.Animal = cfg.Animal; Preview.Outline = cfg.Outline; Preview.Show(new Pose(Act.Sit, 1));
    }

    void Changed()
    {
        if (!ready) return;
        bool picked = !cfg.Fresh || Cards.Children.Cast<RadioButton>().Any(c => c.IsChecked == true); // 第一次使用：選了動物才存，其他選項會一起存
        if (picked) cfg.Save();
        ShowConfig(); ShowFetch(16); if (!picked) return;
        Native.PostMessage(Pet_, Resident.MsgReload, 0, 0);
    }

    // 常駐程式可能從快速鍵或系統匣切換，因此定時同步狀態
    void Sync()
    {
        ShowCheck();
        int state = (int)Native.SendMessage(Pet_, Resident.MsgState, 0, 0);
        if (state != 0)
        {
            missing = 0; ShowState(state); ShowFetch(state);
            bool free = (state & 8) != 0; // 可能從右鍵選單切換了玩法
            if (free != cfg.Free && free == Settings.Load().Free) { cfg.Free = free; ((RadioButton)Modes.Children[free ? 1 : 0]).IsChecked = true; ShowConfig(); }
        }
        else if (++missing > 12) Close(); // 常駐程式已結束
    }

    // 下載進度；好了就換成會動的預覽
    void ShowFetch(int state)
    {
        foreach (var n in notes) n.Value.Visibility = Store.Has(n.Key) ? Visibility.Collapsed : Visibility.Visible;
        if (cfg.Fresh) { Fetching.Visibility = Visibility.Visible; FetchBar.Visibility = Visibility.Collapsed; FetchText.Text = "第一次選到的動物會先下載，每隻約 65～85 MB。之後就不必再下載。"; return; }
        if (Store.Has(cfg.Animal)) { Fetching.Visibility = Visibility.Collapsed; if (!Preview.Moving) Preview.Animal = cfg.Animal; return; }
        bool busy = (state & 16) != 0; double part = Store.Progress(cfg.Animal);
        Fetching.Visibility = Visibility.Visible; FetchBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed; Retry.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
        FetchBar.Value = part; FetchText.Text = busy ? $"正在下載{cfg.Animal.Name}… {part * 100:0}%" : $"{cfg.Animal.Name}下載不了。請檢查網路，並確認程式放在可以寫入的資料夾。";
    }
    void OnRetry(object s, RoutedEventArgs e) { ShowFetch(16); Native.PostMessage(Pet_, Resident.MsgReload, 0, 0); }

    void OnUpdateBox(object s, RoutedEventArgs e) { cfg.Update = UpdateBox.IsChecked == true; cfg.Test = TestBox.IsChecked == true; Changed(); }
    // 有新版時，更新程序會關掉這個視窗，換好後再打開
    void OnCheckNow(object s, RoutedEventArgs e)
    {
        if (checking is { HasExited: false }) return;
        if (Update.Build == 0) { UpdateHint.Text = "這是自行建置的版本，不會自動更新。"; return; }
        checking = Program.Start("--update now"); UpdateHint.Text = "正在檢查，有新版會直接換上…";
    }
    void ShowCheck()
    {
        if (checking is not { HasExited: true }) return;
        UpdateHint.Text = checking.ExitCode switch { Update.Latest => "已經是最新版", Update.Failed => "更新不了，請檢查網路，稍後再試。", Update.Busy => "正在更新中，請稍等。", _ => "已換上新版，重新打開程式後生效。" } + "\n目前版本 " + Update.Version;
        checking.Dispose(); checking = null;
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
        int i = (int)(t / 2.5) % 9; double q = t % 2.5;
        Preview.Show(Demo(i < 2 ? (Act)i : (Act)(i - 1), t, q, i == 2));
    }

    // 拍地依序示範左掌、右掌、雙掌
    static Pose Demo(Act a, double t, double q, bool run)
    {
        double beat = q % .8; int paw = Math.Min(2, (int)(q / .8));
        double hit = (beat - Brain.Contact) / .2, low = a == Act.Sit && q < .35 ? q / .35 : -1, lie = a == Act.Sleep && q < 1.1 ? q / 1.1 : -1;
        if (run) return new Pose(Act.Walk, t, q * 9 + q * q * 2, Turn: 1.2, Run: Math.Max(0, Math.Min(1, Math.Min((q - .5) / .5, (2.4 - q) / .3)))); // 由走加速到跑，再慢下來
        if (a == Act.Roll) return new Pose(a, t, Angle: q < .4 ? 135 * q * q / .16 : q > 2 ? -135 * Math.Pow(Math.Max(0, 2.5 - q) / .5, 2) : 135 + (q - .4) / 1.6 * 810, Curl: q < .4 ? q / .4 : q > 2 ? Math.Max(0, (2.5 - q) / .5) : -1); // 邊捲邊滾、滾三圈、邊滾邊展開
        if (a == Act.Dizzy) // 跌坐、打轉、閉眼甩頭、睜眼
        {
            double on = q < .3 ? 0 : Math.Min(1, Math.Min((q - .3) / .1, Math.Max(0, 1.5 - q) / .12)), p = Math.Max(0, Math.Min(1, (q - 1.5) / .8)); var s = new Pose(Act.Sit, 0, Swing: 4 * on * Math.Sin(q * 7), Stars: on, Orbit: t * 5);
            return q < .3 ? s with { Low = q * q / .09, Shut = true } : q < 1.5 ? s with { Act = a, T = (.25 + (q - .3) / 1.2 * 2) / 1.3 } : s with { Shut = q < 2.3, Toss = Math.Min(1, Math.Min(p / .2, (1 - p) / .4)) * Math.Sin(p * 6 * Math.PI) };
        }
        return new Pose(a, a is Act.Stand or Act.Sit ? q : a == Act.Sleep ? Math.Max(0, q - 1.1) : t, t * 9, a == Act.Swat ? Math.Min(1, beat / Brain.SlapTime) : 0, q * 300, a == Act.Walk ? q / 2.5 * Math.PI : .86, paw, a == Act.Swat && hit is > 0 and < 1 ? hit : 0, 0, 0, low, lie);
    }

    void OnToggle(object s, RoutedEventArgs e) { Native.PostMessage(Pet_, Resident.MsgToggle, 0, 0); Sync(); }
    void OnQuit(object s, RoutedEventArgs e) { Native.PostMessage(Pet_, Resident.MsgQuit, 0, 0); Close(); }
    void OnOutline(object s, RoutedEventArgs e) { cfg.Outline = OutlineBox.IsChecked == true; Changed(); }
    void OnStartup(object s, RoutedEventArgs e) { bool want = StartupBox.IsChecked == true; Startup.Enabled = want; ShowStartup(Startup.Enabled == want); }
    void ShowStartup(bool ok)
    {
        StartupBox.IsChecked = Startup.Enabled; StartupHint.Visibility = ok ? Visibility.Collapsed : Visibility.Visible;
    }
    void OnSize(object s, RoutedPropertyChangedEventArgs<double> e) { if (ready) { cfg.Size = e.NewValue; Changed(); } }
}
