using System.Diagnostics;
using ChildLock.Core;
using ChildLock.Ui;

namespace ChildLock;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        var line = CommandLine.Parse(args);
        if (line.Help || line.Errors.Count > 0) return ShowHelp(line);
        var options = AppOptions.From(line);
        if (options.Quit) return Quit(options);
        if (line.TextSize is { } textSize) Theme.OverrideTextSize(textSize);

        if (options.ExportIconPath is { } iconPath)
        {
            IconFactory.WriteIco(iconPath);
            return 0;
        }

        ApplicationConfiguration.Initialize();
        // Before SetColorMode: with another .NET app open that can handle window messages, and after that
        // Windows Forms refuses to change the mode and ChildLock would crash at start.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.SetColorMode(options.Theme);

        if (options.ExportShotsPath is { } shotsPath)
        {
            Previews.Export(shotsPath);
            return 0;
        }
        if (options.Preview is { } preview)
        {
            using var scale = FixedScale.Begin();
            if (Previews.Window(preview) is not { } window) return 1;
            Application.Run(window);
            return 0;
        }

        if (options.Uninstall) return Uninstall.Run(options);

        // A restart with admin rights waits for the copy it replaces, so the two never hold the hotkey together.
        if (options.ReplacePid is { } pid) WaitForExit(pid);

        // Up to 0.3.0 the instance name was different, so an older copy has to be looked for separately.
        if (!options.CustomSettingsPath && IsRunning(AppOptions.LegacyMutexName))
        {
            MessageForm.Show("ChildLock", "An older version of ChildLock is still running. Right-click its padlock in the notification area, choose Exit, then start this one again.");
            return 1;
        }

        using var mutex = new Mutex(initiallyOwned: true, options.MutexName, out bool firstInstance);
        if (!firstInstance) return SignalRunningInstance(options);

        bool declined = false;
        if (Elevation.SelfElevateEnabled && !options.NoElevate && !Elevation.IsElevated
            && SettingsStore.Load(options.SettingsPath).RunAsAdmin)
        {
            // Let the elevated copy take over the instance mutex; --no-elevate stops a loop if Windows
            // starts it without admin rights after all (UAC turned off for a standard account).
            mutex.ReleaseMutex();
            switch (Elevation.Relaunch([.. options.PassThrough, "--no-elevate"]))
            {
                case RelaunchResult.Started:
                    return 0;
                case RelaunchResult.Declined:
                    declined = true;
                    RememberDecline(options.SettingsPath);
                    break;
            }
            if (!mutex.WaitOne(0)) return SignalRunningInstance(options);
        }

        if (options.DiagPath is { } diagPath) Diag.Enable(diagPath);

        // If anything goes wrong, log it and keep running. Should the process ever die,
        // Windows removes its hooks, so input always comes back.
        Application.ThreadException += (_, e) => Diag.Log("error: " + e.Exception);

        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        Application.Run(new TrayContext(options, elevationDeclined: declined));
        return 0;
    }

    /// <summary>ChildLock has no console, so the option list and any mistakes go into a message box.</summary>
    static int ShowHelp(CommandLine line)
    {
        ApplicationConfiguration.Initialize();
        bool mistakes = line.Errors.Count > 0;
        string text = mistakes ? string.Join("\n", line.Errors) + "\n\n" + CommandLine.HelpText : CommandLine.HelpText;
        Application.SetColorMode(AppOptions.From(line).Theme);
        MessageForm.Show(mistakes ? "ChildLock didn't start" : "ChildLock options", text);
        return mistakes ? 2 : 0;
    }

    public static bool IsRunning(string mutexName)
    {
        try
        {
            if (!Mutex.TryOpenExisting(mutexName, out var running)) return false;
            running.Dispose();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true; // it exists, but belongs to a copy with more rights
        }
    }

    /// <summary>0: closed, or nothing was running. 1: still running.</summary>
    static int Quit(AppOptions options)
    {
        if (Native.HotkeyWindow.AskToQuit(options.MutexName) is not { } pid) return 1;
        if (pid != 0 && !WaitForExit(pid)) return 1;
        return IsRunning(options.MutexName) || (!options.CustomSettingsPath && IsRunning(AppOptions.LegacyMutexName)) ? 1 : 0;
    }

    static int SignalRunningInstance(AppOptions options)
    {
        // Launching it again opens Settings in the copy that's already running.
        if (Native.HotkeyWindow.SignalRunningInstance(options.MutexName)) return 0;
        MessageForm.Show("ChildLock", "ChildLock is already running. Look for the padlock in the notification area.");
        return 1;
    }

    /// <summary>You said no to the admin prompt: stop asking. "Run as administrator" in Settings turns it back on.</summary>
    static void RememberDecline(string settingsPath)
    {
        try
        {
            SettingsStore.Save(settingsPath, SettingsStore.Load(settingsPath) with { RunAsAdmin = false });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Asking again next time is the safe fallback.
        }
    }

    static bool WaitForExit(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.WaitForExit(TimeSpan.FromSeconds(10));
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return true; // already gone
        }
    }
}
