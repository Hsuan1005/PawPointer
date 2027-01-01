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
    public Sprites? Art => art?.Art;
    WriteableBitmap? bmp; bool right;
    public void Show(Pose p, bool faceRight = false) { pose = p; right = faceRight; InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc)
    {
        double side = Math.Min(ActualWidth, ActualHeight), k = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int n = (int)Math.Round(side * k);
        if (thumb != null) { dc.DrawImage(thumb, new Rect((ActualWidth - side) / 2, (ActualHeight - side) / 2, side, side)); return; }
        if (n <= 0 || art == null) return;
        if (bmp?.PixelWidth != n) bmp = new WriteableBitmap(n, n, 96, 96, PixelFormats.Pbgra32, null);
        bmp.Lock();
        art.Draw((uint*)bmp.BackBuffer, n, pose, Outline, right);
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
    internal readonly Dictionary<Animal, (Image Pic, TextBlock Note, Button More)> cards = [];
    Animal? look, pet; // 正在看哪一隻、哪一隻正在陪你。看還沒接來的動物時兩者不同
    System.Diagnostics.Process? checking; int missing;

    public static void Open()
    {
        using var mutex = new Mutex(true, Names.Settings, out bool first);
        if (!first)
        {
            nint w = Native.FindWindow(null, Names.Title);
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
        InitializeComponent(); Title = Names.Title;
        foreach (var a in Animal.All)
        {
            var box = new StackPanel(); // 名稱在下、坐著的樣子在上
            var pic = new Image { Source = PetView.Thumb(a), Width = 176, Height = 176, Margin = new Thickness(-24, -38, -24, -22) }; box.Children.Add(pic);
            box.Children.Add(new TextBlock { Text = a.Name, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
            var note = new TextBlock { FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(0x4A, 0x66, 0x62)), HorizontalAlignment = HorizontalAlignment.Center }; box.Children.Add(note);
            var more = new Button { Content = "⋯", Style = (Style)Resources["More"], Visibility = Visibility.Hidden, ToolTip = a.Name + "的選單" }; cards[a] = (pic, note, more);
            var both = new Grid(); both.Children.Add(box); both.Children.Add(more);
            var card = new RadioButton { Content = both, Style = (Style)Resources["Card"], GroupName = "animal", IsChecked = a == cfg.Animal && !cfg.Fresh };
            System.Windows.Automation.AutomationProperties.SetName(card, a.Name);
            card.Checked += (_, _) => { look = a; if (Store.Has(a)) Choose(a); else { ShowConfig(); ShowFetch(16); } };
            // 滑鼠移上去才出現「⋯」；按右鍵也可以
            void Hover() => more.Visibility = Store.Has(a) && (card.IsMouseOver || card.IsKeyboardFocused) ? Visibility.Visible : Visibility.Hidden;
            card.MouseEnter += (_, _) => Hover(); card.MouseLeave += (_, _) => Hover(); card.IsKeyboardFocusedChanged += (_, _) => Hover();
            card.ContextMenu = new ContextMenu { FontFamily = FontFamily, FontSize = 14 }; card.ContextMenuOpening += (_, e) => { e.Handled = !Store.Has(a); Fill(); };
            void Fill() { card.ContextMenu.Items.Clear(); card.ContextMenu.Items.Add(HomeItem(a)); }
            more.Click += (_, _) => { Fill(); card.ContextMenu.PlacementTarget = more; card.ContextMenu.IsOpen = true; };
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
        look = cfg.Fresh ? null : cfg.Animal; pet = look != null && Store.Has(look) ? look : null;
        SizeBar.Value = cfg.Size; OutlineBox.IsChecked = cfg.Outline; UpdateBox.IsChecked = cfg.Update; UpdateHint.Text = Update.Version; ShowStartup(true);
        anim.Tick += (_, _) => Animate();
        // 視窗不在最前面時停止預覽動畫，省電
        Activated += (_, _) => { anim.Start(); ShowStartup(true); }; // 可能剛在工作管理員裡改過
        Deactivated += (_, _) => anim.Stop();
        ready = true; ShowConfig(); ShowFetch(16); ShowState(7);
    }

    static nint Pet_ => Native.FindWindow(Resident.ClassName, null);

    void ShowConfig()
    {
        SizeText.Text = $"{cfg.Size:0} px";
        FreeHint.Visibility = cfg.Free ? Visibility.Visible : Visibility.Collapsed; MarkerRow.Visibility = cfg.Free ? Visibility.Collapsed : Visibility.Visible;
        Intro.Visibility = look == null ? Visibility.Collapsed : Visibility.Visible;
        if (look == null) { AnimalName.Text = "先選一隻動物"; return; }
        AnimalName.Text = look.Name; Intro.Text = look.Intro; Preview.Animal = look; Preview.Outline = cfg.Outline; Preview.Show(new Pose(Act.Sit, 1));
    }

    void Changed()
    {
        if (!ready) return;
        if (!cfg.Fresh) { cfg.Save(); Native.PostMessage(Pet_, Resident.MsgReload, 0, 0); } // 第一次使用：選了動物才存，其他選項會一起存
        ShowConfig(); ShowFetch(16);
    }

    // 換這隻陪你；還沒接來的由常駐程式去下載，好了才換
    void Choose(Animal a) { if (!ready) return; cfg.Animal = a; cfg.Fresh = false; if (Store.Has(a)) pet = a; Changed(); }
    void OnBring(object s, RoutedEventArgs e) { if (look != null) Choose(look); }

    // 正在陪你的、正在過來的不能送回家
    public MenuItem HomeItem(Animal a)
    {
        bool stay = a == pet || a == cfg.Animal && !cfg.Fresh;
        var item = new MenuItem { Header = stay ? $"{a.Name}正在陪你，換別隻後才能送牠回家" : $"送{a.Name}回家（釋放 {a.MB} MB）", IsEnabled = !stay, ToolTip = "之後隨時可以再接牠來，需要網路" };
        item.Click += (_, _) => { Store.Home(a); cards[a].More.Visibility = Visibility.Hidden; ShowConfig(); ShowFetch(16); };
        return item;
    }

    // 常駐程式可能從快速鍵或系統匣切換，因此定時同步狀態
    void Sync()
    {
        ShowCheck();
        int state = (int)Native.SendMessage(Pet_, Resident.MsgState, 0, 0);
        if (state != 0)
        {
            missing = 0; pet = state >> 8 is > 0 and var i && i <= Animal.All.Length ? Animal.All[i - 1] : null; ShowState(state); ShowFetch(state);
            bool free = (state & 8) != 0; // 可能從右鍵選單切換了玩法
            if (free != cfg.Free && free == Settings.Load().Free) { cfg.Free = free; ((RadioButton)Modes.Children[free ? 1 : 0]).IsChecked = true; ShowConfig(); }
        }
        else if (++missing > 12) Close(); // 常駐程式已結束
    }

    // 每張卡片的狀態，以及正在看的這隻能做什麼；下載好了就換成會動的預覽
    public void ShowFetch(int state)
    {
        bool busy = (state & 16) != 0;
        foreach (var c in cards)
        {
            bool here = Store.Has(c.Key), coming = !here && busy && !cfg.Fresh && c.Key == cfg.Animal;
            c.Value.Pic.Opacity = here ? 1 : .45; c.Value.Note.Text = coming ? $"正在過來 {Store.Progress(c.Key) * 100:0}%" : !here ? "在家裡" : c.Key == pet ? "正在陪你" : "";
        }
        bool wait = look != null && !cfg.Fresh && look == cfg.Animal, has = look != null && Store.Has(look); // wait：已經按了「接牠來」
        if (has && !Preview.Moving) Preview.Animal = look;
        Fetching.Visibility = has && wait ? Visibility.Collapsed : Visibility.Visible; if (has && wait) return;
        FetchBar.Visibility = wait && busy ? Visibility.Visible : Visibility.Collapsed; Bring.Visibility = look == null || wait && busy ? Visibility.Collapsed : Visibility.Visible;
        FetchText.TextAlignment = look == null ? TextAlignment.Center : TextAlignment.Left;
        if (look == null) { FetchText.Text = "點左邊的動物看看牠是誰，喜歡就接牠來。"; return; }
        double part = Store.Progress(look); FetchBar.Value = part;
        FetchText.Text = has ? $"{look.Name}已經來了。" : !wait ? "只需要下載一次。" : busy ? $"{look.Name}正在過來… {part * 100:0}%" : $"{look.Name}來不了。請檢查網路，並確認資料夾可以寫入。";
        Bring.Content = has ? "請牠陪我" : wait ? "再試一次" : $"接牠來（{look.MB} MB）";
    }

    void OnUpdateBox(object s, RoutedEventArgs e) { cfg.Update = UpdateBox.IsChecked == true; Changed(); }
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
        UpdateHint.Text = checking.ExitCode switch { Update.Latest => "已經是最新版", Update.Failed => "更新不了，請檢查網路。", Update.Busy => "正在更新中，請稍等。", _ => "已換上新版，重新打開程式後生效。" } + "\n" + Update.Version;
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
