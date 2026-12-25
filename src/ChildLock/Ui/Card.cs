using System.Drawing.Drawing2D;

namespace ChildLock.Ui;

/// <summary>
/// A rounded panel of setting rows: a title and a short description on the left, the control on the right,
/// and a thin line between rows.
/// </summary>
internal sealed class Card : TableLayoutPanel
{
    readonly int _width;
    readonly int _inset;

    public Card(int width)
    {
        _width = width;
        ColumnCount = 1;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        MinimumSize = new Size(width, 0);
        MaximumSize = new Size(width, 0);
        BackColor = Theme.Card;
        // Room on every side keeps the square rows clear of the rounded corners.
        _inset = this.Px(2);
        Padding = new Padding(_inset, this.Px(3), _inset, this.Px(3));
        Margin = Padding.Empty;
        DoubleBuffered = true;
    }

    /// <returns>The stack holding the row's text, so a caller can add a line under the description.</returns>
    public FlowLayoutPanel AddRow(string title, string description, Control control)
    {
        int edge = this.Px(16) + 1 - _inset;
        control.Anchor = AnchorStyles.Right;
        control.Margin = new Padding(this.Px(12), this.Px(8), edge, this.Px(8));
        int rowWidth = _width - _inset * 2;
        int textWidth = rowWidth - edge - control.Width - control.Margin.Horizontal;

        var text = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            WrapContents = false,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(edge, this.Px(9), 0, this.Px(10)),
        };
        text.Controls.Add(new Label
        {
            Text = title, AutoSize = true, Font = Theme.Body, ForeColor = Theme.Text,
            MaximumSize = new Size(textWidth, 0), Margin = Padding.Empty,
        });
        text.Controls.Add(Note(description, Theme.DimText, textWidth));

        // Each row is its own two-column strip, so a narrow control (a switch) leaves its text more room
        // than a wide one (a text box) does.
        var strip = new TableLayoutPanel
        {
            ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(rowWidth, 0), MaximumSize = new Size(rowWidth, 0),
            Margin = new Padding(0, RowCount > 0 ? 1 : 0, 0, 0), // a 1 px gap for the line between rows
        };
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        strip.Controls.Add(text, 0, 0);
        strip.Controls.Add(control, 1, 0);
        Controls.Add(strip, 0, RowCount++);
        if (control is ToggleSwitch toggle) ToggleOnClick(toggle, [strip, text, .. text.Controls.Cast<Control>()]);
        return text;
    }

    /// <summary>The switch is small, so a click anywhere on its row counts too.</summary>
    static void ToggleOnClick(ToggleSwitch toggle, Control[] row)
    {
        void Flip(object? sender, EventArgs e)
        {
            toggle.Focus();
            toggle.Checked = !toggle.Checked;
        }
        foreach (var part in row)
        {
            part.Click += Flip;
            part.DoubleClick += Flip; // the second of two quick clicks arrives as this instead
        }
    }

    /// <summary>A small line of text sized for a row's text column.</summary>
    public static Label Note(string text, Color color, int width) => new()
    {
        Text = text, AutoSize = true, Font = Theme.Small, ForeColor = color,
        MaximumSize = new Size(width, 0), Margin = new Padding(0, 2, 0, 0),
    };

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;

        using (var line = new Pen(Theme.Divider))
        {
            for (int i = 1; i < Controls.Count; i++)
                g.DrawLine(line, 1, Controls[i].Top - 1, Width - 2, Controls[i].Top - 1);
        }

        // Round the corners: paint what lies outside the outline in the window color, then draw the outline.
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var outline = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), this.Px(8));
        using var outside = new Region(ClientRectangle);
        outside.Exclude(outline);
        using var window = new SolidBrush(Parent?.BackColor ?? Theme.Window);
        using var border = new Pen(Theme.CardBorder);
        g.FillRegion(window, outside);
        g.DrawPath(border, outline);
    }
}
