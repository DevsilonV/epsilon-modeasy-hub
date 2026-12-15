using ModEasyHub.Core.Games;
using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Mods;

/// <summary>
/// Recovery of an install interrupted by a crash or a closed app. The interrupted state is made by
/// failing an install with the rollback switched off (<see cref="PackageInstaller.SkipRollback"/>),
/// which leaves the disk as a crash at that point would.
/// </summary>
public sealed class PackageInstallerRecoveryTests : IDisposable
{
    private static readonly InstalledPackage Package = new(42, "v12", "sha256:abc");

    private readonly TempDir _temp = new();
    private readonly string _game;
    private readonly string _zip;

    public PackageInstallerRecoveryTests()
    {
        _game = _temp.File("Mewgenics");
        Directory.CreateDirectory(_game);
        _zip = _temp.File("Mewgenics.zip");
        Write("Mewgenics.exe", "game exe");
        Write("UnityPlayer.dll", "unity");
    }

    public void Dispose() => _temp.Dispose();

    private void Write(string relative, string content)
    {
        var path = Path.Combine(_game, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private string Read(string relative) => File.ReadAllText(Path.Combine(_game, relative));

    private bool Exists(string relative) =>
        File.Exists(Path.Combine(_game, relative)) || Directory.Exists(Path.Combine(_game, relative));

    private string BackupPath => Path.Combine(_game, PackageInstaller.BackupFolderName);

    private string JournalPath => Path.Combine(BackupPath, PackageInstaller.JournalFileName);

    private void GiveOldBepInEx()
    {
        Write("winhttp.dll", "old loader");
        Write("BepInEx/core/BepInEx.dll", "old core");
        Write("BepInEx/plugins/Old.dll", "old plugin");
        Write("BepInEx/config/A.cfg", "player A settings");
    }

    private StagedPackage StageNewPackage()
    {
        File.Delete(_zip);
        new ZipBuilder()
            .Add("winhttp.dll", "new loader")
            .Add("doorstop_config.ini", "doorstop")
            .Add("BepInEx/core/BepInEx.dll", "new core")
            .Add("BepInEx/plugins/New.dll", "new plugin")
            .Save(_zip);
        return PackageStager.Stage(_zip, _game);
    }

    /// <summary>Leaves the game as a crash would, with the journal at <paramref name="journalStep"/>.</summary>
    private void Interrupt(InstallStep journalStep, StagedPackage? staged = null)
    {
        staged ??= StageNewPackage();
        var crashBefore = journalStep + 1;
        var installer = new PackageInstaller(step =>
        {
            if (step == crashBefore)
                throw new IOException("crash");
        }) { SkipRollback = true };

        Assert.NotNull(installer.Install(staged, _game, Package));
        Assert.Equal(journalStep, InstallJournal.TryLoad(JournalPath)?.Step);
    }

    public static TheoryData<InstallStep> StepsBeforeSwapped() =>
        new() { InstallStep.Started, InstallStep.RootBackedUp, InstallStep.OldMoved, InstallStep.NewPlaced };

    [Fact]
    public void Recover_NothingPending_Nothing()
    {
        GiveOldBepInEx();
        var before = FolderSnapshot.Take(_game);

        var outcome = new PackageInstaller().Recover(_game);

        Assert.Equal(new RecoveryOutcome(RecoveryKind.Nothing), outcome);
        Assert.Equal(before, FolderSnapshot.Take(_game));
    }

    [Fact]
    public void Recover_OnlyStaging_DeletesIt()
    {
        GiveOldBepInEx();
        var before = FolderSnapshot.Take(_game);
        StageNewPackage();

        var outcome = new PackageInstaller().Recover(_game);

        Assert.Equal(RecoveryKind.Nothing, outcome.Kind);
        Assert.False(Exists(PackageStager.StagingFolderName));
        Assert.Equal(before, FolderSnapshot.Take(_game));
    }

    [Theory]
    [MemberData(nameof(StepsBeforeSwapped))]
    public void Recover_AfterStep_RolledBackGameIdentical(InstallStep journalStep)
    {
        GiveOldBepInEx();
        var before = FolderSnapshot.Take(_game);
        Interrupt(journalStep);

        var outcome = new PackageInstaller().Recover(_game);

        Assert.Equal(new RecoveryOutcome(RecoveryKind.RolledBack), outcome);
        Assert.Equal(before, FolderSnapshot.Take(_game));
    }

    [Theory]
    [MemberData(nameof(StepsBeforeSwapped))]
    public void Recover_FirstInstall_AfterStep_RolledBackNoBepInEx(InstallStep journalStep)
    {
        var before = FolderSnapshot.Take(_game);
        Interrupt(journalStep);

        var outcome = new PackageInstaller().Recover(_game);

        Assert.Equal(RecoveryKind.RolledBack, outcome.Kind);
        Assert.False(Exists("BepInEx"));
        Assert.Equal(before, FolderSnapshot.Take(_game));
    }

    [Fact]
    public void Recover_CrashMidRootCopy_RolledBackGameIdentical()
    {
        GiveOldBepInEx();
        var before = FolderSnapshot.Take(_game);
        var staged = StageNewPackage();
        // winhttp.dll is copied (replacing the game's) and then the copy of the missing second file fails.
        File.Delete(Path.Combine(staged.StagingPath, "root", "doorstop_config.ini"));
        var installer = new PackageInstaller { SkipRollback = true };
        installer.Install(staged, _game, Package);
        Assert.Equal("new loader", Read("winhttp.dll"));

        var outcome = new PackageInstaller().Recover(_game);

        Assert.Equal(RecoveryKind.RolledBack, outcome.Kind);
        Assert.Equal(before, FolderSnapshot.Take(_game));
    }

    [Fact]
    public void Recover_AfterSwapped_CompletedWithPackage()
    {
        GiveOldBepInEx();
        var staged = StageNewPackage();
        // A crash after step 5 but before the clean-up: the game is updated, the temporary folders remain.
        var keepBackup = new PackageInstaller(step =>
        {
            if (step == InstallStep.Swapped)
                CopyFolder(BackupPath, _temp.File("backup-copy"));
        });
        keepBackup.Install(staged, _game, Package);
        CopyFolder(_temp.File("backup-copy"), BackupPath);
        new InstallJournal(InstallStep.Swapped, Package, ["winhttp.dll"], ["doorstop_config.ini"], true).Save(JournalPath);
        Directory.CreateDirectory(Path.Combine(_game, PackageStager.StagingFolderName, "root"));
        var updated = FolderSnapshot.Take(_game, PackageInstaller.BackupFolderName, PackageStager.StagingFolderName);

        var outcome = new PackageInstaller().Recover(_game);

        Assert.Equal(new RecoveryOutcome(RecoveryKind.Completed, Package), outcome);
        Assert.False(Exists(PackageInstaller.BackupFolderName));
        Assert.False(Exists(PackageStager.StagingFolderName));
        Assert.Equal(updated, FolderSnapshot.Take(_game));
        Assert.Equal("new core", Read("BepInEx/core/BepInEx.dll"));
    }

    [Fact]
    public void Recover_CorruptJournal_RollsBack()
    {
        GiveOldBepInEx();
        var before = FolderSnapshot.Take(_game);
        Interrupt(InstallStep.NewPlaced);
        File.WriteAllText(JournalPath, "{ not json");

        var outcome = new PackageInstaller().Recover(_game);

        Assert.Equal(RecoveryKind.RolledBack, outcome.Kind);
        Assert.Equal("old core", Read("BepInEx/core/BepInEx.dll"));
        Assert.Equal(before, FolderSnapshot.Take(_game));
    }

    [Fact]
    public void Recover_BackupFolderWithoutJournalOrOldBepInEx_DeletesTemporaryFolders()
    {
        GiveOldBepInEx();
        var before = FolderSnapshot.Take(_game);
        Directory.CreateDirectory(BackupPath);

        var outcome = new PackageInstaller().Recover(_game);

        Assert.Equal(RecoveryKind.Nothing, outcome.Kind);
        Assert.Equal(before, FolderSnapshot.Take(_game));
    }

    [Fact]
    public void Recover_MissingGameFolder_Nothing()
    {
        var outcome = new PackageInstaller().Recover(_temp.File("NotThere"));

        Assert.Equal(RecoveryKind.Nothing, outcome.Kind);
    }

    [Fact]
    public void Recover_DiskFailure_FailedAndBackupKept()
    {
        GiveOldBepInEx();
        Interrupt(InstallStep.OldMoved);
        // A file where the old BepInEx must go back makes the move fail.
        File.WriteAllText(Path.Combine(_game, "BepInEx"), "in the way");

        var outcome = new PackageInstaller().Recover(_game);

        Assert.Equal(RecoveryKind.Failed, outcome.Kind);
        Assert.True(Exists(Path.Combine(PackageInstaller.BackupFolderName, "BepInEx", "core", "BepInEx.dll")));
        Assert.True(File.Exists(JournalPath));
    }

    [Fact]
    public void Install_WithLeftoverBackup_FailsAndTouchesNothing()
    {
        GiveOldBepInEx();
        Interrupt(InstallStep.OldMoved);
        var interrupted = FolderSnapshot.Take(_game, PackageStager.StagingFolderName);
        var staged = StageNewPackage();

        var error = new PackageInstaller().Install(staged, _game, Package);

        Assert.Equal(InstallError.Failed, error);
        Assert.Equal(interrupted, FolderSnapshot.Take(_game, PackageStager.StagingFolderName));
    }

    private static void CopyFolder(string from, string to)
    {
        foreach (var dir in Directory.EnumerateDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)), overwrite: true);
    }
}
