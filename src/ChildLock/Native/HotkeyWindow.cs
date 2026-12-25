using ChildLock.Core;
using static ChildLock.Native.NativeMethods;

namespace ChildLock.Native;

/// <summary>
/// Hidden window that owns the global lock hotkey. A second launch of ChildLock finds it by
/// title and asks it to open Settings.
/// </summary>
internal sealed class HotkeyWindow : NativeWindow, IDisposable
{
    const int HotkeyId = 1;
    static readonly int ShowSettingsMessage = RegisterWindowMessage("CrispTech.ChildLock.ShowSettings");
    static readonly int QuitMessage = RegisterWindowMessage("CrispTech.ChildLock.Quit");
    const int QuitAccepted = 1;
    const int QuitRefused = 2;
    bool _registered;

    public event Action? Pressed;
    public event Action? ShowSettingsRequested;

    /// <summary>Another copy asks this one to close. Returns false to refuse; must answer at once.</summary>
    public Func<bool>? QuitRequested;

    public HotkeyWindow(string instanceName)
    {
        CreateHandle(new CreateParams { Caption = Title(instanceName) });
        // Not QuitMessage: Windows then keeps normal programs from closing a copy that has admin rights.
        ChangeWindowMessageFilterEx(Handle, ShowSettingsMessage, MSGFLT_ALLOW, 0);
    }

    static string Title(string instanceName) => "ChildLock " + instanceName;

    /// <summary>Asks the running instance to open Settings. False if none was found.</summary>
    public static bool SignalRunningInstance(string instanceName)
    {
        nint window = FindWindow(null, Title(instanceName));
        return window != 0 && PostMessage(window, ShowSettingsMessage, 0, 0);
    }

    /// <summary>
    /// Asks the running instance to close. Returns its process id once it agreed, 0 if none was found, and
    /// null if it said no, is too old to know the question, or has more rights than this process.
    /// </summary>
    public static int? AskToQuit(string instanceName)
    {
        nint window = FindWindow(null, Title(instanceName));
        if (window == 0) return 0;
        GetWindowThreadProcessId(window, out int processId);
        bool answered = SendMessageTimeout(window, QuitMessage, 0, 0, SMTO_ABORTIFHUNG, 5000, out nint answer) != 0;
        return answered && answer == QuitAccepted ? processId : null;
    }

    /// <summary>Registers the hotkey, replacing any previous one. False if another app owns it.</summary>
    public bool Register(Hotkey hotkey)
    {
        Unregister();
        _registered = RegisterHotKey(Handle, HotkeyId, (int)hotkey.Modifiers | MOD_NOREPEAT, hotkey.Key);
        return _registered;
    }

    public void Unregister()
    {
        if (!_registered) return;
        UnregisterHotKey(Handle, HotkeyId);
        _registered = false;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY && m.WParam == HotkeyId)
            Pressed?.Invoke();
        else if (m.Msg == ShowSettingsMessage)
            ShowSettingsRequested?.Invoke();
        else if (m.Msg == QuitMessage)
        {
            m.Result = QuitRequested?.Invoke() == true ? QuitAccepted : QuitRefused;
            return;
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        Unregister();
        DestroyHandle();
    }
}
