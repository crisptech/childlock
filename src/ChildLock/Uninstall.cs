using ChildLock.Ui;
using PureTech.Tray;

namespace ChildLock;

/// <summary>
/// <c>ChildLock.exe --uninstall</c>: removes what ChildLock added to Windows (the sign-in entry, the toast
/// registration with its Start menu shortcut, the cached icon) and offers to delete the settings.
/// The uninstaller adds <c>--quiet</c>: no windows, and the settings stay.
/// </summary>
internal static class Uninstall
{
    public static int Run(AppOptions options)
    {
        if (Program.IsRunning(options.MutexName) || (!options.CustomSettingsPath && Program.IsRunning(AppOptions.LegacyMutexName)))
        {
            if (!options.Quiet) MessageForm.Show("Uninstall ChildLock", "ChildLock is still running. Click the padlock, choose Exit, then run the uninstall again.");
            return 1;
        }

        var problems = new List<string>();
        if (StartupTask.Disable() is { } startupError) problems.Add(startupError);
        try
        {
            ToastRegistration.Unregister(TrayIcon.AppId);
            ToastRegistration.Unregister(TrayIcon.LegacyAppId);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            problems.Add("Couldn't remove the Start menu entry: " + e.Message);
        }
        TryDeleteDirectory(IconFactory.LocalDataDirectory, problems);

        if (options.Quiet) return problems.Count == 0 ? 0 : 1;

        string settingsDir = Path.GetDirectoryName(options.SettingsPath)!;
        if (Directory.Exists(settingsDir) &&
            MessageForm.Show("Uninstall ChildLock", $"Also delete your ChildLock settings?\n\n{settingsDir}", accept: "Delete them", cancel: "Keep them"))
        {
            if (options.CustomSettingsPath) TryDelete(options.SettingsPath, problems);
            else TryDeleteDirectory(settingsDir, problems);
        }

        string message = problems.Count == 0
            ? TrayIcon.HasInstalledShortcut
                ? "ChildLock no longer starts at sign-in. To remove the program itself, uninstall ChildLock in Windows Settings, under Apps."
                : "ChildLock no longer starts at sign-in and its Start menu entry is gone. You can delete ChildLock.exe now."
            : "Mostly done, but:\n\n" + string.Join("\n", problems);
        MessageForm.Show("Uninstall ChildLock", message);
        return problems.Count == 0 ? 0 : 1;
    }

    static void TryDelete(string path, List<string> problems)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            problems.Add(e.Message);
        }
    }

    static void TryDeleteDirectory(string path, List<string> problems)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            problems.Add(e.Message);
        }
    }
}
