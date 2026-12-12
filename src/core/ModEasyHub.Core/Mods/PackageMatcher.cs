using ModEasyHub.Core.Repos;

namespace ModEasyHub.Core.Mods;

public enum MatchKind
{
    /// <summary>The release has no zip for the game.</summary>
    None,

    /// <summary>Exactly one zip for the game: <see cref="PackageMatch.Asset"/> is set.</summary>
    One,

    /// <summary>Several zips match (names that differ only in case): an error of the package author.</summary>
    Ambiguous
}

public sealed record PackageMatch(MatchKind Kind, ReleaseAsset? Asset);

/// <summary>
/// Finds a game's zip in a release. The zip is named after the executable, with spaces turned into
/// <c>_</c> (GitHub turns spaces in asset names into dots), and the comparison ignores case:
/// <c>Very Safe Dino Park.exe</c> → <c>Very_Safe_Dino_Park.zip</c>.
/// </summary>
public static class PackageMatcher
{
    public static PackageMatch Match(ReleaseInfo release, string exeFileName)
    {
        var expected = Path.GetFileNameWithoutExtension(exeFileName).Replace(' ', '_') + ".zip";
        var matches = release.Assets
            .Where(a => string.Equals(a.Name, expected, StringComparison.OrdinalIgnoreCase))
            .Take(2)
            .ToList();

        return matches.Count switch
        {
            0 => new PackageMatch(MatchKind.None, null),
            1 => new PackageMatch(MatchKind.One, matches[0]),
            _ => new PackageMatch(MatchKind.Ambiguous, null)
        };
    }
}
