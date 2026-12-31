using System.ComponentModel;
using ChildLock.Core;
using ChildLock.Native;
using ChildLock.Ui;
using Microsoft.Win32;
using PureTech.Tray;
using Menu = PureTech.Tray.Menu;

namespace ChildLock;

/// <summary>The running app: tray icon, hotkey, hooks, badges and the timers that drive them.</summary>
internal sealed class TrayContext : ApplicationContext
{
    const int RehookEveryTicks = 20; // 20 x 250 ms = 5 s
    const int SecureDesktopMissesToUnlock = 2;
    const int FirstUpdateCheckMs = 30_000;
    const int UpdateCheckMs = 24 * 60 * 60 * 1000;
    const int HeldKeyWaitMs = 10_000; // longest the hooks stay after an unlock, waiting for held keys to come up

    /// <summary>What the tray menu shows; read on the tray's own thread, so it is replaced, never changed.</summary>
    sealed record MenuState(LockState State, bool Paused, string? Accelerator, string? NewVersion, bool LocksAll, bool AutoLock);

    readonly AppOptions _options;
    readonly SynchronizationContext _ui;
    readonly LockStateMachine _machine = new();
    readonly InputGate _gate;
    readonly InputHooks _hooks;
    readonly HotkeyWindow _hotkeyWindow;
    readonly BadgeSet _badges = new();
    readonly CleaningOverlay _cleaning = new();
    readonly TouchShield _touchShield = new();
    readonly TrayIcon _tray;
    readonly Rgba _readyIcon = IconFactory.TrayPixels(locked: false, paused: false);
    readonly Rgba _lockedIcon = IconFactory.TrayPixels(locked: true, paused: false);
    readonly Rgba _pausedIcon = IconFactory.TrayPixels(locked: false, paused: true);
    readonly System.Windows.Forms.Timer _countdownTimer = new() { Interval = 1000 };
    readonly System.Windows.Forms.Timer _watchdogTimer = new() { Interval = 250 };
    readonly System.Windows.Forms.Timer _idleTimer = new() { Interval = 5000 };
    readonly System.Windows.Forms.Timer _holdTimer = new() { Interval = 50 };
    readonly System.Windows.Forms.Timer _releaseTimer = new() { Interval = 50 };
    readonly System.Windows.Forms.Timer _updateTimer = new();

    Settings _settings;
    SettingsForm? _settingsForm;
    TrayPanel? _panel;
    long _panelClosed;
    volatile MenuState _menu = new(LockState.Unlocked, false, null, null, true, false);
    bool _hotkeyRegistered;
    bool _idleFired;
    bool _wasLocked;
    bool _prompting;
    bool _exiting;
    int _watchdogTicks;
    int _secureDesktopMisses;
    long _releaseDeadline;
    string? _newVersion;
    bool _checkingForUpdate;
    bool _updateAsked;
    UpdateResult? _heldUpdate;

    public TrayContext(AppOptions options, bool elevationDeclined)
    {
        _options = options;
        _ui = SynchronizationContext.Current ?? throw new InvalidOperationException("No UI context");
        _settings = SettingsStore.Load(options.SettingsPath);

        _gate = new InputGate(_machine, _settings.UnlockWord, SystemState.HeldInput);
        ApplyGateSettings();
        _hooks = new InputHooks(_gate);
        InputHooks.Warm();

        // State changes can happen inside a hook callback; defer the UI work so the callback returns fast.
        _machine.StateChanged += (state, reason) => Post(() => OnStateChanged(state, reason));
        _machine.CountdownChanged += seconds => Post(() => _badges.ShowCountdown(seconds));
        _gate.WordProgressChanged += typed => Post(() => OnWordProgress(typed));
        _gate.HoldingChanged += holding => Post(() => OnHoldingChanged(holding));
        _gate.KeyBlocked += () =>
        {
            if (_machine.Mode == LockMode.Cleaning) Post(_cleaning.Brighten);
        };
        _cleaning.TimeUp += _machine.CleaningTimeUp;

        _hotkeyWindow = new HotkeyWindow(options.MutexName);
        _hotkeyWindow.Pressed += () => _machine.HotkeyPressed(_settings.CountdownSeconds, _settings.DefaultLockMode);
        _hotkeyWindow.ShowSettingsRequested += OpenSettings;
        _hotkeyWindow.QuitRequested = AcceptQuit;
        _countdownTimer.Tick += (_, _) => _machine.Tick();
        _watchdogTimer.Tick += (_, _) => Watchdog();
        _idleTimer.Tick += (_, _) => CheckIdle();
        _holdTimer.Tick += (_, _) => PollHold();
        _releaseTimer.Tick += (_, _) => ReleaseTick();
        _updateTimer.Tick += (_, _) => UpdateTick();
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        RegisterHotkey();
        _menu = SnapshotMenu();
        // A copy run with its own settings file keeps its toast icon beside that file, never in the real folder.
        _tray = new TrayIcon(_readyIcon, TooltipText(), BuildMenu(), MenuThemeFor(options.Theme), icon => Post(() => TogglePanel(icon)),
            options.CustomSettingsPath ? Path.GetDirectoryName(options.SettingsPath) : null);
        ApplyIdleTimer();
        ApplyUpdateTimer();
        UpdateTray();
        Diag.Log($"started settings={options.SettingsPath} hotkey={_settings.LockHotkey} registered={_hotkeyRegistered} " +
                 $"elevated={Elevation.IsElevated} default_desktop={SystemState.IsDefaultDesktopActive()}");

        (string, Action)[] openSettings = [("Open Settings", () => Post(OpenSettings))];
        if (!_hotkeyRegistered)
            _tray.Notify("Lock hotkey unavailable",
                $"{_settings.LockHotkey} is already used by another app. Pick a different hotkey in Settings.", openSettings);
        else if (!_settings.FirstRunDone)
            _tray.Notify("ChildLock is running",
                $"Press {_settings.LockHotkey} to lock the keyboard and mouse. Type \"{_settings.UnlockWord}\" to unlock.", openSettings);

        if (elevationDeclined)
            _tray.Notify("Running without admin rights",
                "Input aimed at admin windows such as Task Manager isn't blocked. You can turn admin rights back on in Settings.",
                [("Use admin rights", () => Post(RestartElevated)), ("Not now", () => { })]);

        if (!_settings.FirstRunDone)
            SaveSettings(_settings with { FirstRunDone = true });

        if (!options.CustomSettingsPath)
            Task.Run(RepairStartupTask);
    }

    /// <summary>Runs on the UI thread later, unless ChildLock is exiting by then.</summary>
    void Post(Action action) => _ui.Post(_ => { if (!_exiting) action(); }, null);

    // ---- locking ----------------------------------------------------------------------------------------------

    void Lock(LockMode mode) => _machine.TrayLock(_settings.CountdownSeconds, mode);

    void OnStateChanged(LockState state, LockReason reason)
    {
        Diag.Log($"state={state} reason={reason} mode={_machine.Mode}");
        // A countdown or lock that already ended before this ran needs no UI; its own Unlocked change cleans up.
        if (state != LockState.Unlocked && state != _machine.State)
        {
            UpdateTray();
            return;
        }
        switch (state)
        {
            case LockState.CountingDown:
                _settingsForm?.Dismiss();
                _panel?.Close();
                if (!TryInstallHooks()) return;
                _badges.ShowCountdown(_machine.SecondsLeft);
                _countdownTimer.Start();
                StartWatchdog();
                break;

            case LockState.Locked:
                _countdownTimer.Stop();
                _settingsForm?.Dismiss();
                _panel?.Close();
                if (!TryInstallHooks()) return;
                _hooks.Stats.Reset();
                SystemState.KeepAwake(true);
                // Cleaning mode covers every screen itself, which stops touch the same way.
                if (_machine.Mode == LockMode.Cleaning)
                    _cleaning.Show(_settings.CleaningAutoEndSeconds, CleaningHint());
                else if (_machine.Mode.BlocksMouse())
                    _touchShield.Show();
                _badges.ShowLocked(_machine.Mode, visible: _settings.ShowBadge && _machine.Mode != LockMode.Cleaning, _settings.ShowWayOut);
                StartWatchdog();
                _wasLocked = true;
                if (_settings.SoundEnabled) Chimes.PlayLock();
                break;

            case LockState.Unlocked:
                StopLockUi();
                if (_wasLocked)
                {
                    Diag.Log($"lock session {_hooks.Stats}");
                    if (_settings.SoundEnabled) Chimes.PlayUnlock();
                    _wasLocked = false;
                }
                if (_heldUpdate is { } held) OnUpdateChecked(held);
                break;
        }
        UpdateTray();
    }

    void StopLockUi()
    {
        _countdownTimer.Stop();
        _watchdogTimer.Stop();
        _holdTimer.Stop();
        ReleaseHooks();
        SystemState.KeepAwake(false);
        _badges.Hide();
        _cleaning.Hide();
        _touchShield.Hide();
    }

    /// <summary>
    /// Removes the hooks, but not while a key that was down at the unlock is still held (the hotkey after
    /// holding it, or the last letter of the word): the gate keeps swallowing that key until it is released,
    /// so it never repeats into the app that has focus. Everything else passes through meanwhile.
    /// </summary>
    void ReleaseHooks()
    {
        if (_exiting || !_gate.Swallowing)
        {
            _releaseTimer.Stop();
            _hooks.Uninstall();
            return;
        }
        _releaseDeadline = Environment.TickCount64 + HeldKeyWaitMs;
        _releaseTimer.Start();
    }

    /// <summary>Every 50 ms after an unlock, until the held keys are up or the wait runs out.</summary>
    void ReleaseTick()
    {
        // A new countdown or lock has taken the hooks over.
        if (_machine.State != LockState.Unlocked)
        {
            _releaseTimer.Stop();
            return;
        }
        if (_gate.Swallowing && Environment.TickCount64 < _releaseDeadline) return;
        _releaseTimer.Stop();
        _gate.StopSwallowing();
        _hooks.Uninstall();
    }

    string CleaningHint() => _settings.UnlockHoldSeconds > 0
        ? $"To finish, type your unlock word or hold {_settings.LockHotkey} for {_settings.UnlockHoldSeconds} seconds."
        : "To finish, type your unlock word.";

    bool TryInstallHooks()
    {
        try
        {
            _hooks.Install();
            return true;
        }
        catch (Win32Exception e)
        {
            Diag.Log("hook install failed: " + e.Message);
            _tray.Notify("Couldn't lock", "Windows refused the input hook: " + e.Message);
            _machine.ForceUnlock(LockReason.HookFailed);
            return false;
        }
    }

    void OnWordProgress(int typed)
    {
        if (_settings.ShowTypingProgress && _machine.State == LockState.Locked)
            _badges.SetDots(typed);
    }

    void OnHoldingChanged(bool holding)
    {
        if (holding && _machine.State == LockState.Locked)
        {
            _holdTimer.Start();
            _badges.SetHold(true, _gate.HoldProgress);
            return;
        }
        _holdTimer.Stop();
        _badges.SetHold(false, 0);
    }

    /// <summary>Every 50 ms while the hotkey is held: completes the hold even without key auto-repeat.</summary>
    void PollHold()
    {
        _gate.Poll();
        if (_machine.State == LockState.Locked)
            _badges.SetHold(true, _gate.HoldProgress);
    }

    void StartWatchdog()
    {
        _watchdogTicks = 0;
        _secureDesktopMisses = 0;
        _watchdogTimer.Start();
    }

    /// <summary>Every 250 ms while counting down or locked.</summary>
    void Watchdog()
    {
        // Ctrl+Alt+Del can't be blocked by any app. When its screen shows, step aside so you're never stuck.
        if (SystemState.IsDefaultDesktopActive())
        {
            _secureDesktopMisses = 0;
        }
        else if (++_secureDesktopMisses >= SecureDesktopMissesToUnlock)
        {
            _machine.ForceUnlock(LockReason.SecureDesktop);
            return;
        }

        if (_machine.State == LockState.Locked && ++_watchdogTicks % RehookEveryTicks == 0)
        {
            try
            {
                _hooks.Reinstall();
                Diag.Log("rehooked");
            }
            catch (Win32Exception e)
            {
                Diag.Log("rehook failed, keeping old hooks: " + e.Message);
            }
        }
        _touchShield.EnsureTopmost();
        _cleaning.EnsureTopmost();
        _badges.EnsureTopmost();
    }

    void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect)
            Post(() => _machine.ForceUnlock(LockReason.SessionLocked));
    }

    void OnDisplaySettingsChanged(object? sender, EventArgs e) => Post(() =>
    {
        Diag.Log("displays changed");
        _touchShield.Rebuild(); // before the badges, which belong on top of it
        _badges.Rebuild();
        _cleaning.Rebuild();
    });

    void CheckIdle()
    {
        uint idleMs = SystemState.IdleMilliseconds();
        uint limitMs = (uint)_settings.IdleLockMinutes * 60_000;
        if (idleMs < limitMs)
        {
            _idleFired = false;
            return;
        }
        if (_idleFired || _machine.State != LockState.Unlocked || _prompting) return;
        _idleFired = true;
        _machine.IdleElapsed(_settings.CountdownSeconds, _settings.DefaultLockMode);
    }

    void ApplyIdleTimer()
    {
        _idleFired = false;
        _idleTimer.Enabled = _settings.IdleLockMinutes > 0;
    }

    // ---- hotkey, pause and settings ---------------------------------------------------------------------------

    void ApplyGateSettings()
    {
        _gate.SetUnlockWord(_settings.UnlockWord);
        _gate.SetHotkey(_settings.ParsedHotkey);
        _gate.SetHoldSeconds(_settings.UnlockHoldSeconds);
    }

    void RegisterHotkey()
    {
        _hotkeyRegistered = !_machine.Paused && _hotkeyWindow.Register(_settings.ParsedHotkey);
    }

    void TogglePause()
    {
        bool pause = !_machine.Paused;
        if (pause && !Authorized("pause the lock hotkey")) return;
        _machine.Paused = pause;
        if (pause) _hotkeyWindow.Unregister();
        else RegisterHotkey();
        _settingsForm?.Sync();
        UpdateTray();
    }

    /// <summary>When "Ask for the unlock word" is on, only someone who knows it gets past here.</summary>
    bool Authorized(string action)
    {
        if (!_settings.RequireWordForSettings) return true;
        if (_prompting) return false;
        _prompting = true;
        try
        {
            using var scale = FixedScale.Begin();
            using var prompt = new WordPromptForm(_settings.UnlockWord, action);
            return prompt.ShowDialog() == DialogResult.OK && _machine.State == LockState.Unlocked;
        }
        finally
        {
            _prompting = false;
        }
    }

    /// <summary>
    /// ChildLock.exe --quit, which the installer uses. A lock or countdown is never dropped for it. The unlock word
    /// isn't asked: only a program with at least the same rights gets here, and that could end the process anyway.
    /// </summary>
    bool AcceptQuit()
    {
        bool accept = _machine.State == LockState.Unlocked && !_prompting;
        Diag.Log($"quit requested accepted={accept}");
        if (accept) Post(() => { if (_machine.State == LockState.Unlocked) ExitThread(); });
        return accept;
    }

    void OpenSettings()
    {
        if (_machine.State != LockState.Unlocked) return;
        if (_settingsForm is not null)
        {
            _settingsForm.Activate();
            return;
        }
        if (!Authorized("open Settings") || _settingsForm is not null) return;

        if (!_hotkeyRegistered) RegisterHotkey(); // the other app may be gone by now
        using var scale = FixedScale.Begin();
        _settingsForm = new SettingsForm(new SettingsHost(this));
        _settingsForm.FormClosed += (_, _) =>
        {
            _settingsForm?.Dispose();
            _settingsForm = null;
            if (_exiting) return;
            RegisterHotkey(); // in case it closed while recording a new one
            UpdateTray();
        };
        _settingsForm.Show();
        _settingsForm.Activate();
    }

    /// <summary>Applies one change from the settings window, right away, and redoes only what it touches.</summary>
    string? ApplySettings(Settings settings)
    {
        settings = settings.Normalize();
        var change = SettingsChange.Between(_settings, settings);
        if (!change.Any) return null;
        // Test a new hotkey first, so the window can say if another app owns it.
        if (change.Hotkey && !_machine.Paused && !_hotkeyWindow.Register(settings.ParsedHotkey))
            return $"{settings.LockHotkey} is already used by another app. Try other keys.";

        SaveSettings(settings);
        ApplyGateSettings();
        if (change.Hotkey) RegisterHotkey();
        if (change.AutoLock) ApplyIdleTimer();
        if (change.Updates) ApplyUpdateTimer();
        if (change.AdminTurnedOn && !Elevation.IsElevated) Post(RestartElevated);
        UpdateTray();
        return null;
    }

    sealed class SettingsHost(TrayContext app) : ISettingsHost
    {
        public Settings Settings => app._settings;
        public bool StartAtLogin { get; private set; } = StartupTask.RegisteredCommand() is not null;
        public string? Change(Func<Settings, Settings> change) => app.ApplySettings(change(app._settings));

        public string? SetStartAtLogin(bool on)
        {
            string? problem = on ? StartupTask.Enable(Environment.ProcessPath!) : StartupTask.Disable();
            if (problem is null) StartAtLogin = on;
            return problem;
        }

        public string? HotkeyProblem => app._machine.Paused ? "Paused. Turn the hotkey back on from the padlock."
            : app._hotkeyRegistered ? null : "Another app already uses these keys, so they don't lock. Click them to pick others.";

        public void RecordingHotkey(bool on)
        {
            if (on) app._hotkeyWindow.Unregister();
            else app.RegisterHotkey();
        }
    }

    /// <summary>Starts an elevated copy that takes over from this one. Windows shows its admin prompt.</summary>
    void RestartElevated()
    {
        if (Elevation.IsElevated) return;
        if (!Elevation.SelfElevateEnabled)
        {
            Diag.Log("restart elevated skipped: this build doesn't elevate");
            return;
        }
        SaveSettings(_settings with { RunAsAdmin = true });
        var result = Elevation.Relaunch([.. _options.PassThrough, "--no-elevate", "--replace", Environment.ProcessId.ToString()]);
        Diag.Log($"restart elevated result={result}");
        switch (result)
        {
            case RelaunchResult.Started:
                ExitThread();
                break;
            case RelaunchResult.Declined:
                SaveSettings(_settings with { RunAsAdmin = false });
                _settingsForm?.Sync();
                break;
            case RelaunchResult.Failed:
                _tray.Notify("Couldn't restart with admin rights", "ChildLock keeps running without them.");
                break;
        }
    }

    void SaveSettings(Settings settings)
    {
        _settings = settings.Normalize();
        try
        {
            SettingsStore.Save(_options.SettingsPath, _settings);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _tray.Notify("Couldn't save settings", e.Message);
        }
        UpdateTray();
    }

    /// <summary>If the exe moved since "Start at sign-in" was turned on, point it at the new place.</summary>
    void RepairStartupTask()
    {
        try
        {
            StartupTask.Repair(Environment.ProcessPath!);
        }
        catch (Exception e) when (e is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            Diag.Log("startup task check failed: " + e.Message);
        }
    }

    // ---- updates ----------------------------------------------------------------------------------------------

    void ApplyUpdateTimer()
    {
        _updateTimer.Stop();
        if (!_settings.CheckForUpdates) return;
        _updateTimer.Interval = FirstUpdateCheckMs;
        _updateTimer.Start();
    }

    void UpdateTick()
    {
        _updateTimer.Interval = UpdateCheckMs;
        CheckForUpdate(asked: false);
    }

    /// <param name="asked">From the menu, which always gets an answer. An automatic check only speaks up for news.</param>
    void CheckForUpdate(bool asked)
    {
        _updateAsked |= asked;
        if (_checkingForUpdate) return;
        _checkingForUpdate = true;
        Diag.Log($"update check started asked={asked}");
        Task.Run(async () =>
        {
            var result = await UpdateCheck.RunAsync(Application.ProductVersion);
            Post(() => OnUpdateChecked(result));
        });
    }

    void OnUpdateChecked(UpdateResult result)
    {
        // Nothing pops up over a lock; the answer waits for the unlock.
        if (_machine.State != LockState.Unlocked)
        {
            _heldUpdate = result;
            return;
        }
        _heldUpdate = null;
        _checkingForUpdate = false;
        bool asked = _updateAsked;
        _updateAsked = false;
        Diag.Log($"update check status={result.Status} version={result.Version ?? "none"} error={result.Error ?? "none"}");

        switch (result.Status)
        {
            case UpdateStatus.Newer:
                _newVersion = result.Version;
                UpdateTray();
                if (!asked && !UpdateCheck.IsNews(result.Version!, _settings.NotifiedVersion)) return;
                Diag.Log($"update notice shown version={result.Version}");
                _tray.Notify($"ChildLock {result.Version} is out", $"You have {Application.ProductVersion}. The download page says what is new.",
                    [("Open download page", () => Post(OpenDownloadPage))], () => Post(OpenDownloadPage));
                if (UpdateCheck.IsNews(result.Version!, _settings.NotifiedVersion))
                    SaveSettings(_settings with { NotifiedVersion = result.Version });
                break;
            case UpdateStatus.UpToDate when asked:
                _tray.Notify("ChildLock is up to date", $"{Application.ProductVersion} is the newest version.");
                break;
            case UpdateStatus.Failed when asked:
                _tray.Notify("Couldn't check for updates", "GitHub didn't give a usable answer. Check your internet connection and try again.");
                break;
        }
    }

    /// <summary>
    /// Through Explorer, because ChildLock usually has admin rights and a browser it started itself would get them too.
    /// </summary>
    static void OpenDownloadPage()
    {
        try
        {
            string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            using var _ = System.Diagnostics.Process.Start(explorer, [UpdateCheck.DownloadPage]);
            Diag.Log("download page opened");
        }
        catch (Win32Exception e)
        {
            Diag.Log("couldn't open the download page: " + e.Message);
        }
    }

    // ---- tray -------------------------------------------------------------------------------------------------

    Menu BuildMenu()
    {
        bool Unlocked() => _menu.State == LockState.Unlocked;
        return new Menu(
            new Item(() => _menu.State switch
            {
                LockState.Locked => "Locked",
                LockState.CountingDown => "Locking...",
                _ => "Lock now" + _menu.Accelerator,
            }, () => Post(() => Lock(_settings.DefaultLockMode))) { EnabledWhen = Unlocked },
            // "Lock now" does this already, unless Settings makes it lock only one of them.
            new Item("Lock keyboard and mouse", () => Post(() => Lock(LockMode.Full))) { EnabledWhen = Unlocked, VisibleWhen = () => !_menu.LocksAll },
            new Item("Lock only", new Menu(
                new Item("Keyboard", () => Post(() => Lock(LockMode.KeyboardOnly))),
                new Item("Mouse", () => Post(() => Lock(LockMode.MouseOnly))))) { EnabledWhen = Unlocked },
            new Item("Cleaning mode", () => Post(() => Lock(LockMode.Cleaning))) { EnabledWhen = Unlocked },
            Item.Separator,
            new Item("Settings...", () => Post(OpenSettings)) { EnabledWhen = Unlocked },
            new Item(() => _menu.AutoLock ? "Pause hotkey and auto-lock" : "Pause hotkey", () => Post(TogglePause)) { CheckedWhen = () => _menu.Paused, EnabledWhen = Unlocked },
            new Item(() => _menu.NewVersion is { } version ? $"Get ChildLock {version}" : "Check for updates", () => Post(() =>
            {
                if (_newVersion is null) CheckForUpdate(asked: true);
                else OpenDownloadPage();
            })) { EnabledWhen = Unlocked },
            Item.Separator,
            new Item("Exit", () => Post(() =>
            {
                if (_machine.State == LockState.Unlocked && Authorized("exit ChildLock")) ExitThread();
            })) { EnabledWhen = Unlocked });
    }

    /// <summary>A left click on the padlock. The right click opens the full menu.</summary>
    void TogglePanel(Rectangle? icon)
    {
        if (_panel is { } open)
        {
            open.Close();
            return;
        }
        // The click that closes an open panel is also a click on the padlock; it must not open it again.
        if (Environment.TickCount64 - _panelClosed < 300 || _machine.State != LockState.Unlocked || _prompting) return;
        using (FixedScale.Begin()) _panel = new TrayPanel(new PanelHost(this));
        _panel.FormClosed += (_, _) =>
        {
            _panel?.Dispose();
            _panel = null;
            _panelClosed = Environment.TickCount64;
        };
        _panel.OpenAt(icon);
    }

    sealed class PanelHost(TrayContext app) : IPanelHost
    {
        public string? Hotkey => app._hotkeyRegistered ? app._settings.LockHotkey : null;
        public LockMode DefaultMode => app._settings.DefaultLockMode;
        public bool Paused => app._machine.Paused;
        public bool AutoLock => app._settings.IdleLockMinutes > 0;
        public string? NewVersion => app._newVersion;
        public void Lock(LockMode mode) => app.Lock(mode);
        public void TogglePause() => app.TogglePause();
        public void OpenSettings() => app.OpenSettings();
        public void GetNewVersion() => OpenDownloadPage();

        public void Exit()
        {
            if (app.Authorized("exit ChildLock") && app._machine.State == LockState.Unlocked) app.ExitThread();
        }
    }

    MenuState SnapshotMenu() =>
        new(_machine.State, _machine.Paused, _hotkeyRegistered ? "\t" + _settings.LockHotkey : null, _newVersion,
            _settings.DefaultLockMode == LockMode.Full, _settings.IdleLockMinutes > 0);

    static MenuTheme MenuThemeFor(SystemColorMode mode) => mode switch
    {
        SystemColorMode.Dark => MenuTheme.Dark,
        SystemColorMode.Classic => MenuTheme.Light,
        _ => MenuTheme.Auto,
    };

    string TooltipText()
    {
        string status = _machine.State switch
        {
            LockState.Locked => _machine.Mode switch
            {
                LockMode.KeyboardOnly => "keyboard locked",
                LockMode.MouseOnly => "mouse locked",
                LockMode.Cleaning => "cleaning mode",
                _ => "locked",
            },
            LockState.CountingDown => "locking...",
            _ when _machine.Paused => "hotkey paused",
            _ => "ready",
        };
        string lockLine = _machine.Paused ? "Lock from this menu"
            : _hotkeyRegistered ? $"Lock: {_settings.LockHotkey}"
            : "Lock hotkey unavailable";
        string text = $"ChildLock: {status}\n{lockLine}";
        return _settings.WordInTooltip ? text + $"\nUnlock word: {_settings.UnlockWord}" : text;
    }

    void UpdateTray()
    {
        _menu = SnapshotMenu();
        var icon = _machine.State == LockState.Locked ? _lockedIcon : _machine.Paused ? _pausedIcon : _readyIcon;
        _tray?.Update(icon, TooltipText());
    }

    protected override void ExitThreadCore()
    {
        _exiting = true;
        _machine.ForceUnlock(LockReason.Exit);
        StopLockUi();
        _hooks.Dispose();
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _countdownTimer.Dispose();
        _watchdogTimer.Dispose();
        _idleTimer.Dispose();
        _holdTimer.Dispose();
        _releaseTimer.Dispose();
        _updateTimer.Dispose();
        _hotkeyWindow.Dispose();
        _settingsForm?.Dismiss();
        _panel?.Close();
        _badges.Dispose();
        _cleaning.Dispose();
        _touchShield.Dispose();
        _tray.Dispose();
        Diag.Log("exit");
        base.ExitThreadCore();
    }
}
