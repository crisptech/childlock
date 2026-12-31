using System.ComponentModel;
using ChildLock.Core;

namespace ChildLock.Ui;

/// <summary>
/// The tile with the unlock word: dots until you ask to see it, a pencil to change it. A new word counts when you
/// press Enter or the check mark, or go somewhere else; Esc keeps the old one.
/// </summary>
internal sealed class WordField : Tile
{
    // Always eight, so the dots don't tell how long the word is.
    const string Dots = "\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022";

    readonly WordEdit _edit;
    readonly Label _shown = new() { Font = Theme.Title, ForeColor = Theme.Text, TextAlign = ContentAlignment.MiddleLeft };
    readonly TextBox _input = new() { MaxLength = UnlockWord.MaxLength + 16 };
    readonly FieldFrame _frame;
    readonly IconButton _eye = new(Glyphs.Eye, "Show the word") { Margin = Padding.Empty };
    readonly IconButton _change = new(Glyphs.Pencil, "Change the word");
    readonly Label _note;
    bool _visible;

    /// <param name="save">Stores a new word. Returns null on success or a message to show.</param>
    public WordField(int width, string word, Func<string, string?> save) : base(width)
    {
        _edit = new WordEdit(word, save);
        _frame = new FieldFrame(_input, Theme.Title) { Visible = false };
        _shown.MinimumSize = new Size(0, _frame.Height); // so nothing moves when editing starts
        _input.AccessibleName = "Unlock word";
        _input.Describe("Letters, digits and spaces. Enter keeps it, Escape goes back to the old word.");

        var buttons = new FlowLayoutPanel { AccessibleName = "Show or change", FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Size = new Size(_eye.Width + _change.Width + this.Px(4), _eye.Height) };
        _eye.TabIndex = 0;
        _change.TabIndex = 1;
        _change.Margin = new Padding(this.Px(4), 0, 0, 0);
        buttons.Controls.Add(_change);
        buttons.Controls.Add(_eye);
        _note = AddRow([_shown, _frame, new Label { Text = "Unlock word", Font = Theme.Small, ForeColor = Theme.DimText }], buttons,
            Padlock);

        _eye.Click += (_, _) =>
        {
            _visible = !_visible;
            ShowWord();
            this.Announce(_visible ? _edit.Word : "Hidden");
        };
        _change.Click += (_, _) =>
        {
            if (_edit.Editing) Commit();
            else Begin();
        };
        _input.TextChanged += (_, _) =>
        {
            if (!_edit.Editing) return;
            _edit.Draft = _input.Text;
            Say(_note, UnlockWord.Weakness(_edit.Draft), error: false);
        };
        ShowWord();
    }

    public bool Editing => _edit.Editing;

    void Begin()
    {
        _edit.Begin();
        _input.Text = _edit.Draft;
        ShowWord();
        _input.Focus();
        _input.SelectAll();
    }

    /// <summary>Takes a typed word over. False when it can't be used; then the reason shows and the edit stays open.</summary>
    public bool Commit()
    {
        if (!_edit.Editing) return true;
        if (_edit.Finish() is { } problem)
        {
            Say(_note, problem, error: true);
            return false;
        }
        Close();
        return true;
    }

    public void Cancel()
    {
        if (!_edit.Editing) return;
        _edit.Cancel();
        Close();
    }

    void Close()
    {
        if (_input.Focused) _change.Focus(); // before the box disappears, or the focus jumps elsewhere
        ShowWord();
    }

    void ShowWord()
    {
        SuspendLayout();
        _shown.Text = _visible ? _edit.Word : Dots;
        _shown.AccessibleName = _visible ? $"Unlock word: {_edit.Word}" : "Unlock word, hidden";
        _shown.Visible = !_edit.Editing;
        _frame.Visible = _edit.Editing;
        _change.Filled = _edit.Editing;
        _eye.Visible = !_edit.Editing;
        _eye.Set(_visible ? Glyphs.EyeOff : Glyphs.Eye, _visible ? "Hide the word" : "Show the word");
        _change.Set(_edit.Editing ? Glyphs.Check : Glyphs.Pencil, _edit.Editing ? "Use this word" : "Change the word");
        Say(_note, UnlockWord.Weakness(_edit.Word), error: false);
        ResumeLayout();
    }

    /// <summary>The focus went to something outside this tile.</summary>
    protected override void OnLeave(EventArgs e)
    {
        base.OnLeave(e);
        Commit();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_edit.Editing && keyData == Keys.Escape)
        {
            Cancel();
            return true;
        }
        if (_input.Focused && keyData == Keys.Enter)
        {
            Commit();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
