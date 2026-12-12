using ModEasyHub.Core.Repos;

namespace ModEasyHub.Core.Tests.TestDoubles;

/// <summary>
/// <see cref="IReleaseSource"/> without network: answers <see cref="GetLatestAsync"/> from a
/// programmed dictionary and records the calls. A repo with no programmed answer gives
/// <see cref="FetchStatus.NoRelease"/>, like GitHub's 404. Downloads arrive in T14.
/// </summary>
public sealed class FakeReleaseSource : IReleaseSource
{
    private readonly Dictionary<RepoRef, int> _calls = [];

    public Dictionary<RepoRef, ReleaseFetchResult> Results { get; } = [];

    /// <summary>ETag received in the last <see cref="GetLatestAsync"/> call.</summary>
    public string? LastETagSent { get; private set; }

    public int CallsFor(RepoRef repo) => _calls.GetValueOrDefault(repo);

    public int TotalCalls => _calls.Values.Sum();

    public Task<ReleaseFetchResult> GetLatestAsync(RepoRef repo, string? etag, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _calls[repo] = CallsFor(repo) + 1;
        LastETagSent = etag;
        return Task.FromResult(Results.GetValueOrDefault(repo) ?? new ReleaseFetchResult(FetchStatus.NoRelease));
    }

    public Task DownloadAsync(ReleaseAsset asset, Stream destination, IProgress<long>? bytesDownloaded, CancellationToken ct) =>
        throw new NotSupportedException("Downloads are added to the fake in T14.");
}
