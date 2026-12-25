namespace ChildLock.Tests;

public class CommandLineTests
{
    static CommandLine Parse(params string[] args) => CommandLine.Parse(args);

    static CommandLine ParseClean(params string[] args)
    {
        var result = Parse(args);
        Assert.Empty(result.Errors);
        return result;
    }

    [Fact]
    public void No_options_means_defaults()
    {
        var result = ParseClean();
        Assert.Null(result.SettingsPath);
        Assert.Equal(ThemeChoice.System, result.Theme);
        Assert.False(result.Diag || result.NoElevate || result.Uninstall || result.Quiet || result.Quit || result.Help);
        Assert.Empty(result.PassThrough);
    }

    [Fact]
    public void Reads_every_documented_option()
    {
        var result = ParseClean("--settings", @"C:\x\settings.json", "--diag", "--theme", "dark", "--no-elevate", "--uninstall");
        Assert.Equal(@"C:\x\settings.json", result.SettingsPath);
        Assert.True(result.Diag);
        Assert.Equal(ThemeChoice.Dark, result.Theme);
        Assert.True(result.NoElevate);
        Assert.True(result.Uninstall);
    }

    [Theory]
    [InlineData("light", ThemeChoice.Light)]
    [InlineData("DARK", ThemeChoice.Dark)]
    [InlineData("System", ThemeChoice.System)]
    public void Reads_themes_in_any_case(string value, ThemeChoice expected) => Assert.Equal(expected, ParseClean("--Theme", value).Theme);

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("-?")]
    [InlineData("/?")]
    [InlineData("--HELP")]
    public void Recognizes_help(string option) => Assert.True(ParseClean(option).Help);

    [Fact]
    public void Reads_what_the_installer_uses()
    {
        Assert.True(ParseClean("--quit").Quit);
        var uninstall = ParseClean("--quiet", "--uninstall");
        Assert.True(uninstall.Uninstall && uninstall.Quiet);
        // A restarted copy must never close or uninstall anything by itself.
        Assert.Empty(ParseClean("--quit", "--uninstall", "--quiet").PassThrough);
    }

    [Fact]
    public void Quiet_alone_is_a_mistake() =>
        Assert.Equal(["--quiet only works together with --uninstall."], Parse("--quiet").Errors);

    [Fact]
    public void Help_lists_every_documented_option()
    {
        foreach (string option in new[] { "--settings", "--diag", "--theme", "--no-elevate", "--quit", "--uninstall", "--quiet", "--help" })
            Assert.Contains(option, CommandLine.HelpText);
    }

    [Theory]
    [InlineData("--setings")]
    [InlineData("--theme=dark")]
    [InlineData("settings.json")]
    [InlineData("")]
    public void Reports_an_unknown_option(string option)
    {
        Assert.Equal([$"Unknown option: {option}"], Parse(option).Errors);
    }

    [Fact]
    public void A_mistyped_option_with_a_value_doesnt_change_the_settings_file()
    {
        var result = Parse("--setings", "x.json");
        Assert.Null(result.SettingsPath);
        Assert.Equal(["Unknown option: --setings", "Unknown option: x.json"], result.Errors);
    }

    [Theory]
    [InlineData("--settings")]
    [InlineData("--theme")]
    [InlineData("--replace")]
    [InlineData("--export-icon")]
    [InlineData("--export-shots")]
    [InlineData("--preview")]
    [InlineData("--text-size")]
    public void Reports_a_missing_value(string option)
    {
        Assert.StartsWith($"{option} needs a value", Assert.Single(Parse(option).Errors));
        Assert.StartsWith($"{option} needs a value", Assert.Single(Parse(option, "").Errors));
    }

    [Fact]
    public void The_next_option_is_not_taken_as_a_value()
    {
        var result = Parse("--settings", "--diag");
        Assert.Null(result.SettingsPath);
        Assert.True(result.Diag);
        Assert.Single(result.Errors);
    }

    [Fact]
    public void Reports_a_bad_theme_and_keeps_the_default()
    {
        var result = Parse("--theme", "drak");
        Assert.Equal(ThemeChoice.System, result.Theme);
        Assert.Equal(["--theme can't be \"drak\". Use light, dark or system."], result.Errors);
        Assert.Empty(result.PassThrough);
    }

    [Fact]
    public void Reports_every_problem_at_once() => Assert.Equal(3, Parse("--nope", "--theme", "blue", "--settings").Errors.Count);

    [Fact]
    public void Internal_options_still_work()
    {
        var result = ParseClean("--replace", "42", "--export-icon", "a.ico", "--export-shots", "shots", "--preview", "Settings", "--text-size", "150");
        Assert.Equal(150, result.TextSize);
        Assert.Equal(42, result.ReplacePid);
        Assert.Equal("a.ico", result.ExportIconPath);
        Assert.Equal("shots", result.ExportShotsPath);
        Assert.Equal("settings", result.Preview);
        Assert.Single(Parse("--replace", "soon").Errors);
        Assert.Single(Parse("--text-size", "big").Errors);
    }

    [Fact]
    public void Passes_on_what_a_restarted_copy_needs()
    {
        var result = ParseClean("--diag", "--settings", "x.json", "--no-elevate", "--theme", "Light", "--replace", "1");
        Assert.Equal(["--diag", "--settings", Path.GetFullPath("x.json"), "--theme", "light"], result.PassThrough);
        // What is passed on must itself be understood.
        Assert.Empty(CommandLine.Parse([.. result.PassThrough, "--no-elevate", "--replace", "7"]).Errors);
    }
}
