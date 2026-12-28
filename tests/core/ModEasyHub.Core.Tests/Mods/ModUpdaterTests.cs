using ModEasyHub.Core.Games;
using ModEasyHub.Core.IO;
using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Repos;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Mods;

public sealed class ModUpdaterTests : IDisposable
{
    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");
    private const string ZipUrl = "https://example.test/v12/Mewgenics.zip";

    private readonly TempDir _temp = new();
    private readonly string _gameFolder;
    private readonly string _downloads;
    private readonly InMemoryGamesStore _store;
    private readonly GameLibrary _library;
    private readonly RepoRegistry _registry = new();
    private readonly FakeReleaseSource _source = new();
    private readonly Game _game;
    private Func<string, long>? _freeSpace;
    private Action<InstallStep>? _installerHook;
    private FakePackageReviewer? _reviewer;

    public ModUpdaterTests()
    {
        _gameFolder = _temp.File("Mewgenics");
        Directory.CreateDirectory(_gameFolder);
        File.WriteAllText(Path.Combine(_gameFolder, "Mewgenics.exe"), "game exe");
        _downloads = _temp.File("downloads");

        _game = Game.FromExePath(Path.Combine(_gameFolder, "Mewgenics.exe")) with { Repo = Modpacks };
        _store = new InMemoryGamesStore(_game);
        _store.Repos.Add(Modpacks);
        _library = new GameLibrary(_store, new PhysicalFileSystem());
        _library.Load();

        PublishRelease(ValidZip());
    }

    public void Dispose() => _temp.Dispose();

    private ModUpdater Updater() =>
        new(_library, _registry, _source, new PackageInstaller(_installerHook), _downloads, _freeSpace, _reviewer);

    private static byte[] ZipBytes(ZipBuilder zip)
    {
        var path = Path.Combine(Path.GetTempPath(), "modeasy-zip-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            zip.Save(path);
            return File.ReadAllBytes(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static byte[] ValidZip() => ZipBytes(new ZipBuilder()
        .Add("winhttp.dll", "loader")
        .Add("BepInEx/core/BepInEx.dll", new byte[4000])
        .Add("BepInEx/plugins/A.dll", "plugin A"));

    /// <summary>Release 12 (v12) with Mewgenics.zip serving <paramref name="zip"/>.</summary>
    private void PublishRelease(byte[] zip, params ReleaseAsset[] extraAssets)
    {
        var asset = new ReleaseAsset("Mewgenics.zip", zip.Length, ZipUrl, "sha256:v12");
        _registry.Set(Modpacks, new RepoEntry("\"etag\"", new ReleaseInfo(12, "v12", [asset, .. extraAssets])));
        _source.Downloads[ZipUrl] = zip;
    }

    private Game StoredGame() => Assert.Single(_store.Games);

    private bool GameFile(string relative) => File.Exists(Path.Combine(_gameFolder, relative));

    private bool DownloadsEmpty() =>
        !Directory.Exists(_downloads) || !Directory.EnumerateFileSystemEntries(_downloads).Any();

    /// <summary>Records reports synchronously, in order (Progress&lt;T&gt; would post them later).</summary>
    private sealed class ProgressLog : IProgress<UpdateProgress>
    {
        public List<UpdateProgress> Reports { get; } = [];

        public void Report(UpdateProgress value) => Reports.Add(value);
    }

    [Fact]
    public async Task Update_Success_InstallsMarksInstalledAndDeletesZip()
    {
        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Error);
        var expected = new InstalledPackage(12, "v12", "sha256:v12");
        Assert.Equal(expected, result.Installed);
        Assert.Equal(expected, StoredGame().Installed);
        Assert.True(GameFile("BepInEx/core/BepInEx.dll"));
        Assert.True(GameFile("BepInEx/plugins/A.dll"));
        Assert.True(GameFile("winhttp.dll"));
        Assert.True(DownloadsEmpty());
    }

    [Fact]
    public async Task Update_ReportsDownloadingThenInstalling()
    {
        var log = new ProgressLog();

        await Updater().UpdateAsync(_game.Id, log, CancellationToken.None);

        var phases = log.Reports.Select(r => r.Phase).Distinct().ToList();
        Assert.Equal([UpdatePhase.Downloading, UpdatePhase.Installing], phases);
        var downloading = log.Reports.Where(r => r.Phase == UpdatePhase.Downloading).ToList();
        Assert.True(downloading.Count > 1);
        Assert.All(downloading, r => Assert.Equal(_source.Downloads[ZipUrl].Length, r.TotalBytes));
        Assert.Equal(_source.Downloads[ZipUrl].Length, downloading[^1].Bytes);
        Assert.Equal(downloading.Select(r => r.Bytes).Order(), downloading.Select(r => r.Bytes));
    }

    [Fact]
    public async Task Update_CancelDuringDownload_CancelledGameUntouchedZipDeleted()
    {
        var before = FolderSnapshot.Take(_gameFolder);
        _source.DownloadGate = new TaskCompletionSource();
        using var cts = new CancellationTokenSource();

        var update = Updater().UpdateAsync(_game.Id, null, cts.Token);
        await _source.DownloadStarted.Task;
        Assert.False(DownloadsEmpty()); // the partial zip is there
        cts.Cancel();
        var result = await update;

        Assert.Equal(UpdateError.Cancelled, result.Error);
        Assert.Equal(before, FolderSnapshot.Take(_gameFolder));
        Assert.Null(StoredGame().Installed);
        Assert.True(DownloadsEmpty());
    }

    [Fact]
    public async Task Update_NetworkDropMidDownload_DownloadFailedGameUntouchedZipDeleted()
    {
        var before = FolderSnapshot.Take(_gameFolder);
        _source.FailDownloadAfterBytes = 100;

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.DownloadFailed, result.Error);
        Assert.Equal(before, FolderSnapshot.Take(_gameFolder));
        Assert.Null(StoredGame().Installed);
        Assert.True(DownloadsEmpty());
    }

    [Fact]
    public async Task Update_InvalidPackage_ReturnsProblem()
    {
        PublishRelease(ZipBytes(new ZipBuilder().Add("BepInEx/core/BepInEx.dll").Add("readme.txt")));
        var before = FolderSnapshot.Take(_gameFolder);

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.InvalidPackage, result.Error);
        Assert.NotNull(result.Validation);
        Assert.Equal(PackageProblem.FileNotAllowed, result.Validation.Problem);
        Assert.Equal("readme.txt", result.Validation.Entry);
        Assert.Equal(before, FolderSnapshot.Take(_gameFolder));
        Assert.True(DownloadsEmpty());
    }

    [Fact]
    public async Task Update_NotEnoughSpace()
    {
        string? askedFor = null;
        _freeSpace = path =>
        {
            askedFor = path;
            return 50L * 1024 * 1024; // less than 100 MiB of margin
        };
        var before = FolderSnapshot.Take(_gameFolder);

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.NotEnoughSpace, result.Error);
        Assert.Equal(_gameFolder, askedFor);
        Assert.Equal(before, FolderSnapshot.Take(_gameFolder));
        Assert.True(DownloadsEmpty());
    }

    [Fact]
    public async Task Update_EnoughSpace_Installs()
    {
        _freeSpace = _ => 100L * 1024 * 1024 + 4100;

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Update_SecondWhileFirstRunning_UpdateInProgress()
    {
        _source.DownloadGate = new TaskCompletionSource();
        var updater = Updater();

        var first = updater.UpdateAsync(_game.Id, null, CancellationToken.None);
        await _source.DownloadStarted.Task;
        var second = await updater.UpdateAsync(_game.Id, null, CancellationToken.None);
        _source.DownloadGate.SetResult();
        var firstResult = await first;

        Assert.Equal(UpdateError.UpdateInProgress, second.Error);
        Assert.True(firstResult.IsSuccess);
        Assert.Equal(1, _source.DownloadCalls);
    }

    [Fact]
    public async Task Update_AfterFinishing_CanRunAgain()
    {
        var updater = Updater();
        _source.FailDownloadAfterBytes = 0;
        await updater.UpdateAsync(_game.Id, null, CancellationToken.None);
        _source.FailDownloadAfterBytes = null;

        var result = await updater.UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Update_ExeNotFound()
    {
        File.Delete(Path.Combine(_gameFolder, "Mewgenics.exe"));

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.ExeNotFound, result.Error);
        Assert.Equal(0, _source.DownloadCalls);
    }

    [Fact]
    public async Task Update_GameNotInList_ExeNotFound()
    {
        var result = await Updater().UpdateAsync(Guid.NewGuid(), null, CancellationToken.None);

        Assert.Equal(UpdateError.ExeNotFound, result.Error);
    }

    [Fact]
    public async Task Update_NoRepo()
    {
        _library.RemoveRepo(Modpacks);

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.NoRepo, result.Error);
        Assert.Equal(0, _source.DownloadCalls);
    }

    [Fact]
    public async Task Update_NoPackage()
    {
        _registry.Set(Modpacks, new RepoEntry(null, new ReleaseInfo(12, "v12",
            [new ReleaseAsset("Other.zip", 10, "https://example.test/Other.zip", null)])));

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.NoPackage, result.Error);
        Assert.Equal(0, _source.DownloadCalls);
    }

    [Fact]
    public async Task Update_RepoNotInRegistry_NoPackage()
    {
        _registry.Remove(Modpacks);

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.NoPackage, result.Error);
    }

    [Fact]
    public async Task Update_AmbiguousPackage()
    {
        PublishRelease(ValidZip(), new ReleaseAsset("MEWGENICS.ZIP", 10, "https://example.test/upper.zip", null));

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.AmbiguousPackage, result.Error);
        Assert.Equal(0, _source.DownloadCalls);
    }

    [Fact]
    public async Task Update_ReadOnlyGameFolder_PermissionDenied()
    {
        _installerHook = step =>
        {
            if (step == InstallStep.Started)
                throw new UnauthorizedAccessException();
        };
        var before = FolderSnapshot.Take(_gameFolder);

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.PermissionDenied, result.Error);
        Assert.Equal(before, FolderSnapshot.Take(_gameFolder));
        Assert.Null(StoredGame().Installed);
        Assert.True(DownloadsEmpty());
    }

    [Fact]
    public async Task Update_FilesInUse()
    {
        _installerHook = step =>
        {
            if (step == InstallStep.NewPlaced)
                throw new IOException("in use");
        };

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.FilesInUse, result.Error);
        Assert.Null(StoredGame().Installed);
    }

    [Fact]
    public async Task Update_SaveFails_SaveFailedButFilesInstalled()
    {
        _store.ThrowOnSave = true;

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.SaveFailed, result.Error);
        Assert.Equal(new InstalledPackage(12, "v12", "sha256:v12"), result.Installed);
        Assert.True(GameFile("BepInEx/core/BepInEx.dll"));
        Assert.True(DownloadsEmpty());
    }

    [Fact]
    public void DefaultFreeSpace_RealFolder_Positive()
    {
        Assert.True(ModUpdater.DefaultFreeSpace(_gameFolder) > 0);
    }

    private string BackupPath => Path.Combine(_gameFolder, PackageInstaller.BackupFolderName);

    /// <summary>The game as an install interrupted at <paramref name="step"/> leaves it, with an old BepInEx moved away.</summary>
    private void LeaveInterruptedInstall(InstallStep step, InstalledPackage package)
    {
        Directory.CreateDirectory(Path.Combine(BackupPath, "BepInEx", "plugins"));
        File.WriteAllText(Path.Combine(BackupPath, "BepInEx", "plugins", "Old.dll"), "old plugin");
        new InstallJournal(step, package, [], [], HadBepInEx: true)
            .Save(Path.Combine(BackupPath, PackageInstaller.JournalFileName));
    }

    [Fact]
    public void RecoverAll_NothingPending_Empty()
    {
        Assert.Empty(Updater().RecoverAll());
        Assert.Null(StoredGame().Installed);
    }

    [Fact]
    public void RecoverAll_Completed_MarksInstalled()
    {
        var package = new InstalledPackage(11, "v11", "sha256:v11");
        LeaveInterruptedInstall(InstallStep.Swapped, package);

        var results = Updater().RecoverAll();

        var (game, outcome) = Assert.Single(results);
        Assert.Equal(_game.Id, game.Id);
        Assert.Equal(new RecoveryOutcome(RecoveryKind.Completed, package), outcome);
        Assert.Equal(package, StoredGame().Installed);
        Assert.False(Directory.Exists(BackupPath));
    }

    [Fact]
    public void RecoverAll_RolledBack_ReportedAndNotMarked()
    {
        LeaveInterruptedInstall(InstallStep.OldMoved, new InstalledPackage(11, "v11", "sha256:v11"));

        var (_, outcome) = Assert.Single(Updater().RecoverAll());

        Assert.Equal(RecoveryKind.RolledBack, outcome.Kind);
        Assert.Null(StoredGame().Installed);
        Assert.True(GameFile("BepInEx/plugins/Old.dll"));
    }

    [Fact]
    public void RecoverAll_MissingGameFolder_Skipped()
    {
        Directory.Delete(_gameFolder, recursive: true);

        Assert.Empty(Updater().RecoverAll());
    }

    [Fact]
    public async Task Update_WithInterruptedInstall_RecoversThenInstalls()
    {
        LeaveInterruptedInstall(InstallStep.OldMoved, new InstalledPackage(11, "v11", "sha256:v11"));

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new InstalledPackage(12, "v12", "sha256:v12"), StoredGame().Installed);
        Assert.True(GameFile("BepInEx/plugins/A.dll"));
        Assert.False(GameFile("BepInEx/plugins/Old.dll"));
        Assert.False(Directory.Exists(BackupPath));
    }

    [Fact]
    public async Task Update_InterruptedInstallCannotBeRecovered_InstallFailedAndBackupKept()
    {
        LeaveInterruptedInstall(InstallStep.OldMoved, new InstalledPackage(11, "v11", "sha256:v11"));
        // A file where the old BepInEx must go back makes the recovery fail.
        File.WriteAllText(Path.Combine(_gameFolder, "BepInEx"), "in the way");

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.InstallFailed, result.Error);
        Assert.True(File.Exists(Path.Combine(BackupPath, "BepInEx", "plugins", "Old.dll")));
        Assert.Null(StoredGame().Installed);
    }

    [Fact]
    public async Task Update_InterruptedInstallCompletedThenNewInstallFails_PreviousPackageMarked()
    {
        var v11 = new InstalledPackage(11, "v11", "sha256:v11");
        LeaveInterruptedInstall(InstallStep.Swapped, v11);
        _installerHook = step =>
        {
            if (step == InstallStep.OldMoved)
                throw new IOException("in use");
        };

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.FilesInUse, result.Error);
        Assert.Equal(v11, StoredGame().Installed);
    }

    [Fact]
    public async Task Update_ReviewerAccepts_GetsGameAndZipThenInstalls()
    {
        Game? reviewed = null;
        byte[]? zip = null;
        var installedDuringReview = true;
        _reviewer = new FakePackageReviewer((game, zipPath, _) =>
        {
            reviewed = game;
            zip = File.ReadAllBytes(zipPath);
            installedDuringReview = Directory.Exists(Path.Combine(_gameFolder, "BepInEx"));
            return Task.FromResult(ReviewDecision.Install);
        });

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(_game.Id, reviewed?.Id);
        Assert.Equal(_source.Downloads[ZipUrl], zip);
        Assert.False(installedDuringReview);
        Assert.True(GameFile("BepInEx/plugins/A.dll"));
        Assert.True(DownloadsEmpty());
    }

    [Fact]
    public async Task Update_WithReviewer_ReportsReviewingBeforeInstalling()
    {
        _reviewer = new FakePackageReviewer(ReviewDecision.Install);
        var log = new ProgressLog();

        await Updater().UpdateAsync(_game.Id, log, CancellationToken.None);

        Assert.Equal([UpdatePhase.Downloading, UpdatePhase.Reviewing, UpdatePhase.Installing],
            log.Reports.Select(r => r.Phase).Distinct());
    }

    [Fact]
    public async Task Update_ReviewerCancels_CancelledGameUntouchedZipDeleted()
    {
        // An interrupted install is pending: the review comes before recovering it.
        LeaveInterruptedInstall(InstallStep.OldMoved, new InstalledPackage(11, "v11", "sha256:v11"));
        _reviewer = new FakePackageReviewer(ReviewDecision.Cancel);
        var before = FolderSnapshot.Take(_gameFolder);

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        AssertCancelledAndUntouched(result, before);
    }

    [Fact]
    public async Task Update_CancelDuringReview_CancelledGameUntouchedZipDeleted()
    {
        using var cts = new CancellationTokenSource();
        _reviewer = new FakePackageReviewer(async (_, _, ct) =>
        {
            cts.Cancel();
            await Task.Delay(Timeout.Infinite, ct);
            return ReviewDecision.Install;
        });
        var before = FolderSnapshot.Take(_gameFolder);

        var result = await Updater().UpdateAsync(_game.Id, null, cts.Token).WaitAsync(TimeSpan.FromSeconds(10));

        AssertCancelledAndUntouched(result, before);
    }

    [Fact]
    public async Task Update_CancelJustAsReviewAccepts_Cancelled()
    {
        using var cts = new CancellationTokenSource();
        _reviewer = new FakePackageReviewer((_, _, _) =>
        {
            cts.Cancel();
            return Task.FromResult(ReviewDecision.Install);
        });
        var before = FolderSnapshot.Take(_gameFolder);

        var result = await Updater().UpdateAsync(_game.Id, null, cts.Token);

        AssertCancelledAndUntouched(result, before);
    }

    [Fact]
    public async Task Update_CancelOnceInstalling_InstallsAnyway()
    {
        using var cts = new CancellationTokenSource();
        _reviewer = new FakePackageReviewer(ReviewDecision.Install);
        _installerHook = _ => cts.Cancel();

        var result = await Updater().UpdateAsync(_game.Id, null, cts.Token);

        Assert.Equal(1, _reviewer.Calls);
        Assert.True(cts.IsCancellationRequested);
        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(OperationCanceledException))] // its own timeout, not the user
    public async Task Update_ReviewerThrows_InstallsAnyway(Type exception)
    {
        _reviewer = new FakePackageReviewer((_, _, _) => throw (Exception)Activator.CreateInstance(exception)!);

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(1, _reviewer.Calls);
        Assert.True(result.IsSuccess);
        Assert.True(GameFile("BepInEx/plugins/A.dll"));
    }

    [Fact]
    public async Task Update_InvalidPackage_NotReviewed()
    {
        PublishRelease(ZipBytes(new ZipBuilder().Add("BepInEx/core/BepInEx.dll").Add("readme.txt")));
        _reviewer = new FakePackageReviewer(ReviewDecision.Install);

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.InvalidPackage, result.Error);
        Assert.Equal(0, _reviewer.Calls);
    }

    [Fact]
    public async Task Update_NotEnoughSpace_NotReviewed()
    {
        _freeSpace = _ => 0;
        _reviewer = new FakePackageReviewer(ReviewDecision.Install);

        var result = await Updater().UpdateAsync(_game.Id, null, CancellationToken.None);

        Assert.Equal(UpdateError.NotEnoughSpace, result.Error);
        Assert.Equal(0, _reviewer.Calls);
    }

    private void AssertCancelledAndUntouched(UpdateResult result, Dictionary<string, string> before)
    {
        Assert.Equal(UpdateError.Cancelled, result.Error);
        Assert.Equal(before, FolderSnapshot.Take(_gameFolder));
        Assert.Null(StoredGame().Installed);
        Assert.True(DownloadsEmpty());
    }
}
