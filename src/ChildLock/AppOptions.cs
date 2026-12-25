using System.Security.Cryptography;
using System.Text;
using ChildLock.Core;

namespace ChildLock;

/// <summary>The parsed command line in the app's own terms. Normal use needs no options.</summary>
internal sealed record AppOptions
{
    /// <summary>The instance name up to 0.3.0, to notice an older copy that is still running.</summary>
    public const string LegacyMutexName = @"Local\PureTech.ChildLock";

    public string SettingsPath { get; init; } = SettingsStore.DefaultPath;
    public bool CustomSettingsPath { get; init; }
    public string? DiagPath { get; init; }
    public string? ExportIconPath { get; init; }

    /// <summary>Dev time: write the badge, cleaning screen and icon pictures to this folder, then exit.</summary>
    public string? ExportShotsPath { get; init; }

    /// <summary>Dev time: show just this window ("settings" or "prompt") with default settings, then exit.</summary>
    public string? Preview { get; init; }
    public SystemColorMode Theme { get; init; } = SystemColorMode.System;

    /// <summary>Don't ask for admin rights, even if the settings say to.</summary>
    public bool NoElevate { get; init; }

    /// <summary>Remove everything ChildLock added to Windows, then exit.</summary>
    public bool Uninstall { get; init; }

    /// <summary>With <see cref="Uninstall"/>: no windows, and the settings stay. For the installer.</summary>
    public bool Quiet { get; init; }

    /// <summary>Close the running copy, then exit. Shows no windows, so installers can use it.</summary>
    public bool Quit { get; init; }

    /// <summary>Wait for this process to exit first (a restart with admin rights replacing the old copy).</summary>
    public int? ReplacePid { get; init; }

    /// <summary>The options worth passing on when ChildLock starts itself again.</summary>
    public IReadOnlyList<string> PassThrough { get; init; } = [];

    /// <summary>One instance per settings file, so a test copy can run beside the real one.</summary>
    public string MutexName => CustomSettingsPath
        ? @"Local\CrispTech.ChildLock." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(SettingsPath).ToLowerInvariant())))[..16]
        : @"Local\CrispTech.ChildLock";

    public static AppOptions From(CommandLine line)
    {
        string settingsPath = line.SettingsPath ?? SettingsStore.DefaultPath;
        return new AppOptions
        {
            SettingsPath = settingsPath,
            CustomSettingsPath = line.SettingsPath is not null,
            DiagPath = line.Diag ? Path.Combine(Path.GetDirectoryName(settingsPath)!, "diag.log") : null,
            ExportIconPath = line.ExportIconPath,
            ExportShotsPath = line.ExportShotsPath,
            Preview = line.Preview,
            Theme = line.Theme switch
            {
                ThemeChoice.Dark => SystemColorMode.Dark,
                ThemeChoice.Light => SystemColorMode.Classic,
                _ => SystemColorMode.System,
            },
            NoElevate = line.NoElevate,
            Uninstall = line.Uninstall,
            Quiet = line.Quiet,
            Quit = line.Quit,
            ReplacePid = line.ReplacePid,
            PassThrough = line.PassThrough,
        };
    }
}
