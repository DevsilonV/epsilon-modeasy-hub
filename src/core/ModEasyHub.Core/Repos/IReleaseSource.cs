namespace ModEasyHub.Core.Repos;

public enum FetchStatus
{
    /// <summary>The latest release was read: <see cref="ReleaseFetchResult.Release"/> is set.</summary>
    Fetched,

    /// <summary>Same as the ETag sent: what was stored for the repo is still valid.</summary>
    NotModified,

    /// <summary>The repo does not exist, is private or has no releases.</summary>
    NoRelease,

    /// <summary>GitHub's limit for unauthenticated requests is used up.</summary>
    RateLimited,

    /// <summary>No connection, timeout, unexpected status or an unreadable answer.</summary>
    NetworkError
}

public sealed record ReleaseFetchResult(FetchStatus Status, ReleaseInfo? Release = null, string? ETag = null);

/// <summary>Where releases come from. Behind an interface so that tests never use the network.</summary>
public interface IReleaseSource
{
    /// <summary>
    /// Reads the latest release of <paramref name="repo"/>. Network problems are reported in the result,
    /// never thrown; only a cancellation through <paramref name="ct"/> throws <see cref="OperationCanceledException"/>.
    /// </summary>
    /// <param name="etag">ETag of the last answer for this repo, to ask "only if it changed".</param>
    Task<ReleaseFetchResult> GetLatestAsync(RepoRef repo, string? etag, CancellationToken ct);

    /// <summary>
    /// Copies the asset's file into <paramref name="destination"/>, reporting the bytes copied so far.
    /// Throws <see cref="HttpRequestException"/> or <see cref="IOException"/> if it fails and
    /// <see cref="OperationCanceledException"/> if it is cancelled.
    /// </summary>
    Task DownloadAsync(ReleaseAsset asset, Stream destination, IProgress<long>? bytesDownloaded, CancellationToken ct);
}
