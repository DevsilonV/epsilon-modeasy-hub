using ModEasyHub.Core.Games;
using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Mods;

public sealed class PackageInstallerTests : IDisposable
{
    private static readonly InstalledPackage Package = new(42, "v12", "sha256:abc");

    private readonly TempDir _temp = new();
    private readonly string _game;
    private readonly string _zip;

    public PackageInstallerTests()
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

    /// <summary>A game that already has BepInEx 1 installed, with a player config.</summary>
    private void GiveOldBepInEx()
    {
        Write("winhttp.dll", "old loader");
        Write("BepInEx/core/BepInEx.dll", "old core");
        Write("BepInEx/plugins/Old.dll", "old plugin");
        Write("BepInEx/config/A.cfg", "player A settings");
    }

    /// <summary>
    /// Stages a package bringing winhttp.dll (replaces the game's, if any) and doorstop_config.ini
    /// (new in the game).
    /// </summary>
    private StagedPackage StageNewPackage()
    {
        new ZipBuilder()
            .Add("winhttp.dll", "new loader")
            .Add("doorstop_config.ini", "doorstop")
            .Add("BepInEx/core/BepInEx.dll", "new core")
            .Add("BepInEx/plugins/New.dll", "new plugin")
            .Add("BepInEx/config/A.cfg", "author A settings")
            .Save(_zip);
        return PackageStager.Stage(_zip, _game);
    }

    private string BackupPath => Path.Combine(_game, PackageInstaller.BackupFolderName);

    private static Action<InstallStep> ThrowBefore(InstallStep failing, Exception exception) =>
        step =>
        {
            if (step == failing)
                throw exception;
        };

    public static TheoryData<InstallStep> StepsBeforeSwapped() =>
        new() { InstallStep.RootBackedUp, InstallStep.OldMoved, InstallStep.NewPlaced, InstallStep.Swapped };

    [Fact]
    public void Install_Success_GameHasStagedContentAndNoTempFolders()
    {
        GiveOldBepInEx();
        var staged = StageNewPackage();

        var error = new PackageInstaller().Install(staged, _game, Package);

        Assert.Null(error);
        Assert.Equal("new core", Read("BepInEx/core/BepInEx.dll"));
        Assert.Equal("new plugin", Read("BepInEx/plugins/New.dll"));
        Assert.False(Exists("BepInEx/plugins/Old.dll"));
        Assert.Equal("player A settings", Read("BepInEx/config/A.cfg"));
        Assert.Equal("new loader", Read("winhttp.dll"));
        Assert.Equal("doorstop", Read("doorstop_config.ini"));
        Assert.False(Exists(PackageStager.StagingFolderName));
        Assert.False(Exists(PackageInstaller.BackupFolderName));
    }

    [Fact]
    public void Install_RootFilesReplacedAndOthersUntouched()
    {
        GiveOldBepInEx();
        var staged = StageNewPackage();

        new PackageInstaller().Install(staged, _game, Package);

        Assert.Equal("unity", Read("UnityPlayer.dll"));
        Assert.Equal("game exe", Read("Mewgenics.exe"));
        Assert.Equal("new loader", Read("winhttp.dll"));
    }

    [Fact]
    public void Install_FirstInstall_Success()
    {
        var staged = StageNewPackage();

        var error = new PackageInstaller().Install(staged, _game, Package);

        Assert.Null(error);
        Assert.Equal("new core", Read("BepInEx/core/BepInEx.dll"));
        Assert.Equal("author A settings", Read("BepInEx/config/A.cfg"));
        Assert.Equal("new loader", Read("winhttp.dll"));
        Assert.False(Exists(PackageInstaller.BackupFolderName));
    }

    [Theory]
    [MemberData(nameof(StepsBeforeSwapped))]
    public void Install_FailsBeforeStep_GameIdenticalToStart(InstallStep failing)
    {
        GiveOldBepInEx();
        var before = FolderSnapshot.Take(_game);
        var staged = StageNewPackage();

        var error = new PackageInstaller(ThrowBefore(failing, new IOException("in use")))
            .Install(staged, _game, Package);

        Assert.Equal(InstallError.FilesInUse, error);
        Assert.Equal(before, FolderSnapshot.Take(_game));
    }

    [Theory]
    [MemberData(nameof(StepsBeforeSwapped))]
    public void Install_FirstInstall_FailureLeavesNoBepInEx(InstallStep failing)
    {
        var before = FolderSnapshot.Take(_game);
        var staged = StageNewPackage();

        new PackageInstaller(ThrowBefore(failing, new IOException("in use")))
            .Install(staged, _game, Package);

        Assert.False(Exists("BepInEx"));
        Assert.False(Exists("winhttp.dll"));
        Assert.False(Exists("doorstop_config.ini"));
        Assert.Equal(before, FolderSnapshot.Take(_game));
    }

    [Fact]
    public void Install_UnauthorizedAtStart_PermissionDeniedAndUnchanged()
    {
        GiveOldBepInEx();
        var before = FolderSnapshot.Take(_game);
        var staged = StageNewPackage();

        var error = new PackageInstaller(ThrowBefore(InstallStep.Started, new UnauthorizedAccessException()))
            .Install(staged, _game, Package);

        Assert.Equal(InstallError.PermissionDenied, error);
        Assert.Equal(before, FolderSnapshot.Take(_game));
    }

    [Fact]
    public void Install_UnexpectedException_Failed()
    {
        GiveOldBepInEx();
        var before = FolderSnapshot.Take(_game);
        var staged = StageNewPackage();

        var error = new PackageInstaller(ThrowBefore(InstallStep.NewPlaced, new InvalidOperationException()))
            .Install(staged, _game, Package);

        Assert.Equal(InstallError.Failed, error);
        Assert.Equal(before, FolderSnapshot.Take(_game));
    }

    [Fact]
    public void Install_JournalRecordsLastCompletedStepBeforeEachStep()
    {
        GiveOldBepInEx();
        var staged = StageNewPackage();
        var seen = new List<(InstallStep Next, InstallStep? Journal)>();
        var journalPath = Path.Combine(BackupPath, PackageInstaller.JournalFileName);

        new PackageInstaller(step => seen.Add((step, InstallJournal.TryLoad(journalPath)?.Step)))
            .Install(staged, _game, Package);

        Assert.Equal(new (InstallStep, InstallStep?)[]
        {
            (InstallStep.Started, null),
            (InstallStep.RootBackedUp, InstallStep.Started),
            (InstallStep.OldMoved, InstallStep.RootBackedUp),
            (InstallStep.NewPlaced, InstallStep.OldMoved),
            (InstallStep.Swapped, InstallStep.NewPlaced)
        }, seen);
    }

    [Fact]
    public void Install_JournalHasPackageAndRootFileLists()
    {
        GiveOldBepInEx();
        var staged = StageNewPackage();
        InstallJournal? journal = null;

        new PackageInstaller(step =>
            {
                if (step == InstallStep.Swapped)
                    journal = InstallJournal.TryLoad(Path.Combine(BackupPath, PackageInstaller.JournalFileName));
            })
            .Install(staged, _game, Package);

        Assert.NotNull(journal);
        Assert.Equal(Package, journal.Package);
        Assert.Equal(new[] { "winhttp.dll" }, journal.RootFilesReplaced);
        Assert.Equal(new[] { "doorstop_config.ini" }, journal.RootFilesCreated);
        Assert.True(journal.HadBepInEx);
    }

    [Fact]
    public void Install_OldBepInExKeptInBackupUntilSwapped()
    {
        GiveOldBepInEx();
        var staged = StageNewPackage();
        string? backedUpPlugin = null;

        new PackageInstaller(step =>
            {
                if (step == InstallStep.Swapped)
                    backedUpPlugin = File.ReadAllText(Path.Combine(BackupPath, "BepInEx/plugins/Old.dll"));
            })
            .Install(staged, _game, Package);

        Assert.Equal("old plugin", backedUpPlugin);
    }

    [Fact]
    public void TryLoad_MissingOrCorruptJournal_Null()
    {
        var path = _temp.File("journal.json");
        Assert.Null(InstallJournal.TryLoad(path));

        File.WriteAllText(path, "{ not json");
        Assert.Null(InstallJournal.TryLoad(path));
    }

    [Fact]
    public void Install_FailsMidRootCopy_GameIdenticalToStart()
    {
        GiveOldBepInEx();
        var before = FolderSnapshot.Take(_game);
        var staged = StageNewPackage();
        // winhttp.dll is copied first and replaces the game's; the second root file is missing, so the copy fails.
        Assert.Equal(new[] { "winhttp.dll", "doorstop_config.ini" }, staged.RootFiles);
        File.Delete(Path.Combine(staged.StagingPath, "root", "doorstop_config.ini"));

        var error = new PackageInstaller().Install(staged, _game, Package);

        Assert.Equal(InstallError.FilesInUse, error);
        Assert.Equal(before, FolderSnapshot.Take(_game));
    }

    [Fact]
    public void Install_FirstInstall_FailsMidRootCopy_CreatedRootFilesDeleted()
    {
        var before = FolderSnapshot.Take(_game);
        var staged = StageNewPackage();
        // winhttp.dll is new in the game and copied first; the second root file is missing, so the copy fails.
        File.Delete(Path.Combine(staged.StagingPath, "root", "doorstop_config.ini"));

        new PackageInstaller().Install(staged, _game, Package);

        Assert.False(Exists("winhttp.dll"));
        Assert.Equal(before, FolderSnapshot.Take(_game));
    }
}
