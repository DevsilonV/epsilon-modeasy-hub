namespace ModEasyHub.Core.Repos;

public enum RepoCheckStatus
{
    /// <summary>The registry holds the repo's latest release (just read, or unchanged since the last check).</summary>
    Ok,

    /// <summary>The repo does not exist, is private or has no releases: its entry was removed.</summary>
    NoRelease,

    /// <summary>GitHub's limit is used up: the previous entry, if any, is kept.</summary>
    RateLimited,

    /// <summary>The check failed: the previous entry, if any, is kept.</summary>
    NetworkError
}

/// <summary>
/// Asks GitHub for the latest release of each repo and keeps the <see cref="RepoRegistry"/> up to date:
/// one request per repo (repeated repos, ignoring case, are asked once), conditional on the stored ETag.
/// The cache file is saved once, at the end.
/// </summary>
public sealed class ReleaseChecker(IReleaseSource source, RepoRegistry registry, JsonRepoCacheStore cache)
{
    /// <summary>
    /// Checks <paramref name="repos"/>. Network problems are reported per repo in the result, never thrown;
    /// a cancellation throws <see cref="OperationCanceledException"/> and does not save the cache.
    /// </summary>
    public async Task<IReadOnlyDictionary<RepoRef, RepoCheckStatus>> CheckAsync(IEnumerable<RepoRef> repos, CancellationToken ct)
    {
        var statuses = new Dictionary<RepoRef, RepoCheckStatus>();
        foreach (var repo in repos)
        {
            if (statuses.ContainsKey(repo))
                continue;

            var stored = registry.Get(repo);
            var result = await source.GetLatestAsync(repo, stored?.ETag, ct);
            statuses[repo] = Apply(repo, stored, result);
        }

        cache.Save(registry);
        return statuses;
    }

    private RepoCheckStatus Apply(RepoRef repo, RepoEntry? stored, ReleaseFetchResult result)
    {
        switch (result.Status)
        {
            case FetchStatus.Fetched when result.Release is not null:
                registry.Set(repo, new RepoEntry(result.ETag, result.Release));
                return RepoCheckStatus.Ok;

            case FetchStatus.NotModified when stored is not null:
                return RepoCheckStatus.Ok;

            case FetchStatus.NoRelease:
                registry.Remove(repo);
                return RepoCheckStatus.NoRelease;

            case FetchStatus.RateLimited:
                return RepoCheckStatus.RateLimited;

            default:
                // NetworkError, y también respuestas incoherentes: Fetched sin release o un 304
                // sin nada guardado (no se envió ETag). Se mantiene lo que hubiera.
                return RepoCheckStatus.NetworkError;
        }
    }
}
