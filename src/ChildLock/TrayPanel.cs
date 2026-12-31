using System.ComponentModel;
using ChildLock.Core;
using ChildLock.Ui;
using static ChildLock.Native.NativeMethods;

namespace ChildLock;

/// <summary>What the panel shows and can ask of the app.</summary>
internal interface IPanelHost
{
    /// <summary>Null while the hotkey is paused or another app owns it.</summary>
    string? Hotkey { get; }
    LockMode DefaultMode { get; }
    bool Paused { get; }
    bool AutoLock { get; }
    string? NewVersion { get; }
    void Lock(LockMode mode);
    void TogglePause();
    void OpenSettings();
    void GetNewVersion();
    void Exit();
}

/// <summary>
/// The small window a left click on the padlock opens. It closes as soon as something else is clicked, on Esc, and
/// after every choice except the pause switch.
/// </summary>
internal sealed class TrayPanel : Form
{
    const int PanelWidth = 320;
    const int Side = 12;
    const int Gap = 8;
    /// <summary>How long after opening a lost focus is taken back instead of closing the panel.</summary>
    const int SettleMs = 500;

    readonly IPanelHost _host;
    readonly ToggleSwitch _pause = new() { AccessibleName = "Pause hotkey" };
    readonly TileButton _lock;
    readonly ToolTip _hints = new();
    readonly System.Windows.Forms.Timer _watch = new() { Interval = 50 };
    bool _busy;
    long _opened;
    nint _front;

    public TrayPanel(IPanelHost host)
    {
        _host = host;
        Text = "ChildLock menu";
        Icon = IconFactory.TrayIcon(locked: true, paused: false);
        FormBorderStyle = FormBorderStyle.None;
        FormCornerPreference = FormCornerPreference.Round;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Dpi;
        Theme.Apply(this);
        FormBorderColor = Theme.TileEdge;

        int width = S(PanelWidth) - S(Side) * 2, third = (width - S(Gap) * 2) / 3, y = S(Side);
        _lock = new TileButton("Lock now", "Lock now", new Size(width, S(76)), Tile.Padlock, HowToLock);
        _lock.Click += (_, _) => Choose(() => host.Lock(host.DefaultMode));
        Place(_lock, S(Side));
        if (host.DefaultMode == LockMode.MouseOnly) _hints.SetToolTip(_lock, SettingsForm.MouseOnlyNote);
        y = _lock.Bottom + S(Gap);

        // Whatever "Lock now" does already is left out.
        var others = new (string Text, string Name, LockMode Mode, Action<Graphics, RectangleF> Picture)[]
        {
            ("Both", "Lock both, keyboard and mouse", LockMode.Full, (g, box) => Glyphs.DrawBoth(g, box, Theme.Coral)),
            ("Keyboard", "Lock only the keyboard", LockMode.KeyboardOnly, (g, box) => Glyphs.Draw(g, Glyphs.Keyboard, box, Theme.Coral)),
            ("Mouse", "Lock only the mouse", LockMode.MouseOnly, (g, box) => Glyphs.Draw(g, Glyphs.Mouse, box, Theme.Coral)),
            ("Cleaning", "Cleaning mode", LockMode.Cleaning, (g, box) => Glyphs.Draw(g, Glyphs.Broom, box, Theme.Coral)),
        }.Where(o => o.Mode != host.DefaultMode).ToArray();
        for (int i = 0; i < others.Length; i++)
        {
            var (text, name, mode, picture) = others[i];
            var tile = new TileButton(text, name, new Size(third, S(72)), picture);
            if (mode == LockMode.MouseOnly) Hint(tile);
            tile.Click += (_, _) => Choose(() => host.Lock(mode));
            Place(tile, i == 2 ? S(Side) + width - third : S(Side) + i * (third + S(Gap)));
        }
        y += S(72) + S(Gap);

        var pause = new Tile(width);
        _pause.Checked = host.Paused;
        _pause.CheckedChanged += (_, _) =>
        {
            bool on = _pause.Checked;
            SynchronizationContext.Current!.Post(_ => PauseChanged(on), null); // may ask a question, see Choose
        };
        pause.AddRow("Pause hotkey", host.AutoLock ? "Also pauses auto-lock." : null, _pause);
        pause.Size = pause.PreferredSize;
        Place(pause, S(Side));
        y = pause.Bottom + S(Gap);

        if (host.NewVersion is { } version)
        {
            var update = Wide($"Get ChildLock {version}", width, primary: true);
            update.Click += (_, _) => Choose(host.GetNewVersion);
            Place(update, S(Side));
            y = update.Bottom + S(Gap);
        }

        var settings = Wide("Settings", width - third - S(Gap));
        settings.Click += (_, _) => Choose(host.OpenSettings);
        Place(settings, S(Side));
        // Small and plain, so nobody ends the protection by aiming at Settings.
        var exit = new RoundButton("Exit", quiet: true) { Width = third };
        exit.Click += (_, _) => Choose(host.Exit);
        Place(exit, S(Side) + width - third);
        ClientSize = new Size(S(PanelWidth), exit.Bottom + S(Side));

        void Place(Control control, int x)
        {
            control.Location = new Point(x, y);
            Controls.Add(control);
        }
    }

    /// <summary>The one lock that the word doesn't end.</summary>
    void Hint(Control tile)
    {
        tile.AccessibleDescription = SettingsForm.MouseOnlyNote;
        _hints.SetToolTip(tile, SettingsForm.MouseOnlyNote);
    }

    /// <summary>Dev time: don't close when another window is clicked.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool StaysOpen { get; set; }

    int S(int logical) => this.Px(logical);

    string HowToLock => _host.DefaultMode switch { LockMode.KeyboardOnly => "Keyboard only, ", LockMode.MouseOnly => "Mouse only, ", _ => "" } +
        (_host.Paused ? "hotkey paused" : _host.Hotkey ?? "hotkey used by another app");

    static RoundButton Wide(string text, int width, bool primary = false)
    {
        var button = new RoundButton(text, primary);
        button.Width = width;
        return button;
    }

    /// <summary>Opens next to the padlock, on whichever side of it has room.</summary>
    /// <param name="icon">Where the padlock is, in real pixels; null when Windows can't tell.</param>
    public void OpenAt(Rectangle? icon)
    {
        // Windows are what they are created as, so both the window and (in Show) its controls are created inside
        // FixedScale. In between, its place is worked out in real pixels.
        nint handle;
        using (FixedScale.Begin()) handle = Handle;
        var at = icon ?? new Rectangle(Cursor.Position, Size.Empty);
        var screen = Screen.FromRectangle(at);
        SetWindowPos(handle, 0, screen.WorkingArea.Left, screen.WorkingArea.Top, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        GetWindowRect(handle, out var r);
        var size = new Size(r.Right - r.Left, r.Bottom - r.Top);
        var place = Beside(at, size, screen.WorkingArea, gap: size.Width * Side / PanelWidth);
        SetWindowPos(handle, 0, place.X, place.Y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        using var scale = FixedScale.Begin();
        _opened = Environment.TickCount64;
        PressedOutside(); // forgets the click that opened it
        Show();
        Activate();
        SetForegroundWindow(handle);
        _lock.Focus();
        if (StaysOpen) return;
        _watch.Tick += (_, _) => Watch();
        _watch.Start();
    }

    /// <summary>
    /// Losing the focus closes the panel, but that alone isn't enough: Windows can refuse it the focus, or the taskbar
    /// can take it back just after the click. So it asks again while it is new, and also closes when something else
    /// is clicked or comes to the front.
    /// </summary>
    void Watch()
    {
        if (_busy) return;
        nint front = GetForegroundWindow();
        if (PressedOutside()) Close();
        else if (Environment.TickCount64 - _opened < SettleMs)
        {
            if (front != Handle) SetForegroundWindow(Handle);
            _front = 0;
        }
        else if (_front == 0) _front = front;
        else if (front != _front && front != Handle && front != 0) Close();
    }

    bool PressedOutside()
    {
        bool pressed = false;
        foreach (var button in (ReadOnlySpan<Keys>)[Keys.LButton, Keys.RButton, Keys.MButton])
            pressed |= GetAsyncKeyState((int)button) != 0; // held, or pressed since the last look
        if (!pressed) return false;
        using var scale = FixedScale.Begin(); // the same measure for both
        return !Bounds.Contains(Cursor.Position);
    }

    static Point Beside(Rectangle icon, Size size, Rectangle area, int gap)
    {
        int above = Math.Min(icon.Top, area.Bottom) - size.Height - gap;
        int y = above >= area.Top ? above : Math.Max(icon.Bottom, area.Top) + gap;
        return new Point(
            Math.Clamp(icon.Left + (icon.Width - size.Width) / 2, area.Left + gap, Math.Max(area.Left + gap, area.Right - size.Width - gap)),
            Math.Clamp(y, area.Top + gap, Math.Max(area.Top + gap, area.Bottom - size.Height - gap)));
    }

    /// <summary>
    /// Closes first, so a lock never shows the panel and a prompt never sits behind it. The choice itself runs after
    /// the click is over: it may ask a question, and a screen reader would hang in its click until the answer.
    /// </summary>
    void Choose(Action then)
    {
        if (StaysOpen) return;
        var ui = SynchronizationContext.Current!;
        Close();
        ui.Post(_ => then(), null);
    }

    /// <summary>Happens even if the panel closes in the same moment; only what it shows depends on it still being there.</summary>
    void PauseChanged(bool pause)
    {
        if (_busy || pause == _host.Paused) return;
        _busy = true; // it may ask for the unlock word, which takes the focus away from here
        _host.TogglePause();
        _busy = false;
        if (IsDisposed) return;
        _pause.Checked = _host.Paused;
        _lock.Below = HowToLock;
        if (ActiveForm != this && !StaysOpen) Close();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        // Not from inside the message that took the focus away.
        if (!_busy && !StaysOpen && !Disposing && Environment.TickCount64 - _opened >= SettleMs) BeginInvoke(() => { if (!IsDisposed) Close(); });
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
        Close();
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _watch.Dispose();
            _hints.Dispose();
            Icon?.Dispose();
        }
        base.Dispose(disposing);
    }
}
