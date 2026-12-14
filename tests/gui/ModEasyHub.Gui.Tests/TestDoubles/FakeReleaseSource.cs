using ModEasyHub.Core.Repos;

namespace ModEasyHub.Gui.Tests.TestDoubles;

/// <summary>
/// Copy of the core tests' <c>FakeReleaseSource</c> (as in v1, each test project keeps its own doubles),
/// plus <see cref="CheckGate"/> to hold a check in progress. A repo with no programmed answer gives
/// <see cref="FetchStatus.NoRelease"/>, like GitHub's 404. Downloads as in the core copy: programmed
/// bytes per URL, in four chunks, with <see cref="DownloadGate"/> to hold one half-way.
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
