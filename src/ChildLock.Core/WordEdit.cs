namespace ChildLock.Core;

/// <summary>
/// Changing the unlock word in Settings, where changes count right away. The word only changes when the edit is
/// finished, so a half-typed one never becomes the word that unlocks.
/// </summary>
/// <param name="save">Stores a new word. Returns null on success or a message to show.</param>
public sealed class WordEdit(string word, Func<string, string?> save)
{
    /// <summary>The word that unlocks right now.</summary>
    public string Word { get; private set; } = word;

    /// <summary>What has been typed so far.</summary>
    public string Draft { get; set; } = word;

    public bool Editing { get; private set; }

    public void Begin()
    {
        if (Editing) return;
        Draft = Word;
        Editing = true;
    }

    /// <summary>Takes the draft over. Returns null, or why it can't be the word; then the edit stays open.</summary>
    public string? Finish()
    {
        if (!Editing) return null;
        if (UnlockWord.Validate(Draft) is { } problem) return problem;
        string next = UnlockWord.Normalize(Draft);
        if (next != Word && save(next) is { } error) return error;
        Word = Draft = next;
        Editing = false;
        return null;
    }

    /// <summary>Forgets the draft.</summary>
    public void Cancel()
    {
        Draft = Word;
        Editing = false;
    }
}
