using static ChildLock.Native.NativeMethods;

namespace ChildLock.Ui;

/// <summary>
/// Windows created inside this scope are laid out once, for the scale the PC had when ChildLock started. If the
/// scale changes later, or the window moves to a screen with another one, Windows stretches the finished picture.
/// That is a little soft, but the layout always stays whole. Restarting ChildLock makes it sharp again.
/// </summary>
internal readonly struct FixedScale : IDisposable
{
    readonly nint _previous;

    FixedScale(nint previous) => _previous = previous;

    public static FixedScale Begin() => new(SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_SYSTEM_AWARE));

    public void Dispose()
    {
        if (_previous != 0) SetThreadDpiAwarenessContext(_previous);
    }
}
