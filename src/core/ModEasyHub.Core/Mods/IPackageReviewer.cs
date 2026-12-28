using ModEasyHub.Core.Games;

namespace ModEasyHub.Core.Mods;

public enum ReviewDecision
{
    /// <summary>Go on with the install.</summary>
    Install,

    /// <summary>Do not install: the game stays as it was.</summary>
    Cancel
}

/// <summary>
/// Optional step of <see cref="ModUpdater"/> that looks at a package before it is installed.
/// </summary>
public interface IPackageReviewer
{
    /// <summary>
    /// Decides whether to install a package that is already downloaded and valid. Called on the
    /// context <see cref="ModUpdater.UpdateAsync"/> was called from. If it throws, the package is
    /// installed: a failed review never blocks an update.
    /// </summary>
    /// <param name="zipPath">The downloaded zip. Only to read it, and only until the task ends.</param>
    /// <param name="ct">The user cancelled the update: stop soon.</param>
    Task<ReviewDecision> ReviewAsync(Game game, string zipPath, CancellationToken ct);
}
