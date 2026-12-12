using ModEasyHub.Core.Repos;

namespace ModEasyHub.Gui.Tests.TestDoubles;

/// <summary>
/// Copy of the core tests' <c>FakeReleaseSource</c> (as in v1, each test project keeps its own doubles),
/// plus <see cref="CheckGate"/> to hold a check in progress. A repo with no programmed answer gives
/// <see cref="FetchStatus.NoRelease"/>, like GitHub's 404. Downloads arrive in T14.
/// </summary>
public sealed class FakeReleaseSource : IReleaseSource
{
    private readonly Dictionary<RepoRef, int> _calls = [];

    public Dictionary<RepoRef, ReleaseFetchResult> Results { get; } = [];

    public string? LastETagSent { get; private set; }

    /// <summary>Si se asigna, <see cref="GetLatestAsync"/> espera a que se complete (para ver el estado "Checking…").</summary>
    public TaskCompletionSource? CheckGate { get; set; }

    public int CallsFor(RepoRef repo) => _calls.GetValueOrDefault(repo);

    public int TotalCalls => _calls.Values.Sum();

    public async Task<ReleaseFetchResult> GetLatestAsync(RepoRef repo, string? etag, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _calls[repo] = CallsFor(repo) + 1;
        LastETagSent = etag;
        if (CheckGate is not null)
            await CheckGate.Task;
        return Results.GetValueOrDefault(repo) ?? new ReleaseFetchResult(FetchStatus.NoRelease);
    }

    public Task DownloadAsync(ReleaseAsset asset, Stream destination, IProgress<long>? bytesDownloaded, CancellationToken ct) =>
        throw new NotSupportedException("Downloads are added to the fake in T14.");
}
