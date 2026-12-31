using System.Collections.Concurrent;
using PureTech.Tray;
using Menu = PureTech.Tray.Menu;

namespace ChildLock;

/// <summary>
/// The notification-area icon, its menu and notifications, through PureTech.Tray on its own thread.
/// Tray calls can wait on Explorer (or on a busy tray thread for up to 10 s), and ChildLock's UI thread
/// also runs the input hooks, so every call is handed to one background worker and the UI thread never
/// waits. Icon and tooltip changes that pile up are merged into one update.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    public const string AppId = "CrispTech.ChildLock";

    /// <summary>The app id up to 0.3.0. Its registration and Start menu shortcut are replaced by the new ones.</summary>
    public const string LegacyAppId = "PureTech.ChildLock";
    const string AppName = "ChildLock";
    const int MaxTooltip = 127;

    readonly Tray _tray;
    readonly BlockingCollection<Action> _work = [];
    readonly Thread _worker;
    readonly Lock _gate = new();
    readonly string? _appIcon;
    readonly bool _ownShortcut = !HasInstalledShortcut;
    Rgba? _icon;
    string? _tooltip;
    bool _flushQueued;

    /// <summary>
    /// The installer adds a Start menu shortcut for everyone that carries <see cref="AppId"/>. With it there,
    /// ChildLock needs none of its own.
    /// </summary>
    public static bool HasInstalledShortcut =>
        File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), AppName + ".lnk"));

    static TrayIcon() => Tray.Log += (message, e) => Diag.Log("tray: " + message + (e is null ? "" : " " + e.Message));

    /// <param name="clicked">A left click, with the icon's place on the screen if Windows tells. Runs on the tray thread.</param>
    /// <param name="iconFolder">Where the toast icon file is kept; null for the usual place.</param>
    public TrayIcon(Rgba icon, string tooltip, Menu menu, MenuTheme theme, Action<Rectangle?> clicked, string? iconFolder = null)
    {
        _tray = new Tray(icon, Clip(tooltip), menu)
        {
            // Registering for toasts writes a Start menu shortcut, which must stay the real copy's. A copy with its
            // own settings file goes without: it gets balloons, where a click runs the first button.
            AppId = iconFolder is null ? AppId : null,
            AppName = AppName,
            AppIcon = _appIcon = IconFactory.AppIconPath(iconFolder),
            AppShortcut = _ownShortcut,
            Theme = theme,
            OnClick = tray => clicked(tray.IconRect() is { } r ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : null),
        };
        _tray.Start();
        _worker = new Thread(Work) { IsBackground = true, Name = "childlock-tray" };
        _worker.Start();
        // First in the queue, so it is done before any toast registers the new id: a shortcut that still
        // carries the old id would be refused. Copies with their own settings file leave the real one alone.
        if (iconFolder is null) Enqueue(MoveRegistration);
    }

    void MoveRegistration()
    {
        bool moved = ToastRegistration.Unregister(LegacyAppId);
        // Registering without a shortcut also removes the one made before ChildLock was installed.
        bool second = !_ownShortcut && ToastRegistration.Info(AppId)?.ContainsKey("Shortcut") == true;
        if (!moved && !second) return;
        ToastRegistration.Register(AppId, AppName, _appIcon, _ownShortcut);
        Diag.Log($"toast registration updated moved={moved} own_shortcut={_ownShortcut}");
    }

    public void Update(Rgba? icon = null, string? tooltip = null)
    {
        lock (_gate)
        {
            if (icon is not null) _icon = icon;
            if (tooltip is not null) _tooltip = Clip(tooltip);
            if (_flushQueued) return;
            _flushQueued = true;
        }
        Enqueue(() =>
        {
            Rgba? nextIcon;
            string? nextTooltip;
            lock (_gate)
            {
                (nextIcon, nextTooltip) = (_icon, _tooltip);
                (_icon, _tooltip, _flushQueued) = (null, null, false);
            }
            _tray.Update(nextIcon, nextTooltip);
            _tray.RefreshMenu();
        });
    }

    /// <summary>A toast with optional buttons, or a balloon if toasts are off. Actions run on the tray thread.</summary>
    public void Notify(string title, string text, IReadOnlyList<(string Label, Action Run)>? actions = null, Action? onClick = null) =>
        Enqueue(() => _tray.Notify(title, text, actions, onClick));

    void Enqueue(Action call)
    {
        if (!_work.IsAddingCompleted) _work.TryAdd(call);
    }

    void Work()
    {
        foreach (var call in _work.GetConsumingEnumerable())
        {
            try
            {
                call();
            }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or IOException
                                          or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
            {
                Diag.Log("tray call failed: " + e.Message);
            }
        }
    }

    static string Clip(string text) => text.Length <= MaxTooltip ? text : text[..(MaxTooltip - 3)] + "...";

    public void Dispose()
    {
        _work.CompleteAdding();
        _worker.Join(TimeSpan.FromSeconds(2));
        _tray.Stop();
        _work.Dispose();
    }
}
