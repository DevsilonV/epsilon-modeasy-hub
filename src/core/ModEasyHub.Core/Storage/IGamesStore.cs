using ModEasyHub.Core.Games;
using ModEasyHub.Core.Repos;

namespace ModEasyHub.Core.Storage;

public interface IGamesStore
{
    StoreLoadResult Load();

    void Save(IReadOnlyList<Game> games, IReadOnlyList<RepoRef> repos);
}

public sealed record StoreLoadResult(
    IReadOnlyList<Game> Games,
    IReadOnlyList<RepoRef> Repos,
    bool RecoveredFromCorruption);

public sealed class GamesStoreException(string message, Exception? inner = null) : Exception(message, inner);
