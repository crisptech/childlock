using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using ChildLock.Core;
using Microsoft.Win32;

namespace ChildLock;

/// <summary>
/// Starts ChildLock at sign-in. With admin rights this is a Task Scheduler task that starts it elevated
/// without a prompt; without them it's the normal per-user Run entry.
/// </summary>
internal static class StartupTask
{
    const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunValueName = "ChildLock";

    static string Schtasks => Path.Combine(Environment.SystemDirectory, "schtasks.exe");

    /// <summary>The program path started at sign-in, or null if nothing is set up.</summary>
    public static string? RegisteredCommand() =>
        TaskCommand(StartupTaskXml.TaskName) ?? TaskCommand(StartupTaskXml.LegacyTaskName) ?? RunKeyCommand();

    /// <summary>Returns null on success, otherwise an error to show.</summary>
    public static string? Enable(string exePath)
    {
        if (!Elevation.IsElevated)
            return SetRunKey(exePath);
        string? error = EnableTask(exePath);
        if (error is not null) return error;
        RemoveRunKey();
        if (TaskCommand(StartupTaskXml.LegacyTaskName) is not null) DeleteTask(StartupTaskXml.LegacyTaskName);
        return null;
    }

    public static string? Disable()
    {
        RemoveRunKey();
        string? error = null;
        foreach (string name in new[] { StartupTaskXml.TaskName, StartupTaskXml.LegacyTaskName })
        {
            if (TaskCommand(name) is null || DeleteTask(name) is not { } output) continue;
            error = Elevation.IsElevated
                ? "Couldn't remove the sign-in task: " + output
                : $"The sign-in task was set up with admin rights, so removing it needs them too. Turn on \"Run as administrator\", or remove it from an admin prompt: schtasks /Delete /TN \"{name}\" /F";
        }
        return error;
    }

    /// <summary>
    /// If the exe moved, points sign-in at the new place. With admin rights, also turns a Run entry into the
    /// task and moves a task from before 0.4.0 to its new name.
    /// </summary>
    public static void Repair(string current)
    {
        var plan = StartupRepair.Plan(TaskCommand(StartupTaskXml.TaskName), TaskCommand(StartupTaskXml.LegacyTaskName),
            RunKeyCommand(), current, Elevation.IsElevated);
        Diag.Log($"startup check {plan}");
        if (plan.WriteRunEntry) Diag.Log($"run entry repointed error={SetRunKey(current) ?? "none"}");
        if (plan.WriteTask)
        {
            string? error = EnableTask(current);
            Diag.Log($"startup task written error={error ?? "none"}");
            if (error is not null) return; // whatever starts ChildLock now stays in place
        }
        if (plan.DeleteRunEntry) RemoveRunKey();
        if (plan.DeleteLegacyTask) Diag.Log($"old startup task removed error={DeleteTask(StartupTaskXml.LegacyTaskName) ?? "none"}");
    }

    static string? TaskCommand(string name)
    {
        var (code, output) = Run("/Query", "/TN", name, "/XML");
        return code == 0 ? StartupTaskXml.ReadCommand(output) : null;
    }

    /// <summary>Returns null on success, otherwise what schtasks said.</summary>
    static string? DeleteTask(string name)
    {
        var (code, output) = Run("/Delete", "/TN", name, "/F");
        if (code != 0) return output.Trim();
        RemoveEmptyTaskFolder(name[..name.IndexOf('\\')]);
        return null;
    }

    /// <summary>schtasks can't remove folders. The old one may hold another app's tasks, so only an empty one goes.</summary>
    static void RemoveEmptyTaskFolder(string folder)
    {
        try
        {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", throwOnError: true)!)!;
            service.Connect();
            dynamic tasks = service.GetFolder("\\" + folder);
            const int includeHidden = 1;
            if (tasks.GetTasks(includeHidden).Count == 0 && tasks.GetFolders(0).Count == 0)
                service.GetFolder("\\").DeleteFolder(folder, 0);
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or IOException or UnauthorizedAccessException)
        {
            Diag.Log("couldn't remove the empty task folder: " + e.Message);
        }
    }

    static string? EnableTask(string exePath)
    {
        string xmlPath = Path.Combine(Path.GetTempPath(), $"childlock-task-{Guid.NewGuid():N}.xml");
        try
        {
            File.WriteAllText(xmlPath, StartupTaskXml.Build(exePath, WindowsIdentity.GetCurrent().Name), Encoding.Unicode);
            var (code, output) = Run("/Create", "/TN", StartupTaskXml.TaskName, "/XML", xmlPath, "/F");
            return code == 0 ? null : "Couldn't create the sign-in task: " + output.Trim();
        }
        finally
        {
            File.Delete(xmlPath);
        }
    }

    static string? RunKeyCommand()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(RunValueName) is string value ? StartupTaskXml.ReadRunCommand(value) : null;
    }

    static string? SetRunKey(string exePath)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
            key.SetValue(RunValueName, $"\"{exePath}\"");
            return null;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return "Couldn't add ChildLock to sign-in: " + e.Message;
        }
    }

    static void RemoveRunKey()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            key?.DeleteValue(RunValueName, throwOnMissingValue: false);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Diag.Log("couldn't remove run key: " + e.Message);
        }
    }

    static (int Code, string Output) Run(params string[] args)
    {
        var info = new ProcessStartInfo(Schtasks)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in args) info.ArgumentList.Add(arg);

        using var process = Process.Start(info)!;
        var stderr = process.StandardError.ReadToEndAsync();
        string stdout = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, process.ExitCode == 0 ? stdout : stderr.Result + stdout);
    }
}
