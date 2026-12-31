using System.ComponentModel;
using ChildLock.Core;
using static ChildLock.Native.NativeMethods;

namespace ChildLock.Ui;

/// <summary>
/// Shows a hotkey as keycaps. A click (or Space) starts recording; the next combination you press is offered as
/// the new one. Esc or leaving the box stops without a change.
/// </summary>
internal sealed class KeycapBox : PaintedButton
{
    readonly string _name;
    readonly int _right;
    readonly int _pencil;
    bool _recording;
    Hotkey _value = Hotkey.Default;

    public KeycapBox(string name, int width)
    {
        _name = name;
        _pencil = this.Px(34); // the same place as the pencil of the unlock word
        _right = _pencil + this.Px(4);
        Size = new Size(width, this.Px(42));
        Cursor = Cursors.Hand;
        UpdateName();
    }

    /// <summary>Takes the new hotkey over. Returns false when it can't be used; then the old one stays.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<Hotkey, bool>? Accept { get; set; }

    /// <summary>The lock hotkey has to be off while recording, or pressing it would lock.</summary>
    public event Action<bool>? RecordingChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Hotkey Value
    {
        get => _value;
        set
        {
            _value = value;
            UpdateName();
            Invalidate();
        }
    }

    public bool Recording => _recording;

    /// <summary>For a click on something that doesn't take the focus.</summary>
    public void StopRecording() => Record(false);

    void UpdateName() => AccessibleName = $"{_name}, {_value}";

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Record(!_recording);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Record(false);
    }

    void Record(bool on)
    {
        if (on == _recording) return;
        _recording = on;
        if (on) Focus(); // a screen reader can press it without that
        RecordingChanged?.Invoke(on);
        if (on) this.Announce("Press the new keys. Escape cancels.");
        Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!_recording) return base.ProcessCmdKey(ref msg, keyData);
        var key = keyData & Keys.KeyCode;
        if (key is Keys.Tab && (keyData & Keys.Modifiers) is Keys.None or Keys.Shift)
            return base.ProcessCmdKey(ref msg, keyData);
        if (keyData == Keys.Escape)
        {
            Record(false);
            return true;
        }
        if (key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin)
            return true;

        var mods = Modifiers.None;
        if (keyData.HasFlag(Keys.Control)) mods |= Modifiers.Ctrl;
        if (keyData.HasFlag(Keys.Alt)) mods |= Modifiers.Alt;
        if (keyData.HasFlag(Keys.Shift)) mods |= Modifiers.Shift;
        if ((GetAsyncKeyState((int)Keys.LWin) & 0x8000) != 0 || (GetAsyncKeyState((int)Keys.RWin) & 0x8000) != 0)
            mods |= Modifiers.Win;

        var candidate = new Hotkey(mods, (int)key);
        // Refused: keep recording, so another combination can be tried right away.
        if (Hotkey.IsSupportedKey(candidate.Key) && Accept?.Invoke(candidate) != false)
        {
            Value = candidate;
            Record(false);
            this.Announce(candidate.ToString());
        }
        return true;
    }

    protected override void Draw(Graphics g, Color behind)
    {
        if (_recording)
        {
            var box = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using var path = Theme.RoundedRect(box, this.Px(10));
            using var fill = new SolidBrush(Theme.Field);
            g.FillPath(fill, path);
            Theme.DrawFocus(g, box, this.Px(10), this.Px(2));
            TextRenderer.DrawText(g, "Press the new keys...", Font, ClientRectangle, Theme.Text, Theme.Field,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            return;
        }

        string[] keys = _value.ToString().Split('+', StringSplitOptions.RemoveEmptyEntries);
        float gap = this.Px(6), padding = this.Px(9), height = this.Px(28), least = this.Px(30);
        var font = Font;
        var widths = Array.ConvertAll(keys, k => Math.Max(least, TextRenderer.MeasureText(g, k, font, Size.Empty, TextFormatFlags.NoPadding).Width + padding * 2));
        // A long combination (Ctrl+Alt+Shift+F11) gets smaller caps instead of being cut off.
        float total = widths.Sum() + gap * (keys.Length - 1), fit = Math.Min(1, (Width - _right - this.Px(4)) / total);
        using var small = fit < 1 ? new Font(font.FontFamily, font.SizeInPoints * fit, font.Style) : null;

        float x = Width - _right - total * fit, y = (Height - height) / 2 - this.Px(1);
        for (int i = 0; i < keys.Length; i++)
        {
            var cap = new RectangleF(x, y + (Down ? this.Px(1) : 0), widths[i] * fit, height);
            var face = Theme.Blend(Theme.Key, behind, Hover ? 0.2f : 0);
            using (var bottom = Theme.RoundedRect(cap with { Y = y + this.Px(3) }, this.Px(7)))
            using (var edge = new SolidBrush(Theme.KeyEdge))
                g.FillPath(edge, bottom);
            using (var top = Theme.RoundedRect(cap, this.Px(7)))
            using (var brush = new SolidBrush(face))
            using (var line = new Pen(Theme.ButtonBorder))
            {
                g.FillPath(brush, top);
                g.DrawPath(line, top);
            }
            TextRenderer.DrawText(g, keys[i], small ?? font, Rectangle.Round(cap), Theme.ButtonText, face,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            x += (widths[i] + gap) * fit;
        }
        float pencil = this.Px(16);
        Glyphs.Draw(g, Glyphs.Pencil, new RectangleF(Width - (_pencil + pencil) / 2, (Height - pencil) / 2, pencil, pencil), Theme.Text);
        if (ShowsFocus) Theme.DrawFocus(g, new RectangleF(0, 0, Width, Height), this.Px(10), this.Px(2));
    }
}
