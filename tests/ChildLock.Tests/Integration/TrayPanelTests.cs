using System.Windows.Automation;

namespace ChildLock.Tests.Integration;

/// <summary>The panel a left click on the padlock opens. Its lock buttons are in <see cref="LockIntegrationTests"/>.</summary>
[Collection("ChildLock.exe")]
public sealed class TrayPanelTests() : AppWindowTests(Start)
{
    [Fact]
    public void Pausing_frees_the_hotkey()
    {
        Assert.False(IsFree(VK_F11));
        InPanel(() => Toggle("Pause hotkey"));
        Until(() => IsFree(VK_F11), "the hotkey to be off");
        InPanel(() => Toggle("Pause hotkey"));
        Until(() => !IsFree(VK_F11), "the hotkey to be back");
        Assert.Equal(Start, Saved);
    }

    [Fact]
    public void A_default_of_one_device_leaves_a_button_for_both()
    {
        InPanel(() =>
        {
            Find("Lock both, keyboard and mouse");
            Find("Lock only the keyboard");
            Assert.False(Has("Lock only the mouse", ControlType.Button)); // "Lock now" does that already
        });
    }

    [Fact]
    public void The_panel_says_that_pausing_stops_auto_lock_too() => InPanel(() => Find("Also pauses auto-lock.", ControlType.Text));

    /// <summary>The taskbar and its hidden icons can take the focus back just after a click there.</summary>
    [Fact]
    public void The_panel_stays_when_it_loses_the_focus_while_opening()
    {
        for (int good = 0, tries = 0; good < 3; tries++)
        {
            uint input = LastInput;
            try
            {
                ClickPadlock();
                Use("ChildLock menu");
                SayFocusIsLost();
                Thread.Sleep(350);
                Assert.True(IsOpen, $"closed at once, try {tries + 1}");
                ClickPadlock();
                WaitUntilClosed();
                good++;
            }
            // Someone using this PC meanwhile closes the panel, as it should. That try says nothing.
            catch (Exception) when (input != LastInput && tries < 10) { }
            Thread.Sleep(350); // the click that closed it doesn't open it again
        }
    }

    [Fact]
    public void Settings_opens_and_the_panel_closes()
    {
        InPanel(() => Press("Settings"));
        WaitUntilClosed();
        Use("ChildLock Settings");
    }

    [Fact]
    public void Exit_ends_the_app()
    {
        InPanel(() => Press("Exit"));
        Until(() => App.HasExited, "ChildLock to exit");
    }
}

[Collection("ChildLock.exe")]
public sealed class ProtectedTrayPanelTests() : AppWindowTests(Start with { RequireWordForSettings = true })
{
    [Fact]
    public void Exit_asks_for_the_word_first()
    {
        InPanel(() => Press("Exit"));
        WaitUntilClosed();
        Use("ChildLock"); // the question
        Type(Find("Unlock word", ControlType.Edit), "wrong");
        Press("OK");
        Find("That's not the unlock word. Try again.", ControlType.Text);
        Assert.False(App.HasExited);
        Type(Find("Unlock word", ControlType.Edit), Start.UnlockWord);
        Press("OK");
        Until(() => App.HasExited, "ChildLock to exit");
    }
}
