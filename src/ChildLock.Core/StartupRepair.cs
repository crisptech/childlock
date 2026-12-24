namespace ChildLock.Core;

/// <summary>
/// What has to change so that sign-in starts the current exe, worked out from what is registered now.
/// Also moves the sign-in task from the name used up to 0.3.0 to the current one.
/// </summary>
/// <param name="WriteTask">Create or repoint the task.</param>
/// <param name="DeleteLegacyTask">Remove the task under its old name, once the new one is in place.</param>
/// <param name="DeleteRunEntry">Remove the per-user Run entry, once the task is in place.</param>
/// <param name="WriteRunEntry">Repoint the per-user Run entry.</param>
public sealed record StartupRepair(bool WriteTask, bool DeleteLegacyTask, bool DeleteRunEntry, bool WriteRunEntry)
{
    /// <param name="task">The program the task starts, or null without a task.</param>
    /// <param name="legacyTask">The same for the task under its old name.</param>
    /// <param name="runEntry">The same for the per-user Run entry.</param>
    /// <param name="current">The running exe.</param>
    /// <param name="elevated">Only an elevated copy can change tasks. Without that, an old task is left working.</param>
    public static StartupRepair Plan(string? task, string? legacyTask, string? runEntry, string current, bool elevated)
    {
        if (!elevated)
            return new(false, false, false, WriteRunEntry: runEntry is not null && !SamePath(runEntry, current));

        bool write = task is null ? legacyTask is not null || runEntry is not null : !SamePath(task, current);
        return new(write, DeleteLegacyTask: legacyTask is not null, DeleteRunEntry: runEntry is not null, WriteRunEntry: false);
    }

    static bool SamePath(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
