using System.Drawing.Drawing2D;

namespace ChildLock.Ui;

/// <summary>A rounded frame around a text box, blue while you type in it.</summary>
internal sealed class FieldFrame : Panel
{
    readonly TextBox _input;

    public FieldFrame(TextBox input, Font font)
    {
        _input = input;
        DoubleBuffered = true;
        input.BorderStyle = BorderStyle.None;
        input.Font = font;
        input.BackColor = Theme.Field;
        input.ForeColor = Theme.Text;
        input.GotFocus += (_, _) => Invalidate();
        input.LostFocus += (_, _) => Invalidate();
        Controls.Add(input);
        Height = input.PreferredHeight + this.Px(10);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int side = this.Px(9);
        _input.Bounds = new Rectangle(side, (Height - _input.PreferredHeight) / 2, Math.Max(0, Width - side * 2), _input.PreferredHeight);
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        _input.Focus();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        var box = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        using var path = Theme.RoundedRect(box, this.Px(8));
        using var fill = new SolidBrush(Theme.Field);
        using var edge = new Pen(Theme.ButtonBorder);
        g.FillPath(fill, path);
        if (_input.Focused) Theme.DrawFocus(g, box, this.Px(8), this.Px(2));
        else g.DrawPath(edge, path);
    }
}
