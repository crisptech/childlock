using System.Drawing.Text;

namespace ChildLock.Ui;

/// <summary>Pictures from the icon font that ships with Windows 10 and 11, drawn at any size and color.</summary>
internal static class Glyphs
{
    public const string FontName = "Segoe MDL2 Assets";
    public const string Keyboard = "\uE765";
    public const string Mouse = "\uE962";
    public const string Broom = "\uEA99";
    public const string Stopwatch = "\uE916";
    public const string Pencil = "\uE70F";
    public const string Check = "\uE73E";
    public const string Eye = "\uE7B3";
    public const string EyeOff = "\uED1A";
    public const string Minus = "\uE738";
    public const string Plus = "\uE710";
    public const string ChevronRight = "\uE76C";
    public const string Back = "\uE72B";
    public const string Power = "\uE7E8";

    /// <summary>A keyboard and a mouse side by side, centered on the box and each as tall as it.</summary>
    public static void DrawBoth(Graphics g, RectangleF box, Color color)
    {
        float apart = box.Height * 0.65f;
        Draw(g, Keyboard, box with { X = box.X - apart * 0.88f }, color);
        Draw(g, Mouse, box with { X = box.X + apart }, color);
    }

    /// <summary>Draws a glyph centered on <paramref name="box"/>, as tall as it.</summary>
    public static void Draw(Graphics g, string glyph, RectangleF box, Color color)
    {
        using var font = new Font(FontName, box.Height, FontStyle.Regular, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color);
        using var center = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoClip | StringFormatFlags.NoWrap,
        };
        var hint = g.TextRenderingHint;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.DrawString(glyph, font, brush, RectangleF.Inflate(box, box.Width, box.Height), center);
        g.TextRenderingHint = hint;
    }
}
