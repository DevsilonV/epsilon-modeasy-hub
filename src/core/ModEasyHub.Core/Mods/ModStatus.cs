using ModEasyHub.Core.Games;
using ModEasyHub.Core.Repos;

namespace ModEasyHub.Core.Mods;

public enum ModState
{
    /// <summary>The game's executable is gone: nothing else matters until it is back.</summary>
    ExeNotFound,

    /// <summary>No repo assigned and no repo in the list has a package for the game.</summary>
    NoRepoWithPackage,

    /// <summary>No repo assigned and several repos have a package: the user must choose.</summary>
    ChooseRepo,

    /// <summary>The assigned repo could not be checked and nothing is known about it from before.</summary>
    CheckFailed,

    /// <summary>The assigned repo has no release, or its latest release has no zip for the game.</summary>
    NoPackage,

    /// <summary>The latest release has several zips for the game (an error of the author).</summary>
    AmbiguousPackage,

    /// <summary>There is a package and the app has never installed one in this game.</summary>
    NotInstalled,

    /// <summary>The installed package comes from an older release.</summary>
    UpdateAvailable,

    /// <summary>The installed package comes from the latest release.</summary>
    UpToDate
}

/// <param name="InstalledTag">Tag of the installed release, if the app installed one.</param>
/// <param name="LatestTag">Tag of the repo's latest release, if it is known.</param>
public sealed record ModStatusInfo(ModState State, string? InstalledTag, string? LatestTag);

/// <summary>Works out what a game's card should say about its mods. Pure: reads, never changes anything.</summary>
public static class ModStatus
{
    /// <param name="candidates">Repos of the list with a package for the game (<see cref="GameLibrary.CandidateRepos"/>).</param>
    /// <param name="repoCheck">Result of the last check of the game's repo, or <c>null</c> if it was not checked.</param>
    public static ModStatusInfo Evaluate(
        GameItem item, IReadOnlyList<RepoRef> candidates, RepoRegistry registry, RepoCheckStatus? repoCheck)
    {
        var game = item.Game;
        var installedTag = game.Installed?.Tag;

        if (item.Status == GameStatus.NotFound)
            return new ModStatusInfo(ModState.ExeNotFound, installedTag, null);

        // Sin repo y un solo candidato: es el que ApplyRegistry asignará, así que se evalúa con él.
        var repo = game.Repo;
        if (repo is null)
        {
            if (candidates.Count == 0)
                return new ModStatusInfo(ModState.NoRepoWithPackage, installedTag, null);
            if (candidates.Count > 1)
                return new ModStatusInfo(ModState.ChooseRepo, installedTag, null);
            repo = candidates[0];
        }

        var entry = registry.Get(repo);
        if (entry is null)
        {
            var failed = repoCheck is RepoCheckStatus.RateLimited or RepoCheckStatus.NetworkError;
            return new ModStatusInfo(failed ? ModState.CheckFailed : ModState.NoPackage, installedTag, null);
        }

        var latestTag = entry.Release.Tag;
        var state = PackageMatcher.Match(entry.Release, game.ExeFileName).Kind switch
        {
            MatchKind.None => ModState.NoPackage,
            MatchKind.Ambiguous => ModState.AmbiguousPackage,
            _ when game.Installed is null => ModState.NotInstalled,
            _ when game.Installed.ReleaseId == entry.Release.Id => ModState.UpToDate,
            _ => ModState.UpdateAvailable
        };
        return new ModStatusInfo(state, installedTag, latestTag);
    }
}
