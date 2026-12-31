using System.ComponentModel;

namespace ChildLock.Ui;

/// <summary>A button that looks like a tile: a picture above its text, or beside it when it has a second line.</summary>
internal sealed class TileButton : PaintedButton
{
    readonly Action<Graphics, RectangleF> _picture;
    string? _below;

    /// <param name="below">A second, smaller line. Puts the picture on the left.</param>
    public TileButton(string text, string name, Size size, Action<Graphics, RectangleF> picture, string? below = null)
    {
        _picture = picture;
        _below = below;
        Text = text;
        AccessibleName = name;
        AccessibleDescription = below;
        Size = size;
        Cursor = Cursors.Hand;
        Margin = Padding.Empty;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? Below
    {
        get => _below;
        set
        {
            AccessibleDescription = _below = value;
            Invalidate();
        }
    }

    protected override void Draw(Graphics g, Color behind)
    {
        var fill = Hover || Down ? Theme.Blend(Theme.Tile, Theme.Key, Down ? 1 : 0.6f) : Theme.Tile;
        var shape = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        using (var path = Theme.RoundedRect(shape, this.Px(Theme.TileRadius)))
        using (var brush = new SolidBrush(fill))
        using (var edge = new Pen(Theme.TileEdge))
        {
            g.FillPath(brush, path);
            g.DrawPath(edge, path);
        }
        if (ShowsFocus) Theme.DrawFocus(g, shape, this.Px(Theme.TileRadius), this.Px(2));

        const TextFormatFlags line = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        if (_below is null)
        {
            float icon = this.Px(24), gap = this.Px(7), text = TextRenderer.MeasureText(g, Text, Font).Height, top = (Height - icon - gap - text) / 2;
            _picture(g, new RectangleF((Width - icon) / 2, top, icon, icon));
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, (int)(top + icon + gap), Width, (int)Math.Ceiling(text)), Theme.Text, fill, line | TextFormatFlags.HorizontalCenter);
            return;
        }
        float side = this.Px(18), size = this.Px(28), x = side + size + this.Px(16);
        _picture(g, new RectangleF(side, (Height - size) / 2, size, size));
        int first = TextRenderer.MeasureText(g, Text, Theme.Title).Height, second = TextRenderer.MeasureText(g, _below, Theme.Small).Height;
        int y = (Height - first - second) / 2, width = (int)(Width - x - this.Px(8));
        TextRenderer.DrawText(g, Text, Theme.Title, new Rectangle((int)x, y, width, first), Theme.Text, fill, line | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, _below, Theme.Small, new Rectangle((int)x, y + first, width, second), Theme.DimText, fill, line | TextFormatFlags.NoPadding);
    }
}
