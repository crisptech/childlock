using System.Net.Http.Headers;
using System.Text.Json;

namespace ChildLock.Core;

public enum UpdateStatus
{
    UpToDate,
    Newer,
    Failed,
}

/// <param name="Version">The newest version, such as "0.6.0"; null when the check failed.</param>
/// <param name="Error">For the diagnostics log only.</param>
public sealed record UpdateResult(UpdateStatus Status, string? Version = null, string? Error = null);

/// <summary>
/// Asks GitHub which release is the newest. It sends nothing but the request itself, reads only the version
/// number from the reply, and never downloads anything.
/// </summary>
public static class UpdateCheck
{
    /// <summary>Where a newer version is found. Fixed here, never taken from a reply.</summary>
    public const string DownloadPage = "https://github.com/crisptech/childlock/releases/latest";

    const string LatestRelease = "https://api.github.com/repos/crisptech/childlock/releases/latest";
    const int MaxReplyBytes = 256 * 1024;
    static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    // Without HTTP types in its signature, so code that only might check doesn't load the network stack.
    public static Task<UpdateResult> RunAsync(string currentVersion) =>
        RunAsync(currentVersion, new HttpClientHandler(), DefaultTimeout);

    public static async Task<UpdateResult> RunAsync(string currentVersion, HttpMessageHandler handler, TimeSpan timeout)
    {
        if (Parse(currentVersion) is not { } current)
            return new(UpdateStatus.Failed, Error: $"own version not understood: {currentVersion}");
        try
        {
            using var client = new HttpClient(handler) { Timeout = timeout, MaxResponseContentBufferSize = MaxReplyBytes };
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ChildLock", Text(current)));
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

            using var reply = await client.GetAsync(LatestRelease).ConfigureAwait(false);
            if (!reply.IsSuccessStatusCode)
                return new(UpdateStatus.Failed, Error: $"HTTP {(int)reply.StatusCode}");

            using var json = JsonDocument.Parse(await reply.Content.ReadAsByteArrayAsync().ConfigureAwait(false));
            string? tag = json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty("tag_name", out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() : null;
            if (Parse(tag) is not { } latest)
                return new(UpdateStatus.Failed, Error: "no version in the reply");
            return new(latest > current ? UpdateStatus.Newer : UpdateStatus.UpToDate, Text(latest));
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or IOException)
        {
            return new(UpdateStatus.Failed, Error: e.GetType().Name + ": " + e.Message);
        }
    }

    /// <summary>Automatic notices show once per version: true if <paramref name="version"/> is newer than the last one shown.</summary>
    public static bool IsNews(string version, string? lastShown) =>
        Parse(version) is { } found && (Parse(lastShown) is not { } shown || found > shown);

    /// <summary>Reads "v0.5.0", "0.5" or "1" as a version. Null for anything else, pre-releases included.</summary>
    static Version? Parse(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        string[] parts = (text[0] is 'v' or 'V' ? text[1..] : text).Split('.');
        if (parts.Length > 4) return null;
        var numbers = new int[4];
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length is 0 or > 6 || !parts[i].All(char.IsAsciiDigit)) return null;
            numbers[i] = int.Parse(parts[i]);
        }
        return new Version(numbers[0], numbers[1], numbers[2], numbers[3]);
    }

    static string Text(Version version) => version.ToString(version.Revision > 0 ? 4 : 3);
}
