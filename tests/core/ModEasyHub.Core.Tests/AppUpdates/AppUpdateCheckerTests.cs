using ModEasyHub.Core.AppUpdates;
using ModEasyHub.Core.Repos;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.AppUpdates;

public class AppUpdateCheckerTests
{
    private static readonly AppVersion V030 = new(0, 3, 0);
    private static readonly RepoRef AppRepo = AppUpdateChecker.AppRepo;

    private readonly FakeReleaseSource _source = new();
    private readonly AppUpdateChecker _checker;

    public AppUpdateCheckerTests() => _checker = new AppUpdateChecker(_source);

    private void Publish(string tag) =>
        _source.Results[AppRepo] = new ReleaseFetchResult(FetchStatus.Fetched, new ReleaseInfo(1, tag, []));

    [Fact]
    public void AppRepo_IsTheProgramRepository() =>
        Assert.Equal(new RepoRef("DevsilonV", "epsilon-modeasy-hub"), AppRepo);

    [Fact]
    public async Task Check_NewerRelease_ReturnsUpdate()
    {
        Publish("v0.4.0");

        var update = await _checker.CheckAsync(V030, CancellationToken.None);

        Assert.NotNull(update);
        Assert.Equal(new AppVersion(0, 4, 0), update.Latest);
        Assert.Equal(V030, update.Current);
        Assert.Equal("https://github.com/DevsilonV/epsilon-modeasy-hub/releases/tag/v0.4.0", update.ReleaseUrl);
    }

    [Fact]
    public async Task Check_SameVersion_ReturnsNull()
    {
        Publish("v0.3.0");

        Assert.Null(await _checker.CheckAsync(V030, CancellationToken.None));
    }

    [Fact]
    public async Task Check_LatestIsOlder_ReturnsNull()
    {
        Publish("v0.2.9");

        Assert.Null(await _checker.CheckAsync(V030, CancellationToken.None));
    }

    [Fact]
    public async Task Check_TagIsNotAVersion_ReturnsNull()
    {
        Publish("v0.4.0-beta");

        Assert.Null(await _checker.CheckAsync(V030, CancellationToken.None));
    }

    [Fact]
    public async Task Check_Dev_ReturnsNullWithoutAsking()
    {
        Publish("v0.4.0");

        Assert.Null(await _checker.CheckAsync(null, CancellationToken.None));
        Assert.Equal(0, _source.CallsFor(AppRepo));
    }

    [Theory]
    [InlineData(FetchStatus.NetworkError)]
    [InlineData(FetchStatus.RateLimited)]
    [InlineData(FetchStatus.NoRelease)]
    public async Task Check_FailedFetch_ReturnsNull(FetchStatus status)
    {
        _source.Results[AppRepo] = new ReleaseFetchResult(status);

        Assert.Null(await _checker.CheckAsync(V030, CancellationToken.None));
    }

    [Fact]
    public async Task Check_AsksOnlyTheAppRepo()
    {
        Publish("v0.4.0");

        await _checker.CheckAsync(V030, CancellationToken.None);

        Assert.Equal(1, _source.CallsFor(AppRepo));
        Assert.Equal(1, _source.TotalCalls);
    }
}

public class AppUpdateCheckerUnexpectedErrorTests
{
    /// <summary>Fuente que falla de una forma que <c>GitHubReleaseSource</c> no traduce a un estado (proxy o TLS rotos).</summary>
    private sealed class ThrowingReleaseSource(Exception error) : IReleaseSource
    {
        public Task<ReleaseFetchResult> GetLatestAsync(RepoRef repo, string? etag, CancellationToken ct) => throw error;

        public Task DownloadAsync(ReleaseAsset asset, Stream destination, IProgress<long>? bytesDownloaded, CancellationToken ct) =>
            throw error;
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(InvalidOperationException))]
    public async Task Check_UnexpectedException_ReturnsNull(Type errorType)
    {
        var checker = new AppUpdateChecker(new ThrowingReleaseSource((Exception)Activator.CreateInstance(errorType)!));

        Assert.Null(await checker.CheckAsync(new AppVersion(0, 3, 0), CancellationToken.None));
    }

    [Fact]
    public async Task Check_Cancelled_Throws()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var checker = new AppUpdateChecker(new ThrowingReleaseSource(new OperationCanceledException(cts.Token)));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => checker.CheckAsync(new AppVersion(0, 3, 0), cts.Token));
    }
}
