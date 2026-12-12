namespace ModEasyHub.Core.Repos;

/// <summary>What the last check learned about a repo: its latest release and the ETag of that answer.</summary>
public sealed record RepoEntry(string? ETag, ReleaseInfo Release);

/// <summary>
/// In-memory record of what each repo contains, taken from its latest release. Lookups ignore case,
/// like <see cref="RepoRef"/>. It is a cache: see <see cref="JsonRepoCacheStore"/>.
/// </summary>
public sealed class RepoRegistry
{
    private readonly Dictionary<RepoRef, RepoEntry> _entries = [];

    public IReadOnlyDictionary<RepoRef, RepoEntry> All => _entries;

    public RepoEntry? Get(RepoRef repo) => _entries.GetValueOrDefault(repo);

    public void Set(RepoRef repo, RepoEntry entry)
    {
        // Quitar antes, para que la clave guardada sea la del último Set (con sus mayúsculas).
        _entries.Remove(repo);
        _entries[repo] = entry;
    }

    public void Remove(RepoRef repo) => _entries.Remove(repo);
}
