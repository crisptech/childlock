using System.Drawing.Drawing2D;
using ChildLock.Core;

namespace ChildLock.Ui;

/// <summary>
/// A radio button drawn as a tile with a picture. Only the painting differs, so arrow keys, clicks and screen
/// readers work as for any radio button.
/// </summary>
internal sealed class ChoiceTile : RadioButton
{
    bool _hover;

    public LockMode Mode { get; }

    public ChoiceTile(LockMode mode, string text, string name, Size size)
    {
        Mode = mode;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        AutoSize = false;
        Size = size;
        Text = text;
        AccessibleName = name;
        Font = Theme.Body;
        Cursor = Cursors.Hand;
        Margin = Padding.Empty;
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        Invalidate();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Window);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;

        var fill = Checked ? Theme.CoralFill : _hover ? Theme.Blend(Theme.Tile, Theme.Key, 0.6f) : Theme.Tile;
        var picture = Checked ? (SystemInformation.HighContrast ? Theme.OnCoralFill : Theme.Coral) : Theme.DimText;
        float line = Checked ? this.Px(2) : 1;
        var shape = RectangleF.Inflate(ClientRectangle, -line / 2, -line / 2);
        using (var path = Theme.RoundedRect(shape, this.Px(Theme.TileRadius)))
        using (var brush = new SolidBrush(fill))
        using (var edge = new Pen(Checked ? Theme.Coral : Theme.TileEdge, line))
        {
            g.FillPath(brush, path);
            g.DrawPath(edge, path);
        }
        if (Focused && ShowFocusCues)
            Theme.DrawFocus(g, RectangleF.Inflate(shape, -this.Px(3), -this.Px(3)), this.Px(Theme.TileRadius - 3), this.Px(2));

        // The picture and the text below it, centered together.
        float icon = this.Px(26), gap = this.Px(8), text = TextRenderer.MeasureText(g, Text, Font).Height;
        float top = (Height - icon - gap - text) / 2;
        var box = new RectangleF((Width - icon) / 2, top, icon, icon);
        if (Mode == LockMode.Full) Glyphs.DrawBoth(g, box, picture);
        else Glyphs.Draw(g, Mode == LockMode.KeyboardOnly ? Glyphs.Keyboard : Glyphs.Mouse, box, picture);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, (int)(top + icon + gap), Width, (int)Math.Ceiling(text)), Checked ? Theme.OnCoralFill : Theme.Text, fill,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
}
