using System.Runtime.InteropServices;

namespace ChildLock.Tests.Integration;

/// <summary>
/// A small topmost window that counts the touch and pen taps reaching it, plus the means to synthesize them.
/// It stands in for an app that reads pointer input directly, which a mouse hook can't stop.
/// </summary>
internal sealed class PointerProbe : IDisposable
{
    const int Left = 40, Top = 200, Size = 160;
    const int WM_POINTERDOWN = 0x0246;
    const int PT_TOUCH = 2, PT_PEN = 3;
    const uint InRange = 0x2, InContact = 0x4, Down = 0x10000, Update = 0x20000, Up = 0x40000;

    readonly Thread _thread;
    readonly ManualResetEventSlim _ready = new();
    readonly nint _pen;
    uint _threadId;
    WndProc? _wndProc;
    int _taps;

    public PointerProbe()
    {
        SetThreadDpiAwarenessContext(-4); // per monitor v2, so taps use the same pixels as the window
        if (!InitializeTouchInjection(1, 3)) throw Failed("InitializeTouchInjection");
        _pen = CreateSyntheticPointerDevice(PT_PEN, 1, 3);
        if (_pen == 0) throw Failed("CreateSyntheticPointerDevice");
        _thread = new Thread(Run) { IsBackground = true, Name = "PointerProbe" };
        _thread.Start();
        if (!_ready.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException("Pointer probe window did not open.");
        Thread.Sleep(200);
    }

    /// <summary>Taps the middle of the window with a finger. Returns how many taps the window got: 1 or 0.</summary>
    public int TapWithTouch() => Tap(flags =>
    {
        var info = new POINTER_TOUCH_INFO
        {
            pointer = Pointer(PT_TOUCH, 0, flags), touchMask = 7, orientation = 90, pressure = 512,
            contact = new RECT { left = X - 2, top = Y - 2, right = X + 2, bottom = Y + 2 },
        };
        if (!InjectTouchInput(1, [info])) throw Failed("InjectTouchInput");
    });

    /// <summary>The same with a pen.</summary>
    public int TapWithPen() => Tap(flags =>
    {
        var pen = new POINTER_PEN_INFO { pointer = Pointer(PT_PEN, 1, flags), penMask = 1, pressure = flags == Up ? 0u : 512u };
        if (!InjectSyntheticPointerInput(_pen, [new POINTER_TYPE_INFO { type = PT_PEN, pen = pen }], 1)) throw Failed("InjectSyntheticPointerInput");
    });

    /// <summary>
    /// Taps until one finger tap and one pen tap have arrived. Windows sometimes drops the first synthesized tap,
    /// and a tap that never happened must not count as one that was blocked.
    /// </summary>
    public (int Touch, int Pen) ProveTapsArrive()
    {
        int touch = 0, pen = 0;
        for (int i = 0; i < 5 && (touch == 0 || pen == 0); i++)
        {
            if (touch == 0) touch = TapWithTouch();
            if (pen == 0) pen = TapWithPen();
        }
        return (touch, pen);
    }

    static int X => Left + Size / 2;
    static int Y => Top + Size / 2;

    int Tap(Action<uint> inject)
    {
        Interlocked.Exchange(ref _taps, 0);
        foreach (uint flags in new[] { Down | InRange | InContact, Update | InRange | InContact, Up })
        {
            inject(flags);
            Thread.Sleep(25);
        }
        Thread.Sleep(150);
        return Volatile.Read(ref _taps);
    }

    static POINTER_INFO Pointer(int type, uint id, uint flags) =>
        new() { pointerType = type, pointerId = id, pointerFlags = flags, ptPixelLocation = new POINT { x = X, y = Y } };

    static InvalidOperationException Failed(string call) => new($"{call} failed: {Marshal.GetLastWin32Error()}");

    void Run()
    {
        SetThreadDpiAwarenessContext(-4);
        _threadId = GetCurrentThreadId();
        _wndProc = (hwnd, msg, w, l) =>
        {
            if (msg == WM_POINTERDOWN) Interlocked.Increment(ref _taps);
            return DefWindowProc(hwnd, msg, w, l);
        };
        string name = "ChildLockPointerProbe" + Guid.NewGuid().ToString("N");
        var cls = new WNDCLASS { lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc), hInstance = GetModuleHandle(null), hbrBackground = 6, lpszClassName = name };
        RegisterClass(ref cls);
        nint window = CreateWindowEx(0x80 | 0x8 | 0x08000000 /* tool window, topmost, no activate */, name, "ChildLock pointer probe",
            unchecked((int)0x90000000) /* popup, visible */, Left, Top, Size, Size, 0, 0, cls.hInstance, 0);
        _ready.Set();
        while (GetMessage(out var msg, 0, 0, 0) > 0) DispatchMessage(ref msg);
        DestroyWindow(window);
    }

    public void Dispose()
    {
        PostThreadMessage(_threadId, 0x0012 /* WM_QUIT */, 0, 0);
        _thread.Join(TimeSpan.FromSeconds(5));
        DestroySyntheticPointerDevice(_pen);
        _ready.Dispose();
    }

    delegate nint WndProc(nint hwnd, int msg, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int left, top, right, bottom; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public nint hwnd; public uint message; public nint wParam, lParam; public uint time; public POINT pt; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WNDCLASS
    {
        public uint style;
        public nint lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public nint hInstance, hIcon, hCursor, hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct POINTER_INFO
    {
        public int pointerType;
        public uint pointerId, frameId, pointerFlags;
        public nint sourceDevice, hwndTarget;
        public POINT ptPixelLocation, ptHimetricLocation, ptPixelLocationRaw, ptHimetricLocationRaw;
        public uint dwTime, historyCount;
        public int inputData;
        public uint dwKeyStates;
        public ulong performanceCount;
        public int buttonChangeType;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct POINTER_TOUCH_INFO
    {
        public POINTER_INFO pointer;
        public uint touchFlags, touchMask;
        public RECT contact, contactRaw;
        public uint orientation, pressure;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct POINTER_PEN_INFO
    {
        public POINTER_INFO pointer;
        public uint penFlags, penMask, pressure, rotation;
        public int tiltX, tiltY;
    }

    [StructLayout(LayoutKind.Explicit)]
    struct POINTER_TYPE_INFO
    {
        [FieldOffset(0)] public int type;
        [FieldOffset(8)] public POINTER_TOUCH_INFO touch; // the larger one, so it sets the size
        [FieldOffset(8)] public POINTER_PEN_INFO pen;
    }

    [DllImport("user32.dll", SetLastError = true)] static extern bool InitializeTouchInjection(uint maxCount, uint mode);
    [DllImport("user32.dll", SetLastError = true)] static extern bool InjectTouchInput(uint count, [In] POINTER_TOUCH_INFO[] contacts);
    [DllImport("user32.dll", SetLastError = true)] static extern nint CreateSyntheticPointerDevice(int type, uint maxCount, int mode);
    [DllImport("user32.dll", SetLastError = true)] static extern bool InjectSyntheticPointerInput(nint device, [In] POINTER_TYPE_INFO[] info, uint count);
    [DllImport("user32.dll")] static extern void DestroySyntheticPointerDevice(nint device);
    [DllImport("user32.dll")] static extern nint SetThreadDpiAwarenessContext(nint context);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClass(ref WNDCLASS cls);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint DefWindowProc(nint hwnd, int msg, nint wParam, nint lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint CreateWindowEx(int exStyle, string className, string title, int style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);
    [DllImport("user32.dll")] static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG msg, nint hWnd, uint min, uint max);
    [DllImport("user32.dll")] static extern nint DispatchMessage(ref MSG msg);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint threadId, uint msg, nint w, nint l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern nint GetModuleHandle(string? name);
}
