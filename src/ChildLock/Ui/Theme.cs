using System.Drawing.Drawing2D;

namespace ChildLock.Ui;

/// <summary>Colors and shapes for ChildLock's own windows. Light or dark follows the app's color mode.</summary>
internal static class Theme
{
    public static bool Dark => Application.IsDarkModeEnabled && !Contrast;

    /// <summary>A Windows contrast theme is on. Its colors are the user's choice and replace all of ours.</summary>
    static bool Contrast => SystemInformation.HighContrast;

    public static Color Window => Pick(Rgb(243, 243, 243), Rgb(32, 32, 32), SystemColors.Window);
    public static Color Card => Pick(Rgb(251, 251, 251), Rgb(43, 43, 43), SystemColors.Window);
    public static Color CardBorder => Pick(Rgb(229, 229, 229), Rgb(29, 29, 29), SystemColors.WindowText);
    public static Color Divider => Pick(Rgb(234, 234, 234), Rgb(56, 56, 56), SystemColors.WindowText);
    public static Color Text => Pick(Rgb(27, 27, 27), Rgb(255, 255, 255), SystemColors.WindowText);
    public static Color DimText => Pick(Rgb(96, 96, 96), Rgb(190, 190, 190), SystemColors.WindowText);
    public static Color Accent => Pick(Rgb(0, 103, 192), Rgb(96, 205, 255), SystemColors.Highlight);
    public static Color OnAccent => Pick(Rgb(255, 255, 255), Rgb(0, 0, 0), SystemColors.HighlightText);
    public static Color Warning => Pick(Rgb(157, 93, 0), Rgb(252, 185, 65), SystemColors.WindowText);
    public static Color Error => Pick(Rgb(196, 43, 28), Rgb(255, 130, 118), SystemColors.WindowText);
    public static Color Button => Pick(Rgb(251, 251, 251), Rgb(55, 55, 55), SystemColors.Control);
    public static Color ButtonText => Pick(Rgb(27, 27, 27), Rgb(255, 255, 255), SystemColors.ControlText);
    public static Color ButtonBorder => Pick(Rgb(204, 204, 204), Rgb(72, 72, 72), SystemColors.ControlText);
    public static Color SwitchOff => Pick(Rgb(92, 92, 92), Rgb(200, 200, 200), SystemColors.WindowText);

    public static Font Body => field ??= Make("Segoe UI", 10f);
    public static Font Small => field ??= Make("Segoe UI", 9f);
    public static Font Heading => field ??= Make("Segoe UI Semibold", 10f);
    public static Font Prompt => field ??= Make("Segoe UI", 12f, FontStyle.Bold);
    public static Font Title => field ??= Make("Segoe UI Semibold", 15f);

    /// <summary>
    /// The "Text size" from Windows' accessibility settings, 1 to 2.25, read once at start. Whole windows grow
    /// with it, so nothing gets clipped; it stops where Settings would become wider than the screen.
    /// </summary>
    public static float TextScale => _textScale ??= FitToScreen(ReadTextSize());
    static float? _textScale;

    /// <summary>Dev time: use this text size instead of the Windows setting. Call before showing anything.</summary>
    public static void OverrideTextSize(int percent) => _textScale = FitToScreen(percent);

    static int ReadTextSize()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility");
        return key?.GetValue("TextScaleFactor") as int? ?? 100;
    }

    static float FitToScreen(int percent)
    {
        const int widestWindow = 620;
        using var screen = Graphics.FromHwnd(0);
        float room = (Screen.PrimaryScreen?.WorkingArea.Width ?? 1920) / (widestWindow * screen.DpiX / 96f);
        return Math.Clamp(percent / 100f, 1f, Math.Clamp(room, 1f, 2.25f));
    }

    static Font Make(string family, float points, FontStyle style = FontStyle.Regular) => new(family, points * TextScale, style);

    static Color Pick(Color light, Color dark, Color contrast) => Contrast ? contrast : Dark ? dark : light;
    /// <summary>Moves a color toward white (amount above 0) or black (below 0); 1 or -1 goes all the way.</summary>
    public static Color Shade(Color color, float amount)
    {
        int target = amount > 0 ? 255 : 0;
        float t = Math.Abs(amount);
        return Color.FromArgb(color.A, Mix(color.R), Mix(color.G), Mix(color.B));
        int Mix(int channel) => (int)Math.Round(channel + (target - channel) * t);
    }

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    static Color Rgb(int r, int g, int b) => Color.FromArgb(r, g, b);
}
