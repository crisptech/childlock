namespace ChildLock.Tests;

public sealed class StepValuesTests
{
    public static TheoryData<string> All => ["countdown", "hold", "idle", "cleaning"];

    static StepValues Get(string name) => name switch
    {
        "countdown" => StepValues.Countdown,
        "hold" => StepValues.Hold,
        "idle" => StepValues.Idle,
        _ => StepValues.Cleaning,
    };

    [Theory]
    [MemberData(nameof(All))]
    public void The_buttons_go_from_off_to_the_highest_and_back(string name)
    {
        var values = Get(name);
        int value = 0;
        var seen = new List<int> { value };
        while (values.Up(value) != value) seen.Add(value = values.Up(value));
        Assert.Equal(values.Max, value);
        while (values.Down(value) != value)
        {
            Assert.Contains(value, seen);
            value = values.Down(value);
        }
        Assert.Equal(0, value);
        Assert.All(seen, v => Assert.Equal(v, values.Fit(v)));
    }

    [Theory]
    [MemberData(nameof(All))]
    public void Arrow_keys_reach_every_allowed_number(string name)
    {
        var values = Get(name);
        int value = 0, count = 0;
        while (values.OneMore(value) != value)
        {
            int next = values.OneMore(value);
            Assert.Equal(value, values.OneLess(next));
            value = next;
            count++;
        }
        Assert.Equal(values.Max - values.Smallest + 1, count);
    }

    [Fact]
    public void A_number_between_the_stops_moves_to_its_neighbours()
    {
        Assert.Equal(10, StepValues.Idle.Up(7));
        Assert.Equal(5, StepValues.Idle.Down(7));
        Assert.Equal(7, StepValues.Idle.Fit(7)); // and is kept until then
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 2)]
    [InlineData(99, 10)]
    public void Typed_numbers_are_brought_into_range(int typed, int expected) => Assert.Equal(expected, StepValues.Hold.Fit(typed));

    [Fact]
    public void The_offered_numbers_survive_saving()
    {
        for (int v = 0; v <= Settings.MaxCleaningSeconds; v++)
        {
            var saved = new Settings
            {
                CountdownSeconds = StepValues.Countdown.Fit(v), UnlockHoldSeconds = StepValues.Hold.Fit(v),
                IdleLockMinutes = StepValues.Idle.Fit(v), CleaningAutoEndSeconds = StepValues.Cleaning.Fit(v),
            };
            Assert.Equal(saved, saved.Normalize());
        }
    }

    [Theory]
    [InlineData(0, "Off")]
    [InlineData(1, "1 second")]
    [InlineData(45, "45 seconds")]
    [InlineData(60, "1 minute")]
    [InlineData(90, "90 seconds")]
    [InlineData(600, "10 minutes")]
    public void Seconds_read_naturally(int value, string expected) => Assert.Equal(expected, StepValues.Seconds(value));

    [Theory]
    [InlineData(0, "Off")]
    [InlineData(1, "1 minute")]
    [InlineData(90, "90 minutes")]
    [InlineData(240, "4 hours")]
    public void Minutes_read_naturally(int value, string expected) => Assert.Equal(expected, StepValues.Minutes(value));

    [Theory]
    [InlineData("15", 15)]
    [InlineData(" 15 seconds ", 15)]
    [InlineData("1 second", 1)]
    [InlineData("15s", 15)]
    [InlineData("Off", 0)]
    [InlineData("2 minutes", null)]
    [InlineData("", null)]
    [InlineData("soon", null)]
    [InlineData("-5", null)]
    [InlineData("99999999999", null)]
    public void Typed_text_is_read_in_its_own_unit_only(string text, int? expected) =>
        Assert.Equal(expected, StepValues.Parse(text, "second"));
}
