using ModEasyHub.Core.Repos;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Repos;

public sealed class ReleaseCheckerTests : IDisposable
{
    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");
    private static readonly RepoRef Other = new("someone", "other-packs");

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "modeasyhub-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FakeReleaseSource _source = new();
    private readonly RepoRegistry _registry = new();

    private string CacheFile => Path.Combine(_dir, "repos-cache.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private ReleaseChecker Checker() => new(_source, _registry, new JsonRepoCacheStore(CacheFile));

    private static ReleaseInfo Release(long id, string tag) =>
        new(id, tag, [new ReleaseAsset("Mewgenics.zip", 2048, "https://example.test/Mewgenics.zip", "sha256:abc")]);

    [Fact]
    public async Task Check_Fetched_StoresEntryAndReportsOk()
    {
        _source.Results[Modpacks] = new ReleaseFetchResult(FetchStatus.Fetched, Release(5, "v5"), "\"etag-5\"");

        var result = await Checker().CheckAsync([Modpacks], CancellationToken.None);

        Assert.Equal(RepoCheckStatus.Ok, result[Modpacks]);
        var entry = _registry.Get(Modpacks)!;
        Assert.Equal("\"etag-5\"", entry.ETag);
        Assert.Equal(5, entry.Release.Id);
        Assert.Equal("v5", entry.Release.Tag);
    }

    [Fact]
    public async Task Check_SameRepoTwice_OneRequest()
    {
        _source.Results[Modpacks] = new ReleaseFetchResult(FetchStatus.Fetched, Release(5, "v5"), "\"etag-5\"");

        var result = await Checker().CheckAsync(
            [Modpacks, new RepoRef("devsilonv", "MODPACKS"), Other], CancellationToken.None);

        Assert.Equal(1, _source.CallsFor(Modpacks));
        Assert.Equal(2, _source.TotalCalls);
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task Check_SendsStoredETag()
    {
        _registry.Set(Modpacks, new RepoEntry("\"etag-4\"", Release(4, "v4")));
        _source.Results[Modpacks] = new ReleaseFetchResult(FetchStatus.NotModified, ETag: "\"etag-4\"");

        await Checker().CheckAsync([Modpacks], CancellationToken.None);

        Assert.Equal("\"etag-4\"", _source.LastETagSent);
    }

    [Fact]
    public async Task Check_UnknownRepo_SendsNoETag()
    {
        _source.Results[Modpacks] = new ReleaseFetchResult(FetchStatus.Fetched, Release(5, "v5"), "\"etag-5\"");

        await Checker().CheckAsync([Modpacks], CancellationToken.None);

        Assert.Equal(1, _source.CallsFor(Modpacks));
        Assert.Null(_source.LastETagSent);
    }

    [Fact]
    public async Task Check_NotModified_KeepsEntry()
    {
        var entry = new RepoEntry("\"etag-4\"", Release(4, "v4"));
        _registry.Set(Modpacks, entry);
        _source.Results[Modpacks] = new ReleaseFetchResult(FetchStatus.NotModified, ETag: "\"etag-4\"");

        var result = await Checker().CheckAsync([Modpacks], CancellationToken.None);

        Assert.Equal(RepoCheckStatus.Ok, result[Modpacks]);
        Assert.Same(entry, _registry.Get(Modpacks));
    }

    [Fact]
    public async Task Check_NoRelease_RemovesEntry()
    {
        _registry.Set(Modpacks, new RepoEntry("\"etag-4\"", Release(4, "v4")));
        _source.Results[Modpacks] = new ReleaseFetchResult(FetchStatus.NoRelease);

        var result = await Checker().CheckAsync([Modpacks], CancellationToken.None);

        Assert.Equal(RepoCheckStatus.NoRelease, result[Modpacks]);
        Assert.Null(_registry.Get(Modpacks));
    }

    [Theory]
    [InlineData(FetchStatus.NetworkError, RepoCheckStatus.NetworkError)]
    [InlineData(FetchStatus.RateLimited, RepoCheckStatus.RateLimited)]
    public async Task Check_NetworkError_KeepsOldEntryAndReportsError(FetchStatus fetch, RepoCheckStatus expected)
    {
        var entry = new RepoEntry("\"etag-4\"", Release(4, "v4"));
        _registry.Set(Modpacks, entry);
        _source.Results[Modpacks] = new ReleaseFetchResult(fetch);

        var result = await Checker().CheckAsync([Modpacks], CancellationToken.None);

        Assert.Equal(expected, result[Modpacks]);
        Assert.Same(entry, _registry.Get(Modpacks));
    }

    [Fact]
    public async Task Check_SavesCache()
    {
        _source.Results[Modpacks] = new ReleaseFetchResult(FetchStatus.Fetched, Release(5, "v5"), "\"etag-5\"");

        await Checker().CheckAsync([Modpacks], CancellationToken.None);

        var loaded = new JsonRepoCacheStore(CacheFile).Load().Get(Modpacks)!;
        Assert.Equal("\"etag-5\"", loaded.ETag);
        Assert.Equal("v5", loaded.Release.Tag);
    }

    [Fact]
    public async Task Check_Cancelled_Throws()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Checker().CheckAsync([Modpacks], cts.Token));
    }
}
