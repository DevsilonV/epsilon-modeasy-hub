using System.Net;
using ModEasyHub.Core.Repos;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Repos;

public sealed class GitHubReleaseSourceTests
{
    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");

    private const string ReleaseJson = """
        {
          "id": 123456,
          "tag_name": "v12",
          "name": "Pack 12",
          "assets": [
            {
              "name": "Mewgenics.zip",
              "size": 2048,
              "browser_download_url": "https://github.com/DevsilonV/modpacks/releases/download/v12/Mewgenics.zip",
              "digest": "sha256:abc123"
            },
            {
              "name": "Very_Safe_Dino_Park.zip",
              "size": 4096,
              "browser_download_url": "https://github.com/DevsilonV/modpacks/releases/download/v12/Very_Safe_Dino_Park.zip",
              "digest": null
            }
          ]
        }
        """;

    private readonly FakeHttpHandler _handler = new();
    private readonly GitHubReleaseSource _source;

    public GitHubReleaseSourceTests()
    {
        _source = new GitHubReleaseSource(new HttpClient(_handler));
    }

    [Fact]
    public async Task GetLatest_Ok_ParsesReleaseAndETag()
    {
        _handler.Respond = _ => FakeHttpHandler.Json(ReleaseJson, etag: "\"etag-1\"");

        var result = await _source.GetLatestAsync(Modpacks, null, CancellationToken.None);

        Assert.Equal(FetchStatus.Fetched, result.Status);
        Assert.Equal("\"etag-1\"", result.ETag);
        var release = Assert.IsType<ReleaseInfo>(result.Release);
        Assert.Equal(123456, release.Id);
        Assert.Equal("v12", release.Tag);
        Assert.Equal(2, release.Assets.Count);
        Assert.Equal(
            new ReleaseAsset("Mewgenics.zip", 2048,
                "https://github.com/DevsilonV/modpacks/releases/download/v12/Mewgenics.zip", "sha256:abc123"),
            release.Assets[0]);
        Assert.Equal("Very_Safe_Dino_Park.zip", release.Assets[1].Name);
        Assert.Null(release.Assets[1].Digest);
    }

    [Fact]
    public async Task GetLatest_NoAssets_IsFetchedWithEmptyList()
    {
        _handler.Respond = _ => FakeHttpHandler.Json("""{ "id": 1, "tag_name": "v1", "assets": [] }""");

        var result = await _source.GetLatestAsync(Modpacks, null, CancellationToken.None);

        Assert.Equal(FetchStatus.Fetched, result.Status);
        Assert.Empty(result.Release!.Assets);
        Assert.Null(result.ETag);
    }

    [Fact]
    public async Task GetLatest_SendsRequiredHeadersAndUrl()
    {
        _handler.Respond = _ => FakeHttpHandler.Json(ReleaseJson);

        await _source.GetLatestAsync(Modpacks, null, CancellationToken.None);

        var request = _handler.LastRequest!;
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.github.com/repos/DevsilonV/modpacks/releases/latest", request.RequestUri!.ToString());
        Assert.Equal("application/vnd.github+json", Assert.Single(request.Headers.Accept).MediaType);
        Assert.Equal(["2022-11-28"], request.Headers.GetValues("X-GitHub-Api-Version"));
        Assert.Equal("EpsilonModEasyHub", request.Headers.UserAgent.ToString());
        Assert.Empty(request.Headers.IfNoneMatch);
        Assert.Null(request.Headers.Authorization);
    }

    [Fact]
    public async Task GetLatest_WithETag_SendsIfNoneMatch_And304IsNotModified()
    {
        _handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotModified);

        var result = await _source.GetLatestAsync(Modpacks, "\"etag-1\"", CancellationToken.None);

        Assert.Equal("\"etag-1\"", Assert.Single(_handler.LastRequest!.Headers.IfNoneMatch).ToString());
        Assert.Equal(FetchStatus.NotModified, result.Status);
        Assert.Null(result.Release);
    }

    [Fact]
    public async Task GetLatest_404_IsNoRelease()
    {
        _handler.Respond = _ => FakeHttpHandler.Json("""{ "message": "Not Found" }""", HttpStatusCode.NotFound);

        var result = await _source.GetLatestAsync(Modpacks, null, CancellationToken.None);

        Assert.Equal(FetchStatus.NoRelease, result.Status);
    }

    [Fact]
    public async Task GetLatest_403WithRemainingZero_IsRateLimited()
    {
        _handler.Respond = _ =>
        {
            var response = FakeHttpHandler.Json("""{ "message": "API rate limit exceeded" }""", HttpStatusCode.Forbidden);
            response.Headers.Add("x-ratelimit-remaining", "0");
            return response;
        };

        var result = await _source.GetLatestAsync(Modpacks, null, CancellationToken.None);

        Assert.Equal(FetchStatus.RateLimited, result.Status);
    }

    [Fact]
    public async Task GetLatest_429_IsRateLimited()
    {
        _handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.TooManyRequests);

        var result = await _source.GetLatestAsync(Modpacks, null, CancellationToken.None);

        Assert.Equal(FetchStatus.RateLimited, result.Status);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GetLatest_OtherStatus_IsNetworkError(HttpStatusCode status)
    {
        _handler.Respond = _ => new HttpResponseMessage(status);

        var result = await _source.GetLatestAsync(Modpacks, null, CancellationToken.None);

        Assert.Equal(FetchStatus.NetworkError, result.Status);
    }

    [Fact]
    public async Task GetLatest_HandlerThrows_IsNetworkError()
    {
        _handler.Throw = new HttpRequestException("No route to host");

        var result = await _source.GetLatestAsync(Modpacks, null, CancellationToken.None);

        Assert.Equal(FetchStatus.NetworkError, result.Status);
    }

    [Fact]
    public async Task GetLatest_Timeout_IsNetworkError()
    {
        // HttpClient señala el timeout con TaskCanceledException aunque nadie haya cancelado.
        _handler.Throw = new TaskCanceledException("Timed out");

        var result = await _source.GetLatestAsync(Modpacks, null, CancellationToken.None);

        Assert.Equal(FetchStatus.NetworkError, result.Status);
    }

    [Fact]
    public async Task GetLatest_Cancelled_Throws()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _source.GetLatestAsync(Modpacks, null, cts.Token));
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("""{ "tag_name": "v1", "assets": [] }""")]
    [InlineData("""{ "id": 1, "tag_name": "v1", "assets": [ { "name": "A.zip", "size": 1 } ] }""")]
    [InlineData("""[]""")]
    public async Task GetLatest_MalformedJson_IsNetworkError(string body)
    {
        _handler.Respond = _ => FakeHttpHandler.Json(body);

        var result = await _source.GetLatestAsync(Modpacks, null, CancellationToken.None);

        Assert.Equal(FetchStatus.NetworkError, result.Status);
    }

    [Fact]
    public async Task Download_CopiesBytesAndReportsProgress()
    {
        var bytes = Enumerable.Range(0, 200_000).Select(i => (byte)i).ToArray();
        _handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
        var asset = new ReleaseAsset("Mewgenics.zip", bytes.Length, "https://example.test/Mewgenics.zip", null);
        var reported = new List<long>();
        using var destination = new MemoryStream();

        await _source.DownloadAsync(asset, destination, new SyncProgress(reported.Add), CancellationToken.None);

        Assert.Equal(bytes, destination.ToArray());
        Assert.Equal("https://example.test/Mewgenics.zip", _handler.LastRequest!.RequestUri!.ToString());
        Assert.Equal("EpsilonModEasyHub", _handler.LastRequest.Headers.UserAgent.ToString());
        Assert.NotEmpty(reported);
        Assert.Equal(bytes.Length, reported[^1]);
        Assert.Equal(reported.Order(), reported);
    }

    [Fact]
    public async Task Download_ErrorStatus_ThrowsHttpRequestException()
    {
        _handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotFound);
        var asset = new ReleaseAsset("Mewgenics.zip", 10, "https://example.test/Mewgenics.zip", null);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => _source.DownloadAsync(asset, new MemoryStream(), null, CancellationToken.None));
    }

    [Fact]
    public async Task Download_Cancelled_Throws()
    {
        _handler.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[10]) };
        var asset = new ReleaseAsset("Mewgenics.zip", 10, "https://example.test/Mewgenics.zip", null);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _source.DownloadAsync(asset, new MemoryStream(), null, cts.Token));
    }

    /// <summary>Progress&lt;T&gt; informa en otro hilo; este lo hace en el momento, para poder comprobarlo.</summary>
    private sealed class SyncProgress(Action<long> report) : IProgress<long>
    {
        public void Report(long value) => report(value);
    }
}
