using System.Windows.Automation;

namespace ChildLock.Tests.Integration;

/// <summary>
/// Uses the real settings window the way a screen reader does. Nothing gets locked and no real key is pressed, so
/// these run everywhere, CI included. They never touch "Start at sign-in", which belongs to the PC, not to the
/// settings file.
/// </summary>
[Collection("ChildLock.exe")]
public sealed class SettingsWindowTests : AppWindowTests
{
    const string Hotkey = "Lock with, ";

    public SettingsWindowTests() : base(Start)
    {
        try
        {
            App.OpenSettings();
            Use("ChildLock Settings");
        }
        catch
        {
            Dispose(); // nobody else does after a failed constructor
            throw;
        }
    }

    [Fact]
    public void Looking_around_changes_nothing()
    {
        byte[] before = File.ReadAllBytes(App.SettingsPath);
        var written = File.GetLastWriteTimeUtc(App.SettingsPath);
        Press("Show the word");
        Press("Change the word");
        Press("Use this word");
        Press("More options");
        foreach (string name in new[] { "Hold to unlock", "Auto-lock", "Cleaning mode ends", "Sound" }) Find(name).SetFocus();
        Press("Back");
        Close();
        Assert.Equal(before, File.ReadAllBytes(App.SettingsPath));
        Assert.Equal(written, File.GetLastWriteTimeUtc(App.SettingsPath));
        Assert.Equal(Start, Saved);
    }

    [Fact]
    public void Every_switch_counts_at_once_and_changes_only_itself()
    {
        Press("More options");
        (string Name, Settings Expected)[] switches =
        [
            ("Typing dots", Start with { ShowTypingProgress = false }),
            ("Word in the tray tooltip", Start with { ShowWordInTooltip = true }),
            ("Ask for the word", Start with { RequireWordForSettings = true }),
            ("Badge", Start with { ShowBadge = true }),
            ("Way out on the badge", Start with { ShowWayOut = false }),
            ("Sound", Start with { SoundEnabled = true }),
        ];
        foreach (var (name, expected) in switches)
        {
            Toggle(name);
            WaitForSaved(expected);
            Toggle(name);
            WaitForSaved(Start);
        }
    }

    [Fact]
    public void Tiles_and_numbers_count_at_once()
    {
        ((SelectionItemPattern)Find("Lock only the keyboard").GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
        WaitForSaved(Start with { DefaultLockMode = LockMode.KeyboardOnly });
        Press("More: Countdown");
        WaitForSaved(Start with { DefaultLockMode = LockMode.KeyboardOnly, CountdownSeconds = 5 });
        Press("More options");
        Press("More: Auto-lock"); // from 7, which isn't one of the stops
        WaitForSaved(Start with { DefaultLockMode = LockMode.KeyboardOnly, CountdownSeconds = 5, IdleLockMinutes = 10 });
    }

    [Fact]
    public void Numbers_can_be_typed()
    {
        Press("More options");
        var box = Find("Auto-lock");
        Type(box, "33");
        Assert.Equal(Start, Saved); // not before Enter
        Key(box, VK_RETURN);
        WaitForSaved(Start with { IdleLockMinutes = 33 });
        Type(box, "soon");
        Key(box, VK_RETURN);
        Key(box, VK_UP);
        WaitForSaved(Start with { IdleLockMinutes = 34 });
    }

    [Fact]
    public void A_new_word_counts_when_it_is_finished()
    {
        Press("Change the word");
        var box = Find("Unlock word", ControlType.Edit);
        Type(box, "tig");
        Assert.Equal("dinosaur", Saved.UnlockWord);
        Type(box, "Tiger  Cub");
        Key(box, VK_RETURN);
        WaitForSaved(Start with { UnlockWord = "tiger cub" });
        Press("Show the word");
        Find("Unlock word: tiger cub", ControlType.Text);
    }

    [Fact]
    public void Escape_keeps_the_old_word_and_the_window()
    {
        Press("Change the word");
        var box = Find("Unlock word", ControlType.Edit);
        Type(box, "elephant");
        Key(box, VK_ESCAPE);
        Find("Unlock word, hidden", ControlType.Text);
        Assert.Equal(Start, Saved);
    }

    [Fact]
    public void A_word_that_cannot_be_typed_while_locked_is_refused()
    {
        Press("Change the word");
        var box = Find("Unlock word", ControlType.Edit);
        Type(box, "tiger!");
        Press("Use this word");
        Find("The unlock word can only contain letters A-Z, digits 0-9 and spaces.", ControlType.Text);
        Press("More options"); // has to stay, or the reason would be out of sight
        Find("Unlock word", ControlType.Edit);
        Assert.Equal(Start, Saved);
    }

    [Fact]
    public void Closing_the_window_finishes_the_word()
    {
        Press("Change the word");
        Type(Find("Unlock word", ControlType.Edit), "elephant");
        Close();
        WaitForSaved(Start with { UnlockWord = "elephant" });
    }

    [Fact]
    public void The_hotkey_works_while_the_window_is_open_but_not_while_recording()
    {
        Assert.False(IsFree(VK_F11));
        Press(Hotkey + Start.LockHotkey);
        Until(() => IsFree(VK_F11), "the hotkey to be off while recording");
        Key(Find(Hotkey + Start.LockHotkey), VK_ESCAPE);
        Until(() => !IsFree(VK_F11), "the hotkey to be back");
        Assert.Equal(Start, Saved);
    }

    [Fact]
    public void A_hotkey_another_app_owns_is_refused_and_a_free_one_taken()
    {
        Assert.True(RegisterHotKey(0, 1, CtrlAltShift, VK_F9));
        try
        {
            Press(Hotkey + Start.LockHotkey);
            Chord(Find(Hotkey + Start.LockHotkey), VK_F9);
            Find("Ctrl+Alt+Shift+F9 is already used by another app. Try other keys.", ControlType.Text);
            Assert.Equal(Start, Saved);

            Chord(Find(Hotkey + Start.LockHotkey), VK_F10); // still recording
            WaitForSaved(Start with { LockHotkey = "Ctrl+Alt+Shift+F10" });
            Until(() => !IsFree(VK_F10) && IsFree(VK_F11), "the new hotkey to replace the old one");
        }
        finally
        {
            UnregisterHotKey(0, 1);
        }
    }

    [Fact]
    public void A_hotkey_that_does_not_work_says_so()
    {
        Press(Hotkey + Start.LockHotkey); // off while recording, so another app can take it
        Until(() => RegisterHotKey(0, 1, CtrlAltShift, VK_F11), "the hotkey to be free");
        try
        {
            // Not Esc: if something took the focus meanwhile, recording is over already and Esc would close the window.
            Click(Find("Countdown", ControlType.Text));
            Find("Another app already uses these keys, so they don't lock. Click them to pick others.", ControlType.Text);
        }
        finally
        {
            UnregisterHotKey(0, 1);
        }
        Close();
        App.OpenSettings(); // tries again
        Use("ChildLock Settings");
        Until(() => !IsFree(VK_F11), "the hotkey to be back");
        Assert.False(Has("Another app already uses these keys, so they don't lock. Click them to pick others.", ControlType.Text));
    }

    [Fact]
    public void A_click_elsewhere_stops_recording()
    {
        Press(Hotkey + Start.LockHotkey);
        Until(() => IsFree(VK_F11), "the hotkey to be off while recording");
        Click(Find("Countdown", ControlType.Text));
        Until(() => !IsFree(VK_F11), "the hotkey to be back");
    }

    [Fact]
    public void Choosing_only_the_mouse_says_how_to_unlock()
    {
        const string note = "To unlock, press the hotkey again. The word doesn't work here.";
        Find(note, ControlType.Text);
        ((SelectionItemPattern)Find("Lock both, keyboard and mouse").GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
        Until(() => !Has(note, ControlType.Text), "the note to go");
    }

    [Fact]
    public void Asking_for_the_word_takes_it_out_of_the_tooltip()
    {
        const string note = "Not shown while \"Ask for the word\" is on.";
        Press("More options");
        Toggle("Word in the tray tooltip");
        Assert.False(Has(note, ControlType.Text));
        Toggle("Ask for the word");
        Find(note, ControlType.Text);
        Toggle("Ask for the word");
        Until(() => !Has(note, ControlType.Text), "the note to go");
    }

    [Fact]
    public void Escape_goes_back_before_it_closes()
    {
        Press("More options");
        Key(Find("Back"), VK_ESCAPE);
        Key(Find("More options"), VK_ESCAPE);
        WaitUntilClosed();
    }
}
