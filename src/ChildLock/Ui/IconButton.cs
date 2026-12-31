using System.ComponentModel;

namespace ChildLock.Ui;

/// <summary>A round button with a picture instead of text. Its name is for screen readers and the hover hint.</summary>
internal sealed class IconButton : PaintedButton
{
    static readonly ToolTip Hints = new();

    public IconButton(string glyph, string name, bool filled = false, int size = 34)
    {
        Filled = filled;
        Size = new Size(this.Px(size), this.Px(size));
        Cursor = Cursors.Hand;
        Set(glyph, name);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Glyph { get; private set; } = "";

    /// <summary>Always shows its circle, not only while the mouse is on it.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Filled { get; set; }

    public void Set(string glyph, string name)
    {
        Glyph = glyph;
        AccessibleName = name;
        Hints.SetToolTip(this, name);
        Invalidate();
    }

    protected override void Draw(Graphics g, Color behind)
    {
        var shape = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        if (Filled || Hover || Down)
        {
            using var brush = new SolidBrush(Theme.Blend(Theme.Key, behind, Filled ? Press * (Enabled ? 1 : 0) : Down ? 0.3f : 0));
            g.FillEllipse(brush, shape);
            using var edge = new Pen(Theme.TileEdge);
            g.DrawEllipse(edge, shape);
        }
        if (ShowsFocus) Theme.DrawFocus(g, shape, Width / 2f, this.Px(2));
        float size = this.Px(Filled ? 12 : 16);
        Glyphs.Draw(g, Glyph, new RectangleF((Width - size) / 2, (Height - size) / 2, size, size), Enabled ? Theme.Text : Theme.ButtonBorder);
    }
}
