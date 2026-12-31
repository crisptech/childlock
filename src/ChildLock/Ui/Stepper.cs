using System.ComponentModel;
using System.Drawing.Drawing2D;
using ChildLock.Core;

namespace ChildLock.Ui;

/// <summary>
/// A number with a round minus and plus button. In between is a real text box, so a number can be typed, the
/// arrow keys count in ones, and screen readers read it.
/// </summary>
internal sealed class Stepper : Panel
{
    readonly StepValues _values;
    readonly Func<int, string> _show;
    readonly string _unit;
    readonly TextBox _text = new() { BorderStyle = BorderStyle.None, TextAlign = HorizontalAlignment.Center, MaxLength = 14 };
    readonly IconButton _less;
    readonly IconButton _more;
    int _value;

    /// <param name="unit">What a typed number counts: "second" or "minute".</param>
    public Stepper(StepValues values, string unit, string name)
    {
        _values = values;
        _unit = unit;
        _show = unit == "minute" ? StepValues.Minutes : StepValues.Seconds;
        DoubleBuffered = true;
        Size = new Size(this.Px(178), this.Px(34));

        _less = new IconButton(Glyphs.Minus, $"Less: {name}", filled: true) { TabStop = false, Location = new Point(0, 0) };
        _more = new IconButton(Glyphs.Plus, $"More: {name}", filled: true) { TabStop = false };
        _more.Location = new Point(Width - _more.Width, 0);
        _less.Click += (_, _) => Step(_values.Down(_value));
        _more.Click += (_, _) => Step(_values.Up(_value));

        _text.Font = Theme.Body;
        _text.BackColor = Theme.Tile;
        _text.ForeColor = Theme.Text;
        _text.AccessibleName = name;
        int inset = _less.Width + this.Px(8);
        _text.Bounds = new Rectangle(inset, (Height - _text.PreferredHeight) / 2, Width - inset * 2, _text.PreferredHeight);
        _text.GotFocus += (_, _) =>
        {
            ShowValue();
            BeginInvoke(_text.SelectAll); // after the click has placed its caret
            Invalidate();
        };
        _text.LostFocus += (_, _) =>
        {
            Take();
            ShowValue();
            Invalidate();
        };

        Controls.Add(_text);
        Controls.Add(_less);
        Controls.Add(_more);
        ShowValue();
    }

    /// <summary>Raised when the user changes the number, not when the app sets it.</summary>
    public event Action? ValueChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set
        {
            if (_value == value) return;
            _value = value;
            ShowValue();
        }
    }

    // While the box has the focus it shows the plain unit ("120 seconds"), so what is there can be typed too.
    string Shown => _text.Focused && _value > 0 ? $"{_value} {_unit}{(_value == 1 ? "" : "s")}" : _show(_value);

    void ShowValue()
    {
        _text.Text = Shown;
        _less.Enabled = _value > 0;
        _more.Enabled = _value < _values.Max;
    }

    void Step(int value)
    {
        if (value == _value) return;
        _value = value;
        ShowValue();
        if (_text.Focused) _text.SelectAll();
        this.Announce(_show(value));
        ValueChanged?.Invoke();
    }

    /// <summary>Takes over a typed number; anything that isn't one is dropped.</summary>
    void Take()
    {
        if (StepValues.Parse(_text.Text, _unit) is { } typed) Step(_values.Fit(typed));
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!_text.Focused) return base.ProcessCmdKey(ref msg, keyData);
        switch (keyData)
        {
            case Keys.Up: Take(); Step(_values.OneMore(_value)); return true;
            case Keys.Down: Take(); Step(_values.OneLess(_value)); return true;
            case Keys.PageUp: Take(); Step(_values.Up(_value)); return true;
            case Keys.PageDown: Take(); Step(_values.Down(_value)); return true;
            case Keys.Enter:
                Take();
                ShowValue();
                _text.SelectAll();
                return true;
            case Keys.Escape when _text.Text != Shown:
                ShowValue();
                _text.SelectAll();
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!_text.Focused) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
        var box = new RectangleF(_less.Right + this.Px(4), this.Px(2), _more.Left - _less.Right - this.Px(8), Height - this.Px(4));
        Theme.DrawFocus(e.Graphics, box, this.Px(8), this.Px(2));
    }
}
