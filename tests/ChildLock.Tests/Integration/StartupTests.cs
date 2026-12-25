namespace ChildLock.Tests.Integration;

/// <summary>Starts the real exe but never locks anything, so these run everywhere, CI included.</summary>
[Collection("ChildLock.exe")]
public sealed class StartupTests
{
    /// <summary>
    /// Applying the dark theme makes Windows Forms notify a hidden window that it finds by a name every .NET
    /// process shares. With another such app open, that handled window messages early and 0.5.0 crashed at start.
    /// </summary>
    [Theory]
    [InlineData("dark")]
    [InlineData("light")]
    public void Starts_while_another_dotnet_app_is_running(string theme)
    {
        using var other = new AppHarness(countdownSeconds: 3, hotkey: "Ctrl+Alt+Shift+F9", theme: theme);
        using var app = new AppHarness(countdownSeconds: 3, hotkey: "Ctrl+Alt+Shift+F10", theme: theme);
        Assert.False(other.HasExited);
        Assert.False(app.HasExited);
    }
}
