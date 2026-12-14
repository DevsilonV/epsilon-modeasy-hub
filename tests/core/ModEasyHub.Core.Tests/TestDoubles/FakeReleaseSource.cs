using ModEasyHub.Core.Repos;

namespace ModEasyHub.Core.Tests.TestDoubles;

/// <summary>
/// <see cref="IReleaseSource"/> without network: answers <see cref="GetLatestAsync"/> from a
/// programmed dictionary and records the calls. A repo with no programmed answer gives
/// <see cref="FetchStatus.NoRelease"/>, like GitHub's 404. Downloads serve the bytes programmed
/// for the asset's URL, in four chunks, and can be made to fail or to wait half-way.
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

    /// <summary>Bytes served for each <see cref="ReleaseAsset.DownloadUrl"/>. A missing URL fails like a 404.</summary>
    public Dictionary<string, byte[]> Downloads { get; } = [];

    /// <summary>If set, the download throws <see cref="HttpRequestException"/> once this many bytes were written.</summary>
    public long? FailDownloadAfterBytes { get; set; }

    /// <summary>If set, the download waits for it after writing its first chunk (cancellable through the token).</summary>
    public TaskCompletionSource? DownloadGate { get; set; }

    /// <summary>Completed when a download has written its first chunk.</summary>
    public TaskCompletionSource DownloadStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public int DownloadCalls { get; private set; }

    public async Task DownloadAsync(ReleaseAsset asset, Stream destination, IProgress<long>? bytesDownloaded, CancellationToken ct)
    {
        DownloadCalls++;
        ct.ThrowIfCancellationRequested();
        if (!Downloads.TryGetValue(asset.DownloadUrl, out var data))
            throw new HttpRequestException("Not found (test double).");

        var chunk = Math.Max(1, (data.Length + 3) / 4);
        long written = 0;
        while (written < data.Length)
        {
            ct.ThrowIfCancellationRequested();
            if (FailDownloadAfterBytes is { } limit && written >= limit)
                throw new HttpRequestException("Connection lost (test double).");

            var count = (int)Math.Min(chunk, data.Length - written);
            await destination.WriteAsync(data.AsMemory((int)written, count), ct);
            written += count;
            bytesDownloaded?.Report(written);

            if (DownloadStarted.TrySetResult() && DownloadGate is { } gate)
                await gate.Task.WaitAsync(ct);
        }
    }
}
