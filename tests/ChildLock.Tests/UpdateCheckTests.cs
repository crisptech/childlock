using System.Net;

namespace ChildLock.Tests;

public class UpdateCheckTests
{
    /// <summary>Stands in for the network: answers every request the same way and remembers them.</summary>
    sealed class FakeGitHub(Func<CancellationToken, Task<HttpResponseMessage>> answer) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            Requests.Add(request);
            return answer(cancel);
        }
    }

    static FakeGitHub Replies(string body, HttpStatusCode code = HttpStatusCode.OK) =>
        new(_ => Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body) }));

    static Task<UpdateResult> Check(FakeGitHub github, string current = "0.5.0", int timeoutMs = 5000) =>
        UpdateCheck.RunAsync(current, github, TimeSpan.FromMilliseconds(timeoutMs));

    static string Release(string tag) => $$"""{ "tag_name": "{{tag}}", "html_url": "https://example.com/evil", "body": "notes" }""";

    [Theory]
    [InlineData("v0.6.0", "0.6.0")]
    [InlineData("v0.5.1", "0.5.1")]
    [InlineData("0.10.0", "0.10.0")] // numbers, not text: 10 is more than 5
    [InlineData("v1", "1.0.0")]
    [InlineData("V0.6", "0.6.0")]
    [InlineData("v0.5.0.1", "0.5.0.1")]
    public async Task Finds_a_newer_version(string tag, string version) =>
        Assert.Equal(new UpdateResult(UpdateStatus.Newer, version), await Check(Replies(Release(tag))));

    [Theory]
    [InlineData("v0.5.0")]
    [InlineData("v0.5")]
    [InlineData("v0.4.9")]
    [InlineData("v0.0.1")]
    public async Task The_same_or_an_older_version_is_up_to_date(string tag) =>
        Assert.Equal(UpdateStatus.UpToDate, (await Check(Replies(Release(tag)))).Status);

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "tag_name": 6 }""")]
    [InlineData("""{ "tag_name": null }""")]
    [InlineData("""{ "tag_name": "" }""")]
    [InlineData("""{ "tag_name": "v" }""")]
    [InlineData("""{ "tag_name": "latest" }""")]
    [InlineData("""{ "tag_name": "v0.6.0-beta" }""")]
    [InlineData("""{ "tag_name": "v0..6" }""")]
    [InlineData("""{ "tag_name": "v1.2.3.4.5" }""")]
    [InlineData("""{ "tag_name": "v99999999999.0" }""")]
    [InlineData("""{ "tag_name": "v-1.0" }""")]
    public async Task A_reply_without_a_usable_version_is_a_failed_check(string body)
    {
        var result = await Check(Replies(body));
        Assert.Equal(UpdateStatus.Failed, result.Status);
        Assert.Null(result.Version);
        Assert.NotNull(result.Error);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Forbidden)] // GitHub's rate limit
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task An_error_page_is_a_failed_check(HttpStatusCode code) =>
        Assert.Equal(new UpdateResult(UpdateStatus.Failed, Error: $"HTTP {(int)code}"), await Check(Replies(Release("v9.0.0"), code)));

    [Fact]
    public async Task An_oversized_reply_is_a_failed_check() =>
        Assert.Equal(UpdateStatus.Failed, (await Check(Replies(Release("v9.0.0") + new string(' ', 300 * 1024)))).Status);

    [Fact]
    public async Task Being_offline_is_a_failed_check() =>
        Assert.Equal(UpdateStatus.Failed, (await Check(new FakeGitHub(_ => throw new HttpRequestException("no such host")))).Status);

    [Fact]
    public async Task Gives_up_after_the_timeout()
    {
        var silent = new FakeGitHub(async cancel =>
        {
            await Task.Delay(Timeout.Infinite, cancel);
            throw new InvalidOperationException("never reached");
        });
        Assert.Equal(UpdateStatus.Failed, (await Check(silent, timeoutMs: 100)).Status);
    }

    [Fact]
    public async Task Sends_one_request_that_says_only_the_app_and_version()
    {
        var github = Replies(Release("v0.6.0"));
        await Check(github);
        var request = Assert.Single(github.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.github.com/repos/crisptech/childlock/releases/latest", request.RequestUri!.ToString());
        Assert.Equal("ChildLock/0.5.0", request.Headers.UserAgent.ToString());
        Assert.Equal(["Accept", "User-Agent"], request.Headers.Select(h => h.Key).Order());
        Assert.Null(request.Content);
    }

    [Fact]
    public async Task Doesnt_go_online_when_its_own_version_is_unreadable()
    {
        var github = Replies(Release("v0.6.0"));
        Assert.Equal(UpdateStatus.Failed, (await Check(github, current: "dev")).Status);
        Assert.Empty(github.Requests);
    }

    [Theory]
    [InlineData("0.6.0", null, true)]
    [InlineData("0.6.0", "", true)]
    [InlineData("0.6.0", "0.6.0", false)]
    [InlineData("0.6.1", "0.6.0", true)]
    [InlineData("0.6.0", "0.7.0", false)]
    public void Each_version_is_news_once(string version, string? lastShown, bool expected) =>
        Assert.Equal(expected, UpdateCheck.IsNews(version, lastShown));

    [Fact]
    public void The_download_page_is_the_projects_own() =>
        Assert.StartsWith("https://github.com/crisptech/childlock/", UpdateCheck.DownloadPage);
}
