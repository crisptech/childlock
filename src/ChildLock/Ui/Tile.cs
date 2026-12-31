using System.Drawing.Drawing2D;

namespace ChildLock.Ui;

/// <summary>
/// The rounded surface everything sits on. Holds one or more rows: an optional picture, text, and a control on
/// the right, with a thin line between rows.
/// </summary>
internal class Tile : TableLayoutPanel
{
    readonly int _width;
    readonly int _inset;

    public Tile(int width)
    {
        _width = width;
        ColumnCount = 1;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        MinimumSize = new Size(width, 0);
        MaximumSize = new Size(width, 0);
        BackColor = Theme.Tile;
        // Room on every side keeps the square rows clear of the rounded corners.
        _inset = this.Px(5);
        Padding = new Padding(_inset);
        Margin = Padding.Empty;
        DoubleBuffered = true;
    }

    /// <summary>Adds a row with a title and, where the title isn't enough, a short description.</summary>
    /// <returns>An empty line under the text, for <see cref="Say"/>.</returns>
    public Label AddRow(string title, string? description, Control control, Action<Graphics, RectangleF>? picture = null)
    {
        var name = new Label { Text = title, Font = Theme.Body, ForeColor = Theme.Text };
        return AddRow(description is null ? [name] : [name, new Label { Text = description, Font = Theme.Small, ForeColor = Theme.DimText }], control, picture);
    }

    /// <param name="control">Null when the row is only text.</param>
    public Label AddRow(Control[] lines, Control? control, Action<Graphics, RectangleF>? picture = null)
    {
        int edge = this.Px(14) - _inset, icon = this.Px(24), left = picture is null ? edge : edge + icon + this.Px(14);
        int rowWidth = _width - _inset * 2;
        int textWidth = rowWidth - left - edge;
        if (control is not null)
        {
            control.Anchor = AnchorStyles.Right;
            control.Margin = new Padding(this.Px(12), this.Px(8), edge, this.Px(8));
            textWidth = rowWidth - left - control.Width - control.Margin.Horizontal;
        }

        var text = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false,
            Anchor = AnchorStyles.Left, Margin = new Padding(left, this.Px(9), 0, this.Px(9)),
        };
        var note = new Label { Font = Theme.Small, Visible = false };
        foreach (var line in (Control[])[.. lines, note])
        {
            line.Margin = new Padding(0, text.Controls.Count > 0 ? this.Px(1) : 0, 0, 0);
            if (line is Label label)
            {
                label.AutoSize = true;
                label.MaximumSize = new Size(textWidth, 0);
            }
            else line.Width = textWidth;
            text.Controls.Add(line);
        }

        // Each row is its own two-column strip, so a narrow control (a switch) leaves its text more room
        // than a wide one does.
        var strip = new TableLayoutPanel
        {
            ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(rowWidth, 0), MaximumSize = new Size(rowWidth, 0),
            Margin = new Padding(0, RowCount > 0 ? 1 : 0, 0, 0), // a 1 px gap for the line between rows
        };
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        strip.Controls.Add(text, 0, 0);
        if (control is not null) strip.Controls.Add(control, 1, 0);
        if (picture is not null)
        {
            strip.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                picture(e.Graphics, new RectangleF(edge, (strip.Height - icon) / 2f, icon, icon));
            };
            strip.SizeChanged += (_, _) => strip.Invalidate();
        }
        Controls.Add(strip, 0, RowCount++);
        if (control is ToggleSwitch toggle) ToggleOnClick(toggle, [strip, text, .. text.Controls.Cast<Control>()]);
        return note;
    }

    /// <summary>ChildLock's own padlock, drawn as a row's picture.</summary>
    public static void Padlock(Graphics g, RectangleF box) =>
        IconFactory.DrawPadlock(g, RectangleF.Inflate(box, box.Width * 0.35f, box.Height * 0.35f), Theme.Coral, open: false, bold: true);

    /// <summary>Fills the line <see cref="AddRow(string, string?, Control, Action{Graphics, RectangleF}?)"/> returned; null hides it.</summary>
    public static void Say(Label note, string? message, bool error)
    {
        message ??= "";
        note.ForeColor = error ? Theme.Error : Theme.Warning;
        if (note.Text == message) return;
        note.Text = message;
        note.Visible = message.Length > 0;
        note.FindForm()?.Announce(message);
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

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;

        using (var line = new Pen(Theme.Divider))
        {
            for (int i = 1; i < Controls.Count; i++)
                g.DrawLine(line, this.Px(14), Controls[i].Top - 1, Width - this.Px(14), Controls[i].Top - 1);
        }

        // Round the corners: paint what lies outside the outline in the window color, then draw the outline.
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var outline = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), this.Px(Theme.TileRadius));
        using var outside = new Region(ClientRectangle);
        outside.Exclude(outline);
        using var window = new SolidBrush(Parent?.BackColor ?? Theme.Window);
        using var border = new Pen(Theme.TileEdge);
        g.FillRegion(window, outside);
        g.DrawPath(border, outline);
    }
}
