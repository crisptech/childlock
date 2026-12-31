using System.Drawing.Imaging;
using ChildLock.Core;
using ChildLock.Ui;

namespace ChildLock;

/// <summary>
/// Dev-time helpers behind <c>--export-shots</c> and <c>--preview</c>. The pictures in the README come
/// straight from the real drawing code, without locking anything or touching the running copy.
/// </summary>
internal static class Previews
{
    /// <summary>Writes the badge, cleaning screen and icon pictures as PNG files.</summary>
    public static void Export(string folder)
    {
        Directory.CreateDirectory(folder);

        (string Name, BadgeContent Content)[] badges =
        [
            ("badge-countdown", BadgeSet.Countdown(2, 3)),
            ("badge-locked", BadgeSet.Locked(LockMode.Full)),
            ("badge-dots", BadgeSet.Locked(LockMode.Full) with { Dots = 3 }),
            ("badge-wayout", BadgeSet.Locked(LockMode.Full, wayOut: true)),
            ("badge-keyboard", BadgeSet.Locked(LockMode.KeyboardOnly)),
            ("badge-mouse", BadgeSet.Locked(LockMode.MouseOnly)),
            ("badge-holding", BadgeSet.Holding(0.6)),
        ];
        foreach (var (name, content) in badges)
        {
            using var badge = BadgeForm.Render(content, 2f);
            badge.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
        }

        using (var cleaning = new Bitmap(1280, 720, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(cleaning))
            {
                g.Clear(Color.Black);
                CleaningOverlay.PaintNote(g, cleaning.Size, 1.25f, "To finish, type your unlock word or hold Ctrl+Alt+L for 3 seconds.",
                    "Ends by itself in 0:42", note: 1, timeLeft: 0.7);
            }
            cleaning.Save(Path.Combine(folder, "cleaning.png"), ImageFormat.Png);
        }

        (string Name, bool Locked, Color? Color)[] icons =
        [
            ("ready", false, null), ("locked", true, null), ("paused", false, IconFactory.PausedColor), ("app", true, IconFactory.UnlockedColor),
        ];
        foreach (var (name, locked, color) in icons)
        {
            foreach (int size in new[] { 16, 24, 32, 64, 256 })
            {
                using var icon = IconFactory.Draw(size, locked, color);
                icon.Save(Path.Combine(folder, $"icon-{name}-{size}.png"), ImageFormat.Png);
            }
        }
    }

    /// <summary>One of the app's windows on its own, with default settings: "settings", "prompt", "message" or "panel".</summary>
    public static Form? Window(string name) => name switch
    {
        "settings" => new SettingsForm(new PreviewHost()),
        "prompt" => new WordPromptForm(UnlockWord.Default, "open Settings"),
        "message" => MessageForm.Sample(),
        "panel" => new TrayPanel(new PreviewHost()) { StartPosition = FormStartPosition.CenterScreen, StaysOpen = true },
        _ => null,
    };

    /// <summary>Remembers changes only until the window closes.</summary>
    sealed class PreviewHost : ISettingsHost, IPanelHost
    {
        public Settings Settings { get; private set; } = new();
        public bool StartAtLogin { get; private set; }

        public string? Change(Func<Settings, Settings> change)
        {
            Settings = change(Settings).Normalize();
            return null;
        }

        public string? SetStartAtLogin(bool on)
        {
            StartAtLogin = on;
            return null;
        }

        public string? HotkeyProblem => null;
        public void RecordingHotkey(bool on) { }

        public string? Hotkey => Paused ? null : Settings.LockHotkey;
        public LockMode DefaultMode => Settings.DefaultLockMode;
        public bool Paused { get; private set; }
        public bool AutoLock => Settings.IdleLockMinutes > 0;
        public string? NewVersion => null;
        public void Lock(LockMode mode) { }
        public void TogglePause() => Paused = !Paused;
        public void OpenSettings() { }
        public void GetNewVersion() { }
        public void Exit() { }
    }
}
