using System.Drawing.Drawing2D;

namespace ChildLock.Ui;

/// <summary>A button that draws itself. Clicks, Space, Enter and screen readers work as for any other button.</summary>
internal abstract class PaintedButton : Button
{
    protected bool Hover { get; private set; }
    protected bool Down { get; private set; }
    protected bool ShowsFocus => Focused && ShowFocusCues;

    /// <summary>How far a fill moves toward what is behind it, which reads as hovered or pressed in light and dark.</summary>
    protected float Press => Down ? 0.3f : Hover ? 0.15f : 0;

    protected PaintedButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        // Flat keeps the drawing ours; in dark mode Windows draws standard buttons itself.
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        AutoSize = false;
        Font = Theme.Body;
    }

    protected sealed override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        var behind = Parent?.BackColor ?? Theme.Window;
        g.Clear(behind);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        Draw(g, behind);
    }

    protected abstract void Draw(Graphics g, Color behind);

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        Hover = Down = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        base.OnMouseDown(mevent);
        Down = true;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        Down = false;
        Invalidate();
    }
}
