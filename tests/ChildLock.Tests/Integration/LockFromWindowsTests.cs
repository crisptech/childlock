using System.Windows.Automation;

namespace ChildLock.Tests.Integration;

/// <summary>Locks that start while one of ChildLock's own windows is open. Like the other lock tests, these take over the PC for seconds.</summary>
[Trait("Category", "Integration")]
[Collection("ChildLock.exe")]
public sealed class LockFromWindowsTests() : AppWindowTests(Start with { CountdownSeconds = 1, DefaultLockMode = LockMode.Full })
{
    [Fact]
    public void The_hotkey_locks_with_settings_open_and_drops_a_half_typed_word()
    {
        App.OpenSettings();
        Use("ChildLock Settings");
        Press("Change the word");
        Type(Find("Unlock word", ControlType.Edit), "eleph");
        Inject.Chord(AppHarness.HotkeyVks);
        App.WaitFor("state=Locked");
        WaitUntilClosed();
        Inject.Type(Start.UnlockWord);
        App.WaitFor("state=Unlocked reason=UnlockWord");
        Assert.Equal(Start.UnlockWord, Saved.UnlockWord);
    }

    [Theory]
    [InlineData("Lock now", "mode=Full")]
    [InlineData("Lock only the keyboard", "mode=KeyboardOnly")]
    [InlineData("Lock only the mouse", "mode=MouseOnly")]
    [InlineData("Cleaning mode", "mode=Cleaning")]
    public void Each_panel_button_locks_what_it_says(string button, string mode)
    {
        InPanel(() => Press(button));
        Assert.Contains(mode, App.WaitFor("state=Locked"));
        WaitUntilClosed();
        // A mouse-only lock leaves the keyboard alone, so there the hotkey unlocks and the word would just be typed.
        if (mode == "mode=MouseOnly") Inject.Chord(AppHarness.HotkeyVks);
        else Inject.Type(Start.UnlockWord);
        App.WaitFor("state=Unlocked");
    }
}
