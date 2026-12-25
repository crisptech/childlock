namespace ChildLock.Ui;

/// <summary>Scrolls a column of cards. Tabbing to a control brings its whole row into view, description included.</summary>
internal sealed class CardScroller : Panel
{
    public CardScroller()
    {
        AutoScroll = true;
        Dock = DockStyle.Fill;
    }

    protected override Point ScrollToControl(Control activeControl)
    {
        Control row = activeControl;
        while (row.Parent is not null and not Card && row.Parent != this) row = row.Parent;
        return base.ScrollToControl(row.Parent is Card ? row : activeControl);
    }
}
