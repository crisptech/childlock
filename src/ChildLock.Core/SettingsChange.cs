namespace ChildLock.Core;

/// <summary>What the app has to redo after a change in Settings, so one switch never disturbs the rest.</summary>
public readonly record struct SettingsChange(bool Any, bool Hotkey, bool AutoLock, bool Updates, bool AdminTurnedOn)
{
    public static SettingsChange Between(Settings before, Settings after) => new(
        Any: before != after,
        Hotkey: before.ParsedHotkey != after.ParsedHotkey,
        AutoLock: before.IdleLockMinutes != after.IdleLockMinutes,
        Updates: before.CheckForUpdates != after.CheckForUpdates,
        AdminTurnedOn: after.RunAsAdmin && !before.RunAsAdmin);
}
