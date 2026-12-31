using System.Drawing.Drawing2D;

namespace ChildLock.Ui;

/// <summary>Colors and shapes for ChildLock's own windows. Light or dark follows the app's color mode.</summary>
internal static class Theme
{
    public static bool Dark => Application.IsDarkModeEnabled && !Contrast;

    /// <summary>A Windows contrast theme is on. Its colors are the user's choice and replace all of ours.</summary>
    static bool Contrast => SystemInformation.HighContrast;

    public static Color Window => Pick(Rgb(241, 241, 243), Rgb(20, 20, 21), SystemColors.Window);
    public static Color Tile => Pick(Rgb(255, 255, 255), Rgb(38, 38, 40), SystemColors.Window);
    public static Color TileEdge => Pick(Rgb(222, 222, 225), Rgb(69, 69, 72), SystemColors.WindowText);
    public static Color Divider => Pick(Rgb(234, 234, 236), Rgb(56, 56, 59), SystemColors.WindowText);
    public static Color Text => Pick(Rgb(27, 27, 27), Rgb(255, 255, 255), SystemColors.WindowText);
    public static Color DimText => Pick(Rgb(94, 94, 98), Rgb(190, 190, 193), SystemColors.WindowText);
    public static Color Field => Pick(Rgb(241, 241, 243), Rgb(24, 24, 25), SystemColors.Window);

    // Each of these means one thing, the same as on the badge.
    /// <summary>On, the main button, and where the keyboard is.</summary>
    public static Color Accent => Pick(Rgb(0, 103, 192), Rgb(96, 205, 255), SystemColors.Highlight);
    public static Color OnAccent => Pick(Rgb(255, 255, 255), Rgb(0, 0, 0), SystemColors.HighlightText);
    /// <summary>The lock, and what gets locked.</summary>
    public static Color Coral => Pick(Rgb(207, 54, 37), Rgb(255, 99, 82), SystemColors.WindowText);
    public static Color CoralFill => Pick(Rgb(253, 236, 233), Rgb(58, 35, 32), SystemColors.Highlight);
    public static Color OnCoralFill => Pick(Rgb(27, 27, 27), Rgb(255, 255, 255), SystemColors.HighlightText);
    /// <summary>Waiting: the countdown.</summary>
    public static Color Yellow => Pick(Rgb(157, 100, 0), Rgb(255, 185, 0), SystemColors.WindowText);

    public static Color Warning => Pick(Rgb(145, 86, 0), Rgb(252, 185, 65), SystemColors.WindowText);
    public static Color Error => Pick(Rgb(196, 43, 28), Rgb(255, 130, 118), SystemColors.WindowText);
    public static Color Button => Pick(Rgb(255, 255, 255), Rgb(55, 55, 58), SystemColors.Control);
    public static Color ButtonText => Pick(Rgb(27, 27, 27), Rgb(255, 255, 255), SystemColors.ControlText);
    public static Color ButtonBorder => Pick(Rgb(204, 204, 208), Rgb(78, 78, 82), SystemColors.ControlText);
    public static Color Key => Pick(Rgb(246, 246, 248), Rgb(61, 61, 64), SystemColors.Control);
    public static Color KeyEdge => Pick(Rgb(196, 196, 201), Rgb(18, 18, 19), SystemColors.ControlText);
    public static Color SwitchOff => Pick(Rgb(92, 92, 96), Rgb(200, 200, 203), SystemColors.WindowText);

    /// <summary>Corner radius of a tile, before scaling.</summary>
    public const int TileRadius = 14;

    public static Font Body => field ??= Make("Segoe UI", 10f);
    public static Font Small => field ??= Make("Segoe UI", 9f);
    public static Font Heading => field ??= Make("Segoe UI Semibold", 10f);
    public static Font Prompt => field ??= Make("Segoe UI", 12f, FontStyle.Bold);
    public static Font Title => field ??= Make("Segoe UI Semibold", 15f);

    /// <summary>Gives a window ChildLock's colors, title bar included (Windows 11; older ones keep theirs).</summary>
    public static void Apply(Form form)
    {
        form.BackColor = Window;
        form.ForeColor = Text;
        form.Font = Body;
        if (Contrast) return;
        form.FormCaptionBackColor = Window;
        form.FormCaptionTextColor = Text;
    }

    /// <summary>The ring around whatever the keyboard is on.</summary>
    public static void DrawFocus(Graphics g, RectangleF r, float radius, float width, Color? color = null)
    {
        using var pen = new Pen(color ?? Accent, width);
        using var path = RoundedRect(RectangleF.Inflate(r, -width / 2, -width / 2), radius);
        g.DrawPath(pen, path);
    }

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
        const int widestWindow = 500;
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

    public static Color Blend(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    static Color Rgb(int r, int g, int b) => Color.FromArgb(r, g, b);
}
