using ModEasyHub.Core.Repos;

namespace ModEasyHub.Core.Games;

/// <summary>
/// The mod package installed in a game by the app: the release it came from and the hash of its zip
/// (<c>null</c> when GitHub gave none).
/// </summary>
public sealed record InstalledPackage(long ReleaseId, string Tag, string? Digest);

public sealed record Game(
    Guid Id,
    string Name,
    string ExePath,
    RepoRef? Repo = null,
    InstalledPackage? Installed = null)
{
    public string FolderPath => Path.GetDirectoryName(ExePath) ?? string.Empty;

    public string ExeFileName => Path.GetFileName(ExePath);

    public static Game FromExePath(string exePath)
    {
        var fullPath = Path.GetFullPath(exePath);
        return new Game(Guid.NewGuid(), Path.GetFileNameWithoutExtension(fullPath), fullPath);
    }
}
