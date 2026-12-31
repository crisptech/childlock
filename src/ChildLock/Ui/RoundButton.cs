namespace ChildLock.Ui;

/// <summary>A rounded text button: filled with the accent color when it is the main action, plain otherwise.</summary>
internal sealed class RoundButton : PaintedButton
{
    readonly bool _primary;
    readonly string? _glyph;
    readonly bool _quiet;

    /// <param name="glyph">A small picture after the text.</param>
    /// <param name="quiet">Only text until the mouse is on it, for something that is rarely wanted.</param>
    public RoundButton(string text, bool primary = false, string? glyph = null, bool quiet = false)
    {
        _quiet = quiet;
        _primary = primary;
        _glyph = glyph;
        Text = text;
        int width = TextRenderer.MeasureText(text, Font).Width + this.Px(glyph is null ? 32 : 52);
        Size = new Size(Math.Max(this.Px(96), width), this.Px(36));
    }

    protected override void Draw(Graphics g, Color behind)
    {
        bool plain = _quiet && !Hover && !Down;
        var fill = plain ? behind : Theme.Blend(_primary ? Theme.Accent : Theme.Button, behind, Press);
        var text = !Enabled || plain ? Theme.DimText : _primary ? Theme.OnAccent : Theme.ButtonText;
        var shape = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);

        using var path = Theme.RoundedRect(shape, this.Px(10));
        using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
        if (!_primary && !plain)
        {
            using var edge = new Pen(Theme.ButtonBorder);
            g.DrawPath(edge, path);
        }
        // On the accent color itself the ring has to be the other one.
        if (ShowsFocus)
            Theme.DrawFocus(g, RectangleF.Inflate(shape, _primary ? -this.Px(2) : 0, _primary ? -this.Px(2) : 0), this.Px(_primary ? 8 : 10), this.Px(2), _primary ? Theme.OnAccent : null);

        var label = ClientRectangle;
        if (_glyph is not null)
        {
            label.Width -= this.Px(20);
            float size = this.Px(11);
            Glyphs.Draw(g, _glyph, new RectangleF(Width - this.Px(16) - size, (Height - size) / 2f, size, size), text);
        }
        TextRenderer.DrawText(g, Text, Font, label, text, fill,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}
