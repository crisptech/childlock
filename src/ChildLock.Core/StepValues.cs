namespace ChildLock.Core;

/// <summary>
/// The numbers a stepper offers. 0 always means off. Its buttons move between <paramref name="stops"/>, while
/// arrow keys and typing reach every number from <paramref name="smallest"/> to <paramref name="max"/>.
/// </summary>
public sealed class StepValues(int smallest, int max, params int[] stops)
{
    public static readonly StepValues Countdown = new(1, Settings.MaxCountdownSeconds, [.. Enumerable.Range(1, Settings.MaxCountdownSeconds)]);
    public static readonly StepValues Hold = new(Settings.MinHoldSeconds, Settings.MaxHoldSeconds, 2, 3, 4, 5, 6, 8, 10);
    public static readonly StepValues Idle = new(1, Settings.MaxIdleLockMinutes, 1, 2, 5, 10, 15, 20, 30, 45, 60, 90, 120, 180, 240);
    public static readonly StepValues Cleaning = new(1, Settings.MaxCleaningSeconds, 10, 20, 30, 45, 60, 90, 120, 180, 300, 600);

    public int Smallest { get; } = smallest;
    public int Max { get; } = max;

    /// <summary>The closest number that is allowed.</summary>
    public int Fit(int value) => value <= 0 ? 0 : Math.Clamp(value, Smallest, Max);

    /// <summary>The next stop above, also from a number that isn't a stop itself.</summary>
    public int Up(int value) => stops.Where(s => s > value).DefaultIfEmpty(Max).Min();

    /// <summary>The next stop below, or off.</summary>
    public int Down(int value) => stops.Where(s => s < value).DefaultIfEmpty(0).Max();

    public int OneMore(int value) => value < Smallest ? Smallest : Math.Min(value + 1, Max);

    public int OneLess(int value) => value <= Smallest ? 0 : value - 1;

    /// <summary>"Off", "1 second", "90 seconds", "2 minutes".</summary>
    public static string Seconds(int value) => value >= 60 && value % 60 == 0 ? Minutes(value / 60) : Count(value, "second");

    /// <summary>"Off", "1 minute", "45 minutes", "2 hours".</summary>
    public static string Minutes(int value) => value >= 60 && value % 60 == 0 ? Count(value / 60, "hour") : Count(value, "minute");

    /// <summary>
    /// Reads "15", "15 minutes" or "off". Null for anything else, also for another unit than
    /// <paramref name="unit"/> ("minute"), because a number in the wrong unit would be a wrong setting.
    /// </summary>
    public static int? Parse(string text, string unit)
    {
        text = text.Trim().ToLowerInvariant();
        if (text == "off") return 0;
        int digits = text.TakeWhile(char.IsAsciiDigit).Count();
        if (digits is 0 or > 6) return null;
        string rest = text[digits..].Trim();
        return rest.Length == 0 || (unit + "s").StartsWith(rest, StringComparison.Ordinal) ? int.Parse(text[..digits]) : null;
    }

    static string Count(int value, string unit) => value == 0 ? "Off" : value == 1 ? $"1 {unit}" : $"{value} {unit}s";
}
