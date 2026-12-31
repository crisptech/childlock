namespace ChildLock.Tests;

public sealed class WordEditTests
{
    readonly List<string> _saved = [];

    WordEdit Edit(string? refuse = null) => new("dinosaur", word =>
    {
        if (refuse is null) _saved.Add(word);
        return refuse;
    });

    [Fact]
    public void Typing_alone_changes_nothing()
    {
        var edit = Edit();
        edit.Begin();
        edit.Draft = "ele";
        Assert.Equal("dinosaur", edit.Word);
        Assert.Empty(_saved);
    }

    [Fact]
    public void Finishing_saves_the_tidied_word_once()
    {
        var edit = Edit();
        edit.Begin();
        edit.Draft = "  Big  Elephant ";
        Assert.Null(edit.Finish());
        Assert.Null(edit.Finish()); // leaving the box after Enter
        Assert.Equal("big elephant", edit.Word);
        Assert.False(edit.Editing);
        Assert.Equal(["big elephant"], _saved);
    }

    [Fact]
    public void Cancelling_brings_the_old_word_back()
    {
        var edit = Edit();
        edit.Begin();
        edit.Draft = "elephant";
        edit.Cancel();
        Assert.Null(edit.Finish());
        Assert.Equal("dinosaur", edit.Word);
        Assert.Equal("dinosaur", edit.Draft);
        Assert.Empty(_saved);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("tiger!")]
    public void A_word_that_cannot_work_is_refused_and_the_edit_stays_open(string draft)
    {
        var edit = Edit();
        edit.Begin();
        edit.Draft = draft;
        Assert.NotNull(edit.Finish());
        Assert.True(edit.Editing);
        Assert.Equal("dinosaur", edit.Word);
        Assert.Empty(_saved);
    }

    [Fact]
    public void The_same_word_is_not_saved_again()
    {
        var edit = Edit();
        edit.Begin();
        edit.Draft = "Dinosaur";
        Assert.Null(edit.Finish());
        Assert.Empty(_saved);
    }

    [Fact]
    public void A_word_that_could_not_be_saved_is_not_used()
    {
        var edit = Edit(refuse: "disk full");
        edit.Begin();
        edit.Draft = "elephant";
        Assert.Equal("disk full", edit.Finish());
        Assert.Equal("dinosaur", edit.Word);
        Assert.True(edit.Editing);
    }
}
