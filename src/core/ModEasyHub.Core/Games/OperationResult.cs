using ModEasyHub.Core.Repos;

namespace ModEasyHub.Core.Games;

public sealed record OperationResult(GameLibraryError? Error, Game? Game)
{
    public bool IsSuccess => Error is null;

    public static OperationResult Success(Game? game = null) => new(null, game);

    public static OperationResult Failure(GameLibraryError error, Game? game = null) => new(error, game);
}

/// <summary>Result of adding a repository: the repo is set on success and on SaveFailed (the change stays in memory).</summary>
public sealed record RepoOperationResult(GameLibraryError? Error, RepoRef? Repo)
{
    public bool IsSuccess => Error is null;

    public static RepoOperationResult Success(RepoRef repo) => new(null, repo);

    public static RepoOperationResult Failure(GameLibraryError error, RepoRef? repo = null) => new(error, repo);
}
