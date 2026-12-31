using ChildLock.Core;
using ChildLock.Ui;
using static ChildLock.Native.NativeMethods;

namespace ChildLock;

/// <summary>What the settings window can ask of the app. Each change is applied and saved at once.</summary>
internal interface ISettingsHost
{
    Settings Settings { get; }
    bool StartAtLogin { get; }

    /// <summary>Returns null on success or a message to show; then nothing has changed.</summary>
    string? Change(Func<Settings, Settings> change);

    /// <inheritdoc cref="Change"/>
    string? SetStartAtLogin(bool on);

    /// <summary>Why the lock hotkey does nothing right now, or null when it works.</summary>
    string? HotkeyProblem { get; }

    /// <summary>The lock hotkey is off while a new one is being recorded.</summary>
    void RecordingHotkey(bool on);
}

/// <summary>
/// The settings window: the five things people change on the first page, everything else behind "More options".
/// There is no Save button; every change counts right away.
/// </summary>
internal sealed class SettingsForm : Form
{
    const int TileWidth = 430;
    const int Side = 20;
    const int Gap = 10;

    /// <summary>The keyboard still types into other apps then, so ChildLock doesn't read the word.</summary>
    public const string MouseOnlyNote = "To unlock, press the hotkey again. The word doesn't work here.";

    readonly ISettingsHost _host;
    readonly WordField _word;
    readonly KeycapBox _hotkey;
    readonly Label _hotkeyNote;
    readonly ChoiceTile[] _modes;
    readonly Label _modeNote;
    readonly Label _tooltipNote;
    readonly Stepper _countdown = new(StepValues.Countdown, "second", "Countdown");
    readonly Stepper _hold = new(StepValues.Hold, "second", "Hold to unlock");
    readonly Stepper _idle = new(StepValues.Idle, "minute", "Auto-lock");
    readonly Stepper _cleaning = new(StepValues.Cleaning, "second", "Cleaning mode ends");
    readonly ToggleSwitch _dots = new();
    readonly ToggleSwitch _tooltipWord = new();
    readonly ToggleSwitch _protect = new();
    readonly ToggleSwitch _badge = new();
    readonly ToggleSwitch _wayOut = new();
    readonly ToggleSwitch _sound = new();
    readonly ToggleSwitch _startAtLogin = new();
    readonly ToggleSwitch _admin = new();
    readonly ToggleSwitch _updates = new();
    readonly Page _basics;
    readonly Page _more;
    readonly Control _header;
    readonly RoundButton _moreButton;
    readonly IconButton _back;
    bool _syncing;
    bool _closing;
    bool _toldAboutWord;

    public SettingsForm(ISettingsHost host)
    {
        _host = host;
        Text = "ChildLock Settings";
        Icon = IconFactory.TrayIcon(locked: true, paused: false);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ShowInTaskbar = true;
        Theme.Apply(this);

        int width = S(TileWidth);
        // No padding on the right: that is where the scroll bar goes.
        _basics = new Page(new Padding(S(Side), S(14), 0, S(16)));
        _more = new Page(new Padding(S(Side), 0, 0, S(16))) { Visible = false };

        // ---- first page
        _word = new WordField(width, host.Settings.UnlockWord, word => host.Change(s => s with { UnlockWord = word }));

        _hotkey = new KeycapBox("Lock with", S(254));
        _hotkey.Describe("Press Space, then the keys you want.");
        var hotkey = new Tile(width);
        _hotkeyNote = hotkey.AddRow("Lock with", null, _hotkey, (g, box) => Glyphs.Draw(g, Glyphs.Keyboard, box, Theme.Coral));
        _hotkey.RecordingChanged += on =>
        {
            Tile.Say(_hotkeyNote, null, error: false);
            host.RecordingHotkey(on);
            ShowNotes();
        };
        _hotkey.Accept = keys =>
        {
            string? problem = keys.Validate() ?? host.Change(s => s with { LockHotkey = keys.ToString() });
            Tile.Say(_hotkeyNote, problem, error: true);
            return problem is null;
        };

        int third = (width - S(Gap) * 2) / 3;
        var size = new Size(third, S(88));
        _modes =
        [
            new ChoiceTile(LockMode.Full, "Both", "Lock both, keyboard and mouse", size),
            new ChoiceTile(LockMode.KeyboardOnly, "Keyboard", "Lock only the keyboard", size),
            new ChoiceTile(LockMode.MouseOnly, "Mouse", "Lock only the mouse", size),
        ];
        var modes = new Panel { Size = new Size(width, size.Height), AccessibleName = "What to lock", AccessibleRole = AccessibleRole.Grouping };
        for (int i = 0; i < _modes.Length; i++)
        {
            var choice = _modes[i];
            choice.Location = new Point(i == 2 ? width - third : i * (third + S(Gap)), 0);
            choice.CheckedChanged += (_, _) =>
            {
                if (choice.Checked) Apply(s => s with { DefaultLockMode = choice.Mode }, null);
            };
            modes.Controls.Add(choice);
        }
        _modeNote = new Label
        {
            Text = MouseOnlyNote, AutoSize = true, MaximumSize = new Size(width - S(8), 0), Font = Theme.Small, ForeColor = Theme.DimText,
            Margin = new Padding(S(4), 0, 0, S(Gap)), Visible = false,
        };

        var countdown = new Tile(width);
        Number(countdown, "Countdown", null, "Time to step back before the lock starts. Off locks at once.", _countdown, (s, v) => s with { CountdownSeconds = v },
            (g, box) => Glyphs.Draw(g, Glyphs.Stopwatch, box, Theme.Yellow));

        // It belongs to Windows more than to locking, but it is what everyone sets first.
        var start = new Tile(width);
        var startNote = start.AddRow("Start at sign-in", null, Named(_startAtLogin, "Start at sign-in", Elevation.IsElevated
            ? "Starts with admin rights, without Windows asking each time." : "Starts without admin rights, the way it runs now."),
            (g, box) => Glyphs.Draw(g, Glyphs.Power, box, Theme.DimText));
        _startAtLogin.CheckedChanged += (_, _) =>
        {
            if (_syncing) return;
            Cursor = Cursors.WaitCursor;
            string? problem = host.SetStartAtLogin(_startAtLogin.Checked);
            Cursor = Cursors.Default;
            Tile.Say(startNote, problem, error: true);
            if (problem is not null) Sync();
        };

        _moreButton = new RoundButton("More options", glyph: Glyphs.ChevronRight) { Anchor = AnchorStyles.None, Margin = new Padding(0, S(6), 0, 0) };
        _moreButton.Click += (_, _) => Go(_more);
        Fill(_basics, _word, hotkey, modes, _modeNote, countdown, start, _moreButton);

        // ---- more options
        var unlocking = new Tile(width);
        Number(unlocking, "Hold to unlock", "Hold the hotkey instead of typing.", null, _hold, (s, v) => s with { UnlockHoldSeconds = v });
        Switch(unlocking, "Typing dots", "Shows a dot for each correct letter.", null, _dots, (s, on) => s with { ShowTypingProgress = on });
        _tooltipNote = Switch(unlocking, "Word in the tray tooltip", "Point at the padlock if you forget it.", null, _tooltipWord, (s, on) => s with { ShowWordInTooltip = on });
        Switch(unlocking, "Ask for the word", "Before Settings, pausing and exiting.", null, _protect, (s, on) => s with { RequireWordForSettings = on });

        var locked = new Tile(width);
        Switch(locked, "Badge", null, "Shows a small badge while locked. The countdown always shows.", _badge, (s, on) => s with { ShowBadge = on });
        Switch(locked, "Way out on the badge", "Adds \"Ctrl+Alt+Del unlocks\". Older kids can read it too.", null, _wayOut, (s, on) => s with { ShowWayOut = on });
        Switch(locked, "Sound", null, "Plays a short chime when locking and unlocking.", _sound, (s, on) => s with { SoundEnabled = on });

        var byItself = new Tile(width);
        Number(byItself, "Auto-lock", "When nobody uses the PC.", null, _idle, (s, v) => s with { IdleLockMinutes = v });
        Number(byItself, "Cleaning mode ends", "Off means only when you unlock.", null, _cleaning, (s, v) => s with { CleaningAutoEndSeconds = v });

        var windows = new Tile(width);
        Switch(windows, "Run as administrator", "Locks admin windows such as Task Manager too.", null, _admin, (s, on) => s with { RunAsAdmin = on }, AskToRestart);
        Switch(windows, "Check for updates", "Asks GitHub once a day.", "When off, ChildLock only checks if you choose it in the tray menu.", _updates, (s, on) => s with { CheckForUpdates = on });

        Fill(_more, Heading("Unlocking", first: true), unlocking, Heading("While locked"), locked, Heading("Automatic"), byItself, Heading("Windows"), windows,
            new Label
            {
                Text = $"ChildLock {Application.ProductVersion} by Crisp Tech", AutoSize = true, Font = Theme.Small, ForeColor = Theme.DimText,
                Anchor = AnchorStyles.None, Margin = new Padding(0, S(6), 0, 0),
            });

        _back = new IconButton(Glyphs.Back, "Back") { Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, S(8), 0) };
        _back.Click += (_, _) => Go(_basics);
        var header = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Top, Padding = new Padding(S(Side - 6), S(8), S(Side), S(4)), Visible = false };
        header.Controls.Add(_back);
        header.Controls.Add(new Label { Text = "More options", AutoSize = true, Font = Theme.Title, Anchor = AnchorStyles.Left, Margin = Padding.Empty });
        _header = header;

        // Docking works from the last control added to the first: the header claims its space, the page gets the rest.
        Controls.Add(_basics);
        Controls.Add(_more);
        Controls.Add(_header);

        Sync();
        ClickAwayFinishes(this);
        ClientSize = new Size(width + S(Side) * 2, S(100));
        FitPage();
        foreach (var page in new[] { _basics, _more })
            page.Content.SizeChanged += (_, _) => { if (page.Visible) FitPage(); };
    }

    int S(int logical) => this.Px(logical);

    // ---- building ---------------------------------------------------------------------------------------------

    void Fill(Page page, params Control[] parts)
    {
        foreach (var part in parts)
        {
            if (part is Tile or Panel) part.Margin = new Padding(0, 0, 0, S(Gap));
            page.Content.Controls.Add(part);
        }
    }

    Label Heading(string text, bool first = false) => new()
    {
        Text = text, AutoSize = true, Font = Theme.Heading, ForeColor = Theme.Text, Margin = new Padding(S(4), S(first ? 4 : 10), 0, S(6)),
    };

    static T Named<T>(T control, string name, string? help) where T : Control
    {
        control.AccessibleName = name;
        if (help is not null) control.Describe(help);
        return control;
    }

    /// <param name="help">For screen readers only, where the name says enough on screen.</param>
    Label Switch(Tile tile, string title, string? description, string? help, ToggleSwitch toggle, Func<Settings, bool, Settings> change, Func<bool, bool>? ask = null)
    {
        var note = tile.AddRow(title, description, Named(toggle, title, string.Join(' ', new[] { description, help }.OfType<string>())));
        toggle.CheckedChanged += (_, _) =>
        {
            if (_syncing) return;
            if (ask is null) Apply(s => change(s, toggle.Checked), note);
            // After the click is over, or a screen reader would hang in it until the question is answered.
            else BeginInvoke(() =>
            {
                if (ask(toggle.Checked)) Apply(s => change(s, toggle.Checked), note);
                else Sync();
            });
        };
        return note;
    }

    void Number(Tile tile, string title, string? description, string? help, Stepper stepper, Func<Settings, int, Settings> change, Action<Graphics, RectangleF>? picture = null)
    {
        stepper.Describe(string.Join(' ', new[] { description, help }.OfType<string>()));
        var note = tile.AddRow(title, description, stepper, picture);
        stepper.ValueChanged += () => Apply(s => change(s, stepper.Value), note);
    }

    // ---- changes ----------------------------------------------------------------------------------------------

    void Apply(Func<Settings, Settings> change, Label? note)
    {
        if (_syncing) return;
        string? problem = _host.Change(change);
        if (note is not null) Tile.Say(note, problem, error: true);
        if (problem is not null) Sync();
        else ShowNotes();
    }

    /// <summary>Shows what is really set, for example after a change was refused.</summary>
    public void Sync()
    {
        if (_syncing) return;
        _syncing = true;
        var s = _host.Settings;
        _hotkey.Value = s.ParsedHotkey;
        foreach (var choice in _modes) choice.Checked = choice.Mode == s.DefaultLockMode;
        _countdown.Value = s.CountdownSeconds;
        _hold.Value = s.UnlockHoldSeconds;
        _idle.Value = s.IdleLockMinutes;
        _cleaning.Value = s.CleaningAutoEndSeconds;
        _dots.Checked = s.ShowTypingProgress;
        _tooltipWord.Checked = s.ShowWordInTooltip;
        _protect.Checked = s.RequireWordForSettings;
        _badge.Checked = s.ShowBadge;
        _wayOut.Checked = s.ShowWayOut;
        _sound.Checked = s.SoundEnabled;
        _startAtLogin.Checked = _host.StartAtLogin;
        _admin.Checked = s.RunAsAdmin;
        _updates.Checked = s.CheckForUpdates;
        _syncing = false;
        ShowNotes();
    }

    /// <summary>Lines about settings that change what another one does.</summary>
    void ShowNotes()
    {
        var s = _host.Settings;
        if (!_hotkey.Recording) Tile.Say(_hotkeyNote, _host.HotkeyProblem, error: false);
        _modeNote.Visible = s.DefaultLockMode == LockMode.MouseOnly;
        Tile.Say(_tooltipNote, s.ShowWordInTooltip && !s.WordInTooltip ? "Not shown while \"Ask for the word\" is on." : null, error: false);
    }

    /// <summary>Admin rights need a restart, which would otherwise close this window out of the blue.</summary>
    bool AskToRestart(bool on) => !on || Elevation.IsElevated || MessageForm.Show("Run as administrator",
        MessageForm.RestartQuestion, "Restart now", "Not now", this);

    // ---- pages and window -------------------------------------------------------------------------------------

    void Go(Page page)
    {
        if (!_word.Commit()) return; // the reason is on this page
        SuspendLayout();
        _header.Visible = page == _more;
        _more.Visible = page == _more;
        _basics.Visible = page == _basics;
        ResumeLayout();
        FitPage();
        if (page == _more) _back.Focus();
        else _moreButton.Focus();
    }

    /// <summary>As tall as the page, unless the screen is smaller; then the page scrolls.</summary>
    void FitPage()
    {
        bool more = _header.Visible || _more.Visible;
        int wanted = (more ? _header.PreferredSize.Height : 0) + (more ? _more : _basics).Content.PreferredSize.Height;
        var area = IsHandleCreated ? Screen.FromControl(this).WorkingArea : Screen.FromPoint(Cursor.Position).WorkingArea;
        int height = Math.Min(wanted, area.Height - S(48));
        if (ClientSize.Height == height) return;
        ClientSize = new Size(ClientSize.Width, height);
        if (IsHandleCreated) FitToScreen();
    }

    /// <summary>Labels and tiles don't take the focus, so a click on them has to finish the word or a new hotkey itself.</summary>
    void ClickAwayFinishes(Control parent, bool inWord = false)
    {
        foreach (Control control in parent.Controls)
        {
            bool word = inWord || control == _word;
            if (!control.CanSelect || control is Panel)
            {
                control.MouseDown += (_, _) =>
                {
                    _hotkey.StopRecording();
                    if (!word) _word.Commit();
                };
            }
            ClickAwayFinishes(control, word);
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
        if (_more.Visible) Go(_basics);
        else Close();
        return true;
    }

    /// <summary>For a lock: closes without taking over a half-typed word.</summary>
    public void Dismiss()
    {
        _closing = true;
        _word.Cancel();
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Closing the window counts as "done" for a typed word. One that can't be used keeps it open, once.
        if (!_closing && e.CloseReason == CloseReason.UserClosing && !_word.Commit() && !_toldAboutWord)
        {
            _toldAboutWord = true;
            e.Cancel = true;
        }
        base.OnFormClosing(e);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        // Here rather than in an event, because only here do sizes count in this window's own scale.
        if (m.Msg == WM_DISPLAYCHANGE || (m.Msg == WM_SETTINGCHANGE && m.WParam == SPI_SETWORKAREA)) FitToScreen();
    }

    /// <summary>Keeps the whole window on the screen, also after a scale or resolution change.</summary>
    void FitToScreen()
    {
        var area = Screen.FromControl(this).WorkingArea;
        int height = Math.Min(Height, area.Height);
        Bounds = new Rectangle(
            Math.Clamp(Left, area.Left, Math.Max(area.Left, area.Right - Width)),
            Math.Clamp(Top, area.Top, Math.Max(area.Top, area.Bottom - height)), Width, height);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Icon?.Dispose();
        base.Dispose(disposing);
    }
}
