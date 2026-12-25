using System.Windows.Forms.Automation;

namespace ChildLock.Ui;

internal static class ControlExtensions
{
    /// <summary>A design size in real pixels: grows with the display scale and with the Windows text size.</summary>
    public static int Px(this Control control, int logical) =>
        (int)Math.Round(control.LogicalToDeviceUnits(logical) * Theme.TextScale);

    /// <summary>What a screen reader says after the control's name.</summary>
    public static void Describe(this Control control, string text)
    {
        control.AccessibleDescription = text;
        control.QueryAccessibilityHelp += (_, e) => e.HelpString = text;
        // A number box is a frame around the edit field that gets the focus.
        foreach (Control inner in control.Controls)
        {
            inner.AccessibleDescription = text;
            inner.QueryAccessibilityHelp += (_, e) => e.HelpString = text;
        }
    }

    /// <summary>Has a screen reader say something that just appeared, such as an error.</summary>
    public static void Announce(this Control control, string text)
    {
        if (text.Length == 0 || !control.IsHandleCreated) return;
        control.AccessibilityObject.RaiseAutomationNotification(
            AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, text);
    }
}
