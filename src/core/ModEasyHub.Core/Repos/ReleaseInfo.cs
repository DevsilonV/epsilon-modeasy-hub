namespace ModEasyHub.Core.Repos;

/// <summary>
/// A file attached to a release. <see cref="Digest"/> is GitHub's hash of the file
/// (<c>sha256:…</c>), or <c>null</c> when GitHub gave none (older assets).
/// </summary>
public sealed record ReleaseAsset(string Name, long Size, string DownloadUrl, string? Digest);

/// <summary>A GitHub release: its numeric id, its tag and its files.</summary>
public sealed record ReleaseInfo(long Id, string Tag, IReadOnlyList<ReleaseAsset> Assets);
