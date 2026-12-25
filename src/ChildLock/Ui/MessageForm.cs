namespace ChildLock.Ui;

/// <summary>A message box in ChildLock's own look, because the Windows one stays light in dark mode.</summary>
internal sealed class MessageForm : Form
{
    readonly PictureBox _icon = new() { SizeMode = PictureBoxSizeMode.AutoSize };
    readonly string _text;

    MessageForm(string title, string text, string accept, string? cancel)
    {
        _text = text;
        Text = title;
        Icon = IconFactory.TrayIcon(locked: true, paused: false);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        AutoScaleMode = AutoScaleMode.Dpi;
        Padding = new Padding(this.Px(20));
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        Font = Theme.Body;

        _icon.Image = IconFactory.Draw(this.Px(40), locked: true, IconFactory.UnlockedColor);
        _icon.Margin = new Padding(0, 0, this.Px(16), 0);
        var body = new Label { Text = text, AutoSize = true, MaximumSize = new Size(this.Px(420), 0), Margin = new Padding(0, this.Px(2), 0, 0) };

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right,
            Margin = new Padding(0, this.Px(18), 0, 0),
        };
        var ok = new RoundButton(accept, primary: cancel is null) { DialogResult = DialogResult.OK, Margin = Padding.Empty };
        buttons.Controls.Add(ok);
        AcceptButton = CancelButton = ok;
        if (cancel is not null)
        {
            // With a choice, the harmless answer is the main one: Enter, Esc and the X all pick it.
            var keep = new RoundButton(cancel, primary: true) { DialogResult = DialogResult.Cancel, Margin = new Padding(this.Px(8), 0, 0, 0) };
            buttons.Controls.Add(keep);
            AcceptButton = CancelButton = keep;
        }

        var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.Controls.Add(_icon, 0, 0);
        grid.Controls.Add(body, 1, 0);
        grid.Controls.Add(buttons, 0, 1);
        grid.SetColumnSpan(buttons, 2);
        Controls.Add(grid);
    }

    /// <returns>True for <paramref name="accept"/>, false for <paramref name="cancel"/> or a closed window.</returns>
    public static bool Show(string title, string text, string accept = "OK", string? cancel = null)
    {
        using var scale = FixedScale.Begin();
        using var form = new MessageForm(title, text, accept, cancel);
        return form.ShowDialog() == DialogResult.OK;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();
        (AcceptButton as Control)?.Focus();
        this.Announce(_text);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Icon?.Dispose();
            _icon.Image?.Dispose();
        }
        base.Dispose(disposing);
    }
}
