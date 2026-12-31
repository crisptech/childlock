namespace ChildLock.Tests;

public sealed class SettingsChangeTests
{
    static readonly Settings Before = new() { RunAsAdmin = false };

    [Fact]
    public void Nothing_changed_means_nothing_to_do() =>
        Assert.Equal(default, SettingsChange.Between(Before, Before with { }));

    [Fact]
    public void A_switch_leaves_hotkey_timer_and_updates_alone() =>
        Assert.Equal(new SettingsChange(true, false, false, false, false), SettingsChange.Between(Before, Before with { SoundEnabled = true }));

    [Fact]
    public void Each_part_is_noticed_on_its_own()
    {
        Assert.Equal(new SettingsChange(true, true, false, false, false), SettingsChange.Between(Before, Before with { LockHotkey = "Ctrl+Alt+K" }));
        Assert.Equal(new SettingsChange(true, false, true, false, false), SettingsChange.Between(Before, Before with { IdleLockMinutes = 5 }));
        Assert.Equal(new SettingsChange(true, false, false, true, false), SettingsChange.Between(Before, Before with { CheckForUpdates = true }));
        Assert.Equal(new SettingsChange(true, false, false, false, true), SettingsChange.Between(Before, Before with { RunAsAdmin = true }));
    }

    [Fact]
    public void Turning_admin_off_restarts_nothing() =>
        Assert.False(SettingsChange.Between(Before with { RunAsAdmin = true }, Before).AdminTurnedOn);
}
