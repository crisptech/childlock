using System.Diagnostics;

namespace ChildLock.Tests.Integration;

/// <summary>
/// Runs the real ChildLock.exe against a throwaway settings folder with --diag, and reads the
/// diag log to follow its state. Always kills the process on dispose, which also removes its hooks.
/// </summary>
internal sealed class AppHarness : IDisposable
{
    public const string Hotkey = "Ctrl+Alt+Shift+F11";
    public static readonly int[] HotkeyVks = [Inject.VK_CONTROL, Inject.VK_MENU, Inject.VK_SHIFT, Inject.VK_F11];

    readonly string _dir = Path.Combine(Path.GetTempPath(), "childlock-it-" + Guid.NewGuid().ToString("N"));
    readonly Process _process;
    int _readOffset;

    public string SettingsPath => Path.Combine(_dir, "settings.json");
    public int ProcessId => _process.Id;

    public string LogPath => Path.Combine(_dir, "diag.log");

    public AppHarness(int countdownSeconds, string unlockWord = "unlock", string lockMode = "full", int holdSeconds = 3, string hotkey = Hotkey, string? theme = null, Settings? settings = null, bool locks = true)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "settings.json"), $$"""
            {
              "lockHotkey": "{{hotkey}}",
              "unlockWord": "{{unlockWord}}",
              "countdownSeconds": {{countdownSeconds}},
              "idleLockMinutes": 0,
              "defaultLockMode": "{{lockMode}}",
              "unlockHoldSeconds": {{holdSeconds}},
              "soundEnabled": false,
              "firstRunDone": true
            }
            """);
        if (settings is not null) SettingsStore.Save(SettingsPath, settings);

        // Redirected so the app doesn't inherit (and hold open) the test runner's output pipes.
        var info = new ProcessStartInfo(ExePath)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        info.ArgumentList.Add("--settings");
        info.ArgumentList.Add(Path.Combine(_dir, "settings.json"));
        info.ArgumentList.Add("--diag");
        info.ArgumentList.Add("--no-elevate"); // even a Release build must never show a UAC prompt here
        if (theme is not null)
        {
            info.ArgumentList.Add("--theme");
            info.ArgumentList.Add(theme);
        }
        _process = Process.Start(info)!;

        try
        {
            string started = WaitFor(" started settings=");
            if (!started.Contains("registered=True"))
                throw new InvalidOperationException("ChildLock could not register the test hotkey: " + started);
            // The app compiles its hook code shortly after start. Real locks come later than that, so test the same state.
            if (locks) WaitFor("hook code compiled");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>The freshly built exe, or the one CHILDLOCK_TEST_EXE names (to compare with a released version).</summary>
    public static string ExePath
    {
        get
        {
            if (Environment.GetEnvironmentVariable("CHILDLOCK_TEST_EXE") is { Length: > 0 } exe) return exe;
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ChildLock.slnx"))) dir = dir.Parent;
            if (dir is null) throw new DirectoryNotFoundException("Repo root not found.");
            // tests/ChildLock.Tests/bin/<Configuration>/<tfm>/
            string configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
            var bin = Path.Combine(dir.FullName, "src", "ChildLock", "bin", configuration);
            return Directory.EnumerateFiles(bin, "ChildLock.exe", SearchOption.AllDirectories)
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .First();
        }
    }

    /// <summary>Waits for the next log line (after the last one matched) that contains <paramref name="text"/>.</summary>
    public string WaitFor(string text, int timeoutMs = 5000)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            if (_process.HasExited) throw new InvalidOperationException($"ChildLock exited with {_process.ExitCode}. Log:\n{ReadLog()}");
            string log = ReadLog();
            int at = log.IndexOf(text, _readOffset, StringComparison.Ordinal);
            if (at >= 0)
            {
                int end = log.IndexOf('\n', at);
                if (end < 0) end = log.Length;
                int start = log.LastIndexOf('\n', at) + 1;
                _readOffset = end;
                return log[start..end].TrimEnd();
            }
            Thread.Sleep(20);
        }
        throw new TimeoutException($"'{text}' not logged within {timeoutMs} ms. Log:\n{ReadLog()}");
    }

    public string ReadLog()
    {
        if (!File.Exists(LogPath)) return "";
        using var stream = new FileStream(LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return new StreamReader(stream).ReadToEnd();
    }

    /// <summary>Runs a second ChildLock.exe with --quit against this copy and returns its exit code.</summary>
    public int Quit() => RunSecondCopy("--quit");

    /// <summary>Starting ChildLock again opens Settings in the copy that is already running.</summary>
    public void OpenSettings() => RunSecondCopy("--no-elevate");

    int RunSecondCopy(string option)
    {
        var info = new ProcessStartInfo(ExePath) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string arg in new[] { "--settings", SettingsPath, option }) info.ArgumentList.Add(arg);
        using var process = Process.Start(info)!;
        if (!process.WaitForExit(15_000))
        {
            process.Kill();
            throw new TimeoutException($"{option} didn't finish");
        }
        return process.ExitCode;
    }

    public bool HasExited => _process.HasExited;

    public long WorkingSetBytes
    {
        get
        {
            _process.Refresh();
            return _process.WorkingSet64;
        }
    }

    public TimeSpan CpuTime
    {
        get
        {
            _process.Refresh();
            return _process.TotalProcessorTime;
        }
    }

    public void Dispose()
    {
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill();
                _process.WaitForExit(5000);
            }
        }
        finally
        {
            _process.Dispose();
            try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
        }
    }
}
