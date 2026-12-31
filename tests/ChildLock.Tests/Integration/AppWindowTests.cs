using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace ChildLock.Tests.Integration;

/// <summary>
/// Runs ChildLock and uses its real windows the way a screen reader does. No real key is pressed, so tests built
/// on this run everywhere, CI included.
/// </summary>
public abstract partial class AppWindowTests : IDisposable
{
    /// <summary>Settings that all differ from the defaults, so a lost one shows.</summary>
    protected static readonly Settings Start = new()
    {
        LockHotkey = "Ctrl+Alt+Shift+F11", UnlockWord = "dinosaur", CountdownSeconds = 4, IdleLockMinutes = 7, DefaultLockMode = LockMode.MouseOnly,
        UnlockHoldSeconds = 9, ShowTypingProgress = true, ShowWordInTooltip = false, ShowBadge = false, ShowWayOut = true, RequireWordForSettings = false,
        RunAsAdmin = false, CleaningAutoEndSeconds = 77, SoundEnabled = false, FirstRunDone = true,
    };

    AutomationElement _window = null!;
    string _title = "";

    private protected AppHarness App { get; }

    protected AppWindowTests(Settings settings) => App = new AppHarness(countdownSeconds: 4, settings: settings, locks: false);

    public void Dispose()
    {
        App.Dispose();
        GC.SuppressFinalize(this);
    }

    protected Settings Saved => SettingsStore.Load(App.SettingsPath);

    /// <summary>
    /// Opens the panel with <see cref="ClickPadlock"/> and uses it. It closes when another window gets the focus,
    /// which can happen any time on a PC in use, so this tries again until the use has worked once.
    /// </summary>
    protected void InPanel(Action use) => Until(() =>
    {
        try
        {
            _title = "ChildLock menu";
            if (OwnWindow() is null) ClickPadlock(); // a click on the padlock closes an open panel
            Use("ChildLock menu", 700);
            use();
            return true;
        }
        catch (Exception e) when (e is ElementNotAvailableException or TimeoutException)
        {
            return false;
        }
    }, "the panel", 15_000);

    /// <summary>What Windows sends ChildLock when someone clicks its padlock.</summary>
    protected void ClickPadlock()
    {
        nint tray = FindWindow($"PureTechTray{App.ProcessId:x}.1", null); // the class name the tray library picks
        Assert.NotEqual(0, tray);
        PostMessage(tray, WM_TRAY, 0, WM_USER);
    }

    // ---- the window -------------------------------------------------------------------------------------------

    /// <summary>Waits for one of the app's windows; everything below then happens in it.</summary>
    protected void Use(string title, int timeoutMs = 5000)
    {
        _title = title;
        AutomationElement? window = null;
        Until(() => (window = OwnWindow()) is not null, $"the window '{title}'", timeoutMs);
        _window = window!;
    }

    protected void WaitUntilClosed() => Until(() => OwnWindow() is null, $"the window '{_title}' to close");

    /// <summary>Another copy may have the same window open.</summary>
    AutomationElement? OwnWindow() => AutomationElement.RootElement.FindFirst(TreeScope.Children, new AndCondition(
        new PropertyCondition(AutomationElement.ProcessIdProperty, App.ProcessId), new PropertyCondition(AutomationElement.NameProperty, _title)));

    protected AutomationElement Find(string name, ControlType? type = null)
    {
        // A title and its control share a name; without a type, the control is meant.
        Condition kind = type is null
            ? new NotCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text))
            : new PropertyCondition(AutomationElement.ControlTypeProperty, type);
        var condition = new AndCondition(new PropertyCondition(AutomationElement.NameProperty, name), kind);
        AutomationElement? found = null;
        Until(() => (found = _window.FindFirst(TreeScope.Descendants, condition)) is not null, $"'{name}'");
        return found!;
    }

    /// <summary>Whether that is there right now. The type is needed because an unnamed container goes by the label before it.</summary>
    protected bool Has(string name, ControlType type) => _window.FindFirst(TreeScope.Descendants, new AndCondition(
        new PropertyCondition(AutomationElement.NameProperty, name), new PropertyCondition(AutomationElement.ControlTypeProperty, type))) is not null;

    protected void Press(string name) => ((InvokePattern)Find(name).GetCurrentPattern(InvokePattern.Pattern)).Invoke();

    protected void Toggle(string name) => ((TogglePattern)Find(name).GetCurrentPattern(TogglePattern.Pattern)).Toggle();

    protected static void Type(AutomationElement box, string text)
    {
        box.SetFocus();
        Thread.Sleep(50); // the number box selects its text just after it gets the focus
        ((ValuePattern)box.GetCurrentPattern(ValuePattern.Pattern)).SetValue(text);
    }

    protected void Close()
    {
        ((WindowPattern)_window.GetCurrentPattern(WindowPattern.Pattern)).Close();
        WaitUntilClosed();
    }

    protected void WaitForSaved(Settings expected)
    {
        try { Until(() => Saved == expected, "the change to be saved"); }
        catch (TimeoutException) { Assert.Equal(expected, Saved); throw; }
    }

    protected static void Until(Func<bool> met, string what, int timeoutMs = 5000)
    {
        for (var sw = Stopwatch.StartNew(); !Met(); Thread.Sleep(20))
        {
            if (sw.ElapsedMilliseconds > timeoutMs) throw new TimeoutException($"Waited {timeoutMs} ms for {what}");
        }

        bool Met()
        {
            try { return met(); }
            catch (ElementNotAvailableException) { return false; } // a window that closes while it is being looked at
        }
    }

    /// <summary>Tells the window that another one took the focus, whether or not that happened.</summary>
    protected void SayFocusIsLost() => PostMessage(_window.Current.NativeWindowHandle, WM_ACTIVATE, 0, 0);

    /// <summary>When someone last used the real keyboard or mouse.</summary>
    protected static uint LastInput
    {
        get
        {
            var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
            GetLastInputInfo(ref info);
            return info.Time;
        }
    }

    protected bool IsOpen => OwnWindow() is not null;

    // ---- keys, sent to one control only -------------------------------------------------------------------------

    protected static void Key(AutomationElement control, int vk) => PostMessage(control.Current.NativeWindowHandle, WM_KEYDOWN, vk, 0);

    /// <summary>Ctrl+Alt+Shift and a key, held only as far as that window's thread knows.</summary>
    protected static void Chord(AutomationElement control, int vk)
    {
        nint window = control.Current.NativeWindowHandle;
        uint thread = GetWindowThreadProcessId(window, out _);
        Assert.True(AttachThreadInput(GetCurrentThreadId(), thread, true));
        try
        {
            var keys = new byte[256];
            GetKeyboardState(keys);
            var held = (byte[])keys.Clone();
            foreach (int modifier in new[] { Inject.VK_CONTROL, Inject.VK_MENU, Inject.VK_SHIFT }) held[modifier] = 0x80;
            SetKeyboardState(held);
            SendMessageTimeout(window, WM_NULL, 0, 0, 0, 1000, out _);
            PostMessage(window, WM_SYSKEYDOWN, vk, 1 << 29);
            Thread.Sleep(150);
            SetKeyboardState(keys);
        }
        finally
        {
            AttachThreadInput(GetCurrentThreadId(), thread, false);
        }
    }

    /// <summary>A left click in the control's corner, as a message to that control only.</summary>
    protected static void Click(AutomationElement control)
    {
        const int at = 5 << 16 | 5;
        PostMessage(control.Current.NativeWindowHandle, WM_LBUTTONDOWN, 1, at);
        PostMessage(control.Current.NativeWindowHandle, WM_LBUTTONUP, 0, at);
    }

    protected static bool IsFree(int vk)
    {
        if (!RegisterHotKey(0, 2, CtrlAltShift, vk)) return false;
        UnregisterHotKey(0, 2);
        return true;
    }

    const int WM_NULL = 0, WM_ACTIVATE = 6, WM_USER = 0x400, WM_TRAY = 0x8001, WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104, WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202;
    protected const int VK_RETURN = 0x0D, VK_ESCAPE = 0x1B, VK_UP = 0x26, VK_F9 = 0x78, VK_F10 = 0x79, VK_F11 = 0x7A;
    protected const int CtrlAltShift = 7;

    [LibraryImport("user32", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, int message, nint wParam, nint lParam);

    [LibraryImport("user32", EntryPoint = "SendMessageTimeoutW")]
    private static partial nint SendMessageTimeout(nint window, int message, nint wParam, nint lParam, int flags, int timeout, out nint result);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    protected static partial bool RegisterHotKey(nint window, int id, int modifiers, int vk);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    protected static partial bool UnregisterHotKey(nint window, int id);

    [LibraryImport("user32")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint process);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachThreadInput(uint thread, uint to, [MarshalAs(UnmanagedType.Bool)] bool attach);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetKeyboardState([Out] byte[] keys);

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetKeyboardState([In] byte[] keys);

    [StructLayout(LayoutKind.Sequential)]
    struct LastInputInfo { public uint Size, Time; }

    [LibraryImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetLastInputInfo(ref LastInputInfo info);

    [LibraryImport("kernel32")]
    private static partial uint GetCurrentThreadId();

    [LibraryImport("user32", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindow(string className, string? title);
}
