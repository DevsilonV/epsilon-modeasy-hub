using ModEasyHub.Core.Games;
using ModEasyHub.Core.Repos;

namespace ModEasyHub.Core.Mods;

public enum UpdatePhase { Downloading, Reviewing, Installing }

/// <param name="Bytes">Bytes downloaded so far (while reviewing and installing, the whole zip).</param>
/// <param name="TotalBytes">Size of the zip as GitHub gives it.</param>
public sealed record UpdateProgress(UpdatePhase Phase, long Bytes, long TotalBytes);

public enum UpdateError
{
    /// <summary>Another update is running: only one at a time.</summary>
    UpdateInProgress,

    /// <summary>The game's .exe is gone (or the game is not in the list).</summary>
    ExeNotFound,

    /// <summary>The game has no repo assigned.</summary>
    NoRepo,

    /// <summary>The repo's latest release (as last checked) has no zip for the game.</summary>
    NoPackage,

    /// <summary>The release has several zips for the game.</summary>
    AmbiguousPackage,

    /// <summary>The download failed (network, disk in the data folder…).</summary>
    DownloadFailed,

    /// <summary>The user cancelled the download or the review, or the reviewer decided not to install.</summary>
    Cancelled,

    /// <summary>The zip broke the package rules: see <see cref="UpdateResult.Validation"/>.</summary>
    InvalidPackage,

    /// <summary>Not enough free space in the game's drive for the uncompressed package plus a margin.</summary>
    NotEnoughSpace,

    /// <summary>A file in the game folder could not be moved or written (usually the game is running).</summary>
    FilesInUse,

    /// <summary>No permission to write in the game folder.</summary>
    PermissionDenied,

    /// <summary>Anything else while installing. The game was left as it was.</summary>
    InstallFailed,

    /// <summary>The mods are installed but games.json could not be saved.</summary>
    SaveFailed
}

/// <param name="Validation">Set with <see cref="UpdateError.InvalidPackage"/>.</param>
/// <param name="Installed">The package now in the game: on success and with <see cref="UpdateError.SaveFailed"/>.</param>
public sealed record UpdateResult(UpdateError? Error, PackageValidation? Validation = null, InstalledPackage? Installed = null)
{
    public bool IsSuccess => Error is null;
}

/// <summary>
/// Updates a game's mods from its repo: download, validate, review (optional), stage, install
/// and mark installed.
/// One update at a time. Uses the release from the last check (the registry): it does not ask
/// GitHub again before downloading.
/// </summary>
/// <param name="freeSpace">Free bytes in the drive of a folder; by default, from <see cref="DriveInfo"/>.</param>
/// <param name="reviewer">Looks at each valid package before it is installed; by default, no review.</param>
public sealed class ModUpdater(
    GameLibrary library,
    RepoRegistry registry,
    IReleaseSource source,
    PackageInstaller installer,
    string downloadDirectory,
    Func<string, long>? freeSpace = null,
    IPackageReviewer? reviewer = null)
{
    /// <summary>Free space required beyond the uncompressed package.</summary>
    public const long SpaceMargin = 100L * 1024 * 1024;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Func<string, long> _freeSpace = freeSpace ?? DefaultFreeSpace;

    internal static long DefaultFreeSpace(string path) => new DriveInfo(path).AvailableFreeSpace;

    /// <summary>
    /// Updates the game's mods. Never throws: every problem is in the result. <paramref name="ct"/>
    /// only cancels the download and the review; once installing starts, it runs to the end.
    /// </summary>
    public async Task<UpdateResult> UpdateAsync(Guid gameId, IProgress<UpdateProgress>? progress, CancellationToken ct)
    {
        if (!_gate.Wait(0))
            return new UpdateResult(UpdateError.UpdateInProgress);

        try
        {
            return await RunAsync(gameId, progress, ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Recovers every game whose last install was interrupted (see <see cref="PackageInstaller.Recover"/>);
    /// a completed one is marked installed. Returns only the games where something was found. Skipped
    /// (empty) if an update is running. Never throws.
    /// </summary>
    public IReadOnlyList<(Game Game, RecoveryOutcome Outcome)> RecoverAll()
    {
        if (!_gate.Wait(0))
            return [];

        try
        {
            var results = new List<(Game, RecoveryOutcome)>();
            foreach (var game in library.GetGames().Select(g => g.Game))
            {
                var outcome = installer.Recover(game.FolderPath);
                if (outcome.Kind == RecoveryKind.Nothing)
                    continue;
                if (outcome is { Kind: RecoveryKind.Completed, Package: { } package })
                    library.MarkInstalled(game.Id, package);
                results.Add((game, outcome));
            }
            return results;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<UpdateResult> RunAsync(Guid gameId, IProgress<UpdateProgress>? progress, CancellationToken ct)
    {
        var item = library.GetGames().FirstOrDefault(g => g.Game.Id == gameId);
        if (item is null || item.Status == GameStatus.NotFound)
            return new UpdateResult(UpdateError.ExeNotFound);

        var game = item.Game;
        if (game.Repo is null)
            return new UpdateResult(UpdateError.NoRepo);

        if (registry.Get(game.Repo) is not { } entry)
            return new UpdateResult(UpdateError.NoPackage);

        var match = PackageMatcher.Match(entry.Release, game.ExeFileName);
        if (match.Kind == MatchKind.Ambiguous)
            return new UpdateResult(UpdateError.AmbiguousPackage);
        if (match.Asset is not { } asset)
            return new UpdateResult(UpdateError.NoPackage);

        var zipPath = Path.Combine(downloadDirectory, gameId.ToString("N") + ".zip");
        try
        {
            var downloadError = await DownloadAsync(asset, zipPath, progress, ct);
            if (downloadError is not null)
                return new UpdateResult(downloadError);

            // Without a reviewer the install starts here; with one, once the package is accepted.
            if (reviewer is null)
                ReportInstalling();

            var packageError = await Task.Run(() => CheckPackage(game, zipPath), CancellationToken.None);
            if (packageError is not null)
                return packageError;

            if (reviewer is not null)
            {
                progress?.Report(new UpdateProgress(UpdatePhase.Reviewing, asset.Size, asset.Size));
                if (!await IsAcceptedAsync(reviewer, game, zipPath, ct))
                    return new UpdateResult(UpdateError.Cancelled);
                ReportInstalling();
            }

            // From here on the token is ignored: an install is never left half-done by a cancel.
            var package = new InstalledPackage(entry.Release.Id, entry.Release.Tag, asset.Digest);
            return await Task.Run(() => Install(game, zipPath, package), CancellationToken.None);

            void ReportInstalling() =>
                progress?.Report(new UpdateProgress(UpdatePhase.Installing, asset.Size, asset.Size));
        }
        finally
        {
            TryDeleteFile(zipPath);
        }
    }

    private async Task<UpdateError?> DownloadAsync(
        ReleaseAsset asset, string zipPath, IProgress<UpdateProgress>? progress, CancellationToken ct)
    {
        try
        {
            Directory.CreateDirectory(downloadDirectory);
            await using var file = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None);
            var bytes = new InlineProgress<long>(b =>
                progress?.Report(new UpdateProgress(UpdatePhase.Downloading, b, asset.Size)));
            await source.DownloadAsync(asset, file, bytes, ct);
            return null;
        }
        catch (OperationCanceledException)
        {
            return UpdateError.Cancelled;
        }
        catch (Exception)
        {
            // Network, HTTP status or disk in the data folder: all of them, "the download failed".
            return UpdateError.DownloadFailed;
        }
    }

    /// <summary>False if the reviewer or the user cancelled. A review that fails accepts the package.</summary>
    private static async Task<bool> IsAcceptedAsync(
        IPackageReviewer reviewer, Game game, string zipPath, CancellationToken ct)
    {
        var decision = ReviewDecision.Install;
        try
        {
            decision = await reviewer.ReviewAsync(game, zipPath, ct);
        }
        catch (Exception)
        {
            // The review is only advice: without it, the update goes on as if there were no reviewer.
        }

        // The user's cancel wins, whatever the reviewer did with the token.
        return decision == ReviewDecision.Install && !ct.IsCancellationRequested;
    }

    /// <summary>The problem that prevents installing the package, or null. Changes nothing.</summary>
    private UpdateResult? CheckPackage(Game game, string zipPath)
    {
        var validation = PackageValidator.Validate(zipPath);
        if (!validation.IsValid)
            return new UpdateResult(UpdateError.InvalidPackage, validation);

        if (!HasEnoughSpace(game.FolderPath, validation.UncompressedBytes))
            return new UpdateResult(UpdateError.NotEnoughSpace, validation);

        return null;
    }

    private UpdateResult Install(Game game, string zipPath, InstalledPackage package)
    {
        // Leftovers of an interrupted install are dealt with before staging over them.
        var recovery = installer.Recover(game.FolderPath);
        if (recovery.Kind == RecoveryKind.Failed)
            return new UpdateResult(UpdateError.InstallFailed);
        if (recovery is { Kind: RecoveryKind.Completed, Package: { } completed })
            library.MarkInstalled(game.Id, completed);

        StagedPackage staged;
        try
        {
            staged = PackageStager.Stage(zipPath, game.FolderPath);
        }
        catch (Exception e)
        {
            TryDeleteFolder(Path.Combine(game.FolderPath, PackageStager.StagingFolderName));
            return new UpdateResult(e switch
            {
                UnauthorizedAccessException => UpdateError.PermissionDenied,
                IOException => UpdateError.FilesInUse,
                _ => UpdateError.InstallFailed
            });
        }

        var installError = installer.Install(staged, game.FolderPath, package);
        if (installError is not null)
        {
            return new UpdateResult(installError switch
            {
                InstallError.FilesInUse => UpdateError.FilesInUse,
                InstallError.PermissionDenied => UpdateError.PermissionDenied,
                _ => UpdateError.InstallFailed
            });
        }

        var saved = library.MarkInstalled(game.Id, package);
        return saved.IsSuccess
            ? new UpdateResult(null, Installed: package)
            : new UpdateResult(UpdateError.SaveFailed, Installed: package);
    }

    /// <summary>If the free space cannot be read, the update goes ahead: it is only a safety check.</summary>
    private bool HasEnoughSpace(string folder, long uncompressedBytes)
    {
        try
        {
            return _freeSpace(folder) >= uncompressedBytes + SpaceMargin;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return true;
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Best effort: the next update of this game overwrites it.
        }
    }

    private static void TryDeleteFolder(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Best effort: the next Stage deletes it.
        }
    }

    /// <summary>Calls the handler right away, on the reporting thread (Progress&lt;T&gt; would post it later).</summary>
    private sealed class InlineProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }
}
