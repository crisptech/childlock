namespace ChildLock.Ui;

/// <summary>A message box in ChildLock's own look, because the Windows one stays light in dark mode.</summary>
internal sealed class MessageForm : Form
{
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
        Padding = new Padding(this.Px(16));
        Theme.Apply(this);

        // As wide as the text needs, within reason: a tile has a fixed width and wraps what doesn't fit.
        const int beside = 72; // the padlock and the space around the text
        int textWidth = TextRenderer.MeasureText(text, Font).Width;
        var tile = new Tile(Math.Clamp(textWidth + this.Px(beside), this.Px(320), this.Px(420 + beside)));
        tile.AddRow([new Label { Text = text }], null, Tile.Padlock);

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right,
            Margin = new Padding(0, this.Px(12), 0, 0),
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

        var column = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Fill };
        column.Controls.Add(tile);
        column.Controls.Add(buttons);
        Controls.Add(column);
    }

    /// <summary>A sample for <c>--preview message</c>.</summary>
    public static MessageForm Sample() => new("Run as administrator", RestartQuestion, "Restart now", "Not now");

    public const string RestartQuestion = "ChildLock restarts for this, and Windows asks for permission.";

    /// <returns>True for <paramref name="accept"/>, false for <paramref name="cancel"/> or a closed window.</returns>
    public static bool Show(string title, string text, string accept = "OK", string? cancel = null, IWin32Window? owner = null)
    {
        using var scale = FixedScale.Begin();
        using var form = new MessageForm(title, text, accept, cancel);
        return form.ShowDialog(owner) == DialogResult.OK;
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
        if (disposing) Icon?.Dispose();
        base.Dispose(disposing);
    }
}
