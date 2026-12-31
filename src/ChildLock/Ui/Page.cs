namespace ChildLock.Ui;

/// <summary>A column of tiles that scrolls when it has to. Tabbing to a control brings its whole row into view.</summary>
internal sealed class Page : Panel
{
    public FlowLayoutPanel Content { get; }

    public Page(Padding edges)
    {
        AutoScroll = true;
        Dock = DockStyle.Fill;
        Content = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = edges,
        };
        Controls.Add(Content);
    }

    protected override Point ScrollToControl(Control activeControl)
    {
        Control row = activeControl;
        while (row.Parent is not null and not Tile && row.Parent != this) row = row.Parent;
        return base.ScrollToControl(row.Parent is Tile ? row : activeControl);
    }
}
