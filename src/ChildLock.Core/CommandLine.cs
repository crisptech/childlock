namespace ChildLock.Core;

public enum ThemeChoice
{
    System,
    Light,
    Dark,
}

/// <summary>
/// The command line, parsed without touching any UI. Anything that isn't understood ends up in
/// <see cref="Errors"/> instead of being ignored.
/// </summary>
public sealed record CommandLine
{
    public string? SettingsPath { get; private set; }
    public bool Diag { get; private set; }
    public ThemeChoice Theme { get; private set; }
    public bool NoElevate { get; private set; }
    public bool Uninstall { get; private set; }
    public bool Quiet { get; private set; }
    public bool Quit { get; private set; }
    public bool Help { get; private set; }

    // Internal options: a restart with admin rights, and dev-time pictures. Not in the help text.
    public int? ReplacePid { get; private set; }
    public string? ExportIconPath { get; private set; }
    public string? ExportShotsPath { get; private set; }
    public string? Preview { get; private set; }
    public int? TextSize { get; private set; }

    /// <summary>The options worth passing on when ChildLock starts itself again.</summary>
    public IReadOnlyList<string> PassThrough { get; private set; } = [];

    /// <summary>One sentence per problem; empty when everything was understood.</summary>
    public IReadOnlyList<string> Errors { get; private set; } = [];

    public const string HelpText =
        """
        ChildLock.exe [options]

        --settings <path>
            Use a different settings file. Each one gets its own instance.
        --theme light|dark|system
            Theme of ChildLock's windows and menu.
        --diag
            Write diag.log next to the settings file.
        --no-elevate
            Don't ask for admin rights this time.
        --quit
            Close the running ChildLock. Refused while locked.
        --uninstall
            Remove what ChildLock added to Windows.
            Add --quiet for no questions; your settings stay.
        --help
            Show this list.

        None are needed for normal use.
        """;

    public static CommandLine Parse(IReadOnlyList<string> args)
    {
        var result = new CommandLine();
        var passThrough = new List<string>();
        var errors = new List<string>();
        int i = 0;

        while (i < args.Count)
        {
            string option = args[i++];
            switch (option.ToLowerInvariant())
            {
                case "--settings":
                    if (Value("the path of a settings file") is { } settings)
                    {
                        result.SettingsPath = Path.GetFullPath(settings);
                        passThrough.AddRange(["--settings", result.SettingsPath]);
                    }
                    break;
                case "--theme":
                    if (Value("light, dark or system") is { } theme)
                    {
                        if (ParseTheme(theme) is { } choice)
                        {
                            result.Theme = choice;
                            passThrough.AddRange(["--theme", theme.ToLowerInvariant()]);
                        }
                        else
                        {
                            errors.Add($"--theme can't be \"{theme}\". Use light, dark or system.");
                        }
                    }
                    break;
                case "--diag":
                    result.Diag = true;
                    passThrough.Add("--diag");
                    break;
                case "--no-elevate":
                    result.NoElevate = true;
                    break;
                case "--uninstall":
                    result.Uninstall = true;
                    break;
                case "--quiet":
                    result.Quiet = true;
                    break;
                case "--quit":
                    result.Quit = true;
                    break;
                case "--help" or "-h" or "-?" or "/?":
                    result.Help = true;
                    break;
                case "--replace":
                    if (Value("a process id") is { } pid)
                    {
                        if (int.TryParse(pid, out int id)) result.ReplacePid = id;
                        else errors.Add($"--replace can't be \"{pid}\". It needs a process id.");
                    }
                    break;
                case "--text-size":
                    if (Value("a percentage, 100 to 225") is { } size)
                    {
                        if (int.TryParse(size, out int percent)) result.TextSize = percent;
                        else errors.Add($"--text-size can't be \"{size}\". It needs a percentage.");
                    }
                    break;
                case "--export-icon":
                    result.ExportIconPath = Value("a file path");
                    break;
                case "--export-shots":
                    result.ExportShotsPath = Value("a folder path");
                    break;
                case "--preview":
                    result.Preview = Value("settings, prompt, message or panel")?.ToLowerInvariant();
                    break;
                default:
                    errors.Add($"Unknown option: {option}");
                    break;
            }

            // The option's value. The next option is never taken for one, so "--settings --diag" is reported.
            string? Value(string what)
            {
                if (i < args.Count && args[i].Length > 0 && !args[i].StartsWith("--", StringComparison.Ordinal)) return args[i++];
                if (i < args.Count && args[i].Length == 0) i++;
                errors.Add($"{option.ToLowerInvariant()} needs a value: {what}.");
                return null;
            }
        }

        if (result.Quiet && !result.Uninstall) errors.Add("--quiet only works together with --uninstall.");
        result.PassThrough = passThrough;
        result.Errors = errors;
        return result;
    }

    static ThemeChoice? ParseTheme(string value) => value.ToLowerInvariant() switch
    {
        "light" => ThemeChoice.Light,
        "dark" => ThemeChoice.Dark,
        "system" => ThemeChoice.System,
        _ => null,
    };
}
