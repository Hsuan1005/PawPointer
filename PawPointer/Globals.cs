global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Threading;

/// 視窗和互斥鎖的名稱。發布前的檢查會設定 PAWPOINTER_TEST，換成另一組名稱，也不碰系統鼠標、系統匣和快速鍵，
/// 這樣檢查用的那份和平常使用的那份互不相認，不會關掉或改到對方
public static class Names
{
    static readonly string tag = Environment.GetEnvironmentVariable("PAWPOINTER_TEST") is { Length: > 0 } t ? "." + t : "";
    public static readonly bool Test = tag != "";
    public static readonly string Pet = "PawPointer.Pet" + tag, Single = "PawPointer.Single" + tag, Settings = "PawPointer.Settings" + tag, Update = "PawPointer.Update" + tag, Title = "爪爪鼠標設定" + tag, Story = "Storybook" + tag;
}

/// 正式版給大家用；測試版(包括自行建置的)只給開發者自己用。兩邊各收各的更新，不會互相換到
public static class Edition
{
#if FORMAL
    public static readonly bool Formal = true;
#else
    public static readonly bool Formal = false;
#endif
    public static string Name => Formal ? "正式版" : "測試版";
}

// 讓舊版執行環境支援 record
namespace System.Runtime.CompilerServices { internal static class IsExternalInit { } }
