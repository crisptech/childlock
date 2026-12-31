using ChildLock.Core;

namespace ChildLock;

/// <summary>One badge per screen, all showing the same thing. Rebuilt when screens change.</summary>
internal sealed class BadgeSet : IDisposable
{
    readonly List<BadgeForm> _badges = [];
    BadgeContent? _base;     // countdown or "Locked"; null when no badge should show
    int _countdownFrom;
    int _dots;
    double _hold;
    bool _holding;

    /// <param name="from">Where the countdown started, for the ring that empties.</param>
    public static BadgeContent Countdown(int seconds, int from) =>
        new($"Locking in {seconds}...", "Press Esc to cancel", BadgeStyle.Countdown, Progress: (double)seconds / from, Seconds: seconds);

    /// <param name="wayOut">Also say how anyone can unlock.</param>
    public static BadgeContent Locked(LockMode mode, bool wayOut = false) => new(mode switch
    {
        LockMode.KeyboardOnly => "Keyboard locked",
        LockMode.MouseOnly => "Mouse locked",
        _ => "Locked",
    }, wayOut ? "Ctrl+Alt+Del unlocks" : "", BadgeStyle.Locked, Mode: mode);

    public static BadgeContent Holding(double progress) =>
        new("Keep holding to unlock...", "", BadgeStyle.Holding, Progress: Math.Max(0.02, progress));

    public void ShowCountdown(int seconds)
    {
        // A countdown only goes down, so a higher number is a new one.
        bool running = _base?.Style == BadgeStyle.Countdown && seconds <= _base.Seconds;
        if (!running) _countdownFrom = seconds;
        _base = Countdown(seconds, _countdownFrom);
        _dots = 0;
        _holding = false;
        Render();
    }

    /// <param name="visible">False shows nothing until the hotkey is held or the word typed (if dots are on).</param>
    public void ShowLocked(LockMode mode, bool visible, bool wayOut)
    {
        _base = visible ? Locked(mode, wayOut) : null;
        _dots = 0;
        _holding = false;
        Render();
    }

    /// <summary>Characters of the unlock word typed so far; 0 hides the dots.</summary>
    public void SetDots(int dots)
    {
        if (dots == _dots) return;
        _dots = dots;
        Render();
    }

    /// <summary>Progress (0 to 1) of holding the hotkey to unlock, or not holding.</summary>
    public void SetHold(bool holding, double progress)
    {
        if (holding == _holding && Math.Abs(progress - _hold) < 0.01) return;
        _holding = holding;
        _hold = progress;
        Render();
    }

    public void Hide()
    {
        _base = null;
        _dots = 0;
        _holding = false;
        foreach (var badge in _badges) badge.FadeOut();
    }

    public void EnsureTopmost()
    {
        foreach (var badge in _badges) badge.EnsureTopmost();
    }

    /// <summary>Screens were added, removed or rearranged.</summary>
    public void Rebuild()
    {
        DisposeBadges();
        Render();
    }

    void Render()
    {
        BadgeContent? content = _holding
            ? Holding(_hold)
            : _dots > 0
                ? (_base ?? Locked(LockMode.Full)) with { Dots = _dots }
                : _base;

        if (content is null)
        {
            foreach (var badge in _badges) badge.FadeOut();
            return;
        }
        if (_badges.Count == 0)
        {
            foreach (var screen in Screen.AllScreens) _badges.Add(new BadgeForm(screen));
        }
        foreach (var badge in _badges) badge.ShowContent(content);
    }

    void DisposeBadges()
    {
        foreach (var badge in _badges) badge.Dispose();
        _badges.Clear();
    }

    public void Dispose() => DisposeBadges();
}
