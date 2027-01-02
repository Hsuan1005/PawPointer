using System.Runtime.InteropServices;
namespace PawPointer;

[StructLayout(LayoutKind.Sequential)] public struct CGPoint { public double X, Y; }
[StructLayout(LayoutKind.Sequential)] public struct CGRect { public double X, Y, W, H; }

/// 直接呼叫 macOS 的系統功能，不需要 Xcode 或其他套件。
/// objc_msgSend 沒有固定的參數，每一種參數組合都要宣告成一個函式；BOOL 是一個位元組。
/// 不要用它取得 CGRect 之類的大型結構，Intel 和 Apple 晶片的做法不同；需要時改用一般的 C 函式
static unsafe partial class ObjC
{
    const string Lib = "/usr/lib/libobjc.A.dylib", CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics", CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    [DllImport(Lib)] static extern nint objc_getClass([MarshalAs(UnmanagedType.LPUTF8Str)] string name);
    [DllImport(Lib)] static extern nint sel_registerName([MarshalAs(UnmanagedType.LPUTF8Str)] string name);
    [DllImport(Lib)] static extern nint objc_allocateClassPair(nint super, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, nint extra);
    [DllImport(Lib)] static extern byte class_addMethod(nint cls, nint sel, nint imp, [MarshalAs(UnmanagedType.LPUTF8Str)] string types);
    [DllImport(Lib)] static extern void objc_registerClassPair(nint cls);
    [DllImport(Lib, EntryPoint = "objc_autoreleasePoolPush")] public static extern nint PoolPush();
    [DllImport(Lib, EntryPoint = "objc_autoreleasePoolPop")] public static extern void PoolPop(nint pool);

    [DllImport(Lib, EntryPoint = "objc_msgSend")] static extern nint Msg(nint o, nint s);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] static extern nint Msg(nint o, nint s, nint a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] static extern nint Msg(nint o, nint s, nint a, nint b);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] static extern nint Msg(nint o, nint s, nint a, nint b, nint c);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] static extern nint MsgBool(nint o, nint s, byte a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] static extern nint MsgDouble(nint o, nint s, double a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] static extern nint MsgPoint(nint o, nint s, CGPoint a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] static extern nint MsgRect(nint o, nint s, CGRect a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] static extern nint MsgWindow(nint o, nint s, CGRect r, nint style, nint backing, byte defer);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] static extern double MsgGetDouble(nint o, nint s);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] static extern byte MsgGetBool(nint o, nint s);

    [DllImport(CG)] public static extern nint CGEventCreate(nint source);
    [DllImport(CG)] public static extern CGPoint CGEventGetLocation(nint e);
    [DllImport(CG)] public static extern uint CGMainDisplayID();
    [DllImport(CG)] public static extern CGRect CGDisplayBounds(uint display);
    [DllImport(CG)] public static extern int CGGetDisplaysWithPoint(CGPoint p, uint max, uint* displays, uint* count);
    [DllImport(CG)] public static extern nint CGColorSpaceCreateWithName(nint name);
    [DllImport(CG)] public static extern nint CGDataProviderCreateWithCFData(nint data);
    [DllImport(CG)] public static extern nint CGImageCreate(nint w, nint h, nint bitsPerPart, nint bitsPerPixel, nint bytesPerRow, nint space, uint info, nint provider, nint decode, byte interpolate, int intent);

    [DllImport(CF)] public static extern nint CFDataCreate(nint allocator, void* bytes, nint length);
    [DllImport(CF)] public static extern void CFRelease(nint o);
    [DllImport(CF)] public static extern double CFAbsoluteTimeGetCurrent();
    [DllImport(CF)] public static extern nint CFRunLoopGetMain();
    [DllImport(CF)] public static extern nint CFRunLoopTimerCreate(nint allocator, double first, double interval, ulong flags, nint order, delegate* unmanaged[Cdecl]<nint, nint, void> call, nint context);
    [DllImport(CF)] public static extern void CFRunLoopAddTimer(nint loop, nint timer, nint mode);
    [DllImport(CF)] public static extern void CFRunLoopTimerSetNextFireDate(nint timer, double at);
    [DllImport("/usr/lib/libSystem.B.dylib")] static extern nuint clock();

    static readonly Dictionary<string, nint> selectors = [];
    static nint Sel(string s) => selectors.TryGetValue(s, out nint v) ? v : selectors[s] = sel_registerName(s);
    public static nint Class(string name) { nint c = objc_getClass(name); return c != 0 ? c : throw new InvalidOperationException("找不到系統類別 " + name); }
    public static nint Send(nint o, string s) => Msg(o, Sel(s));
    public static nint Send(nint o, string s, nint a) => Msg(o, Sel(s), a);
    public static nint Send(nint o, string s, nint a, nint b) => Msg(o, Sel(s), a, b);
    public static nint Send(nint o, string s, nint a, nint b, nint c) => Msg(o, Sel(s), a, b, c);
    public static void Set(nint o, string s, bool v) => MsgBool(o, Sel(s), v ? (byte)1 : (byte)0);
    public static nint Send(nint o, string s, double v) => MsgDouble(o, Sel(s), v);
    public static nint Send(nint o, string s, CGPoint v) => MsgPoint(o, Sel(s), v);
    public static nint Send(nint o, string s, CGRect v) => MsgRect(o, Sel(s), v);
    public static nint NewWindow(nint o, CGRect r, nint style) => MsgWindow(o, Sel("initWithContentRect:styleMask:backing:defer:"), r, style, 2, 0);
    public static double Number(nint o, string s) => MsgGetDouble(o, Sel(s));
    public static bool Flag(nint o, string s) => MsgGetBool(o, Sel(s)) != 0;
    public static nint New(string name) => Send(Send(Class(name), "alloc"), "init");
    public static nint Selector(string name) => Sel(name);

    /// 轉成 NSString。由目前的自動釋放區負責清掉
    public static nint Str(string s) { nint p = Marshal.StringToCoTaskMemUTF8(s); nint o = Send(Class("NSString"), "stringWithUTF8String:", p); Marshal.FreeCoTaskMem(p); return o; }
    public static string Text(nint s) => s == 0 ? "" : Marshal.PtrToStringUTF8(Send(s, "UTF8String")) ?? "";
    /// 系統函式庫裡的常數，例如 kCFRunLoopCommonModes
    public static nint Constant(string lib, string name) => *(nint*)NativeLibrary.GetExport(NativeLibrary.Load(lib), name);
    public static nint CommonModes => Constant(CF, "kCFRunLoopCommonModes");
    public static nint Srgb => CGColorSpaceCreateWithName(Constant(CG, "kCGColorSpaceSRGB"));
    public static double CpuSeconds => clock() / 1e6;

    /// 做一個只有動作、沒有資料的類別，讓選單按下時有對象可以通知
    public static nint Target(string name, params (string Name, nint Code)[] actions)
    {
        nint c = objc_allocateClassPair(Class("NSObject"), name, 0);
        foreach (var (n, code) in actions) class_addMethod(c, Sel(n), code, "v@:@");
        objc_registerClassPair(c);
        return Send(Send(c, "alloc"), "init");
    }

    /// 把 C 函式包成系統要的 block(固定的記憶體格式，用到程式結束，所以不釋放)
    public static nint Block(delegate* unmanaged[Cdecl]<nint, nint, void> code)
    {
        nint* d = (nint*)NativeMemory.AllocZeroed(2, (nuint)sizeof(nint)), b = (nint*)NativeMemory.AllocZeroed(4, (nuint)sizeof(nint));
        d[1] = 4 * sizeof(nint);
        b[0] = NativeLibrary.GetExport(NativeLibrary.Load("/usr/lib/libSystem.B.dylib"), "_NSConcreteGlobalBlock");
        *(int*)(b + 1) = 1 << 28; // BLOCK_IS_GLOBAL：不會被複製或釋放
        b[2] = (nint)code; b[3] = (nint)d;
        return (nint)b;
    }
}
