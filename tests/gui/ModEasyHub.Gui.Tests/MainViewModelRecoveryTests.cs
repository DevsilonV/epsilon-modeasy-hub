using ModEasyHub.Core.Games;
using ModEasyHub.Core.IO;
using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Resources;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class MainViewModelRecoveryTests : IDisposable
{
    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");
    private static readonly InstalledPackage V12 = new(12, "v12", "sha256:v12");

    private readonly TempDir _temp = new();
    private readonly TestChecking _checking = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly InMemoryGamesStore _store;
    private readonly Game _alpha;
    private readonly Game _beta;
    private readonly MainViewModel _vm;

    public MainViewModelRecoveryTests()
    {
        _alpha = CreateGame("Alpha");
        _beta = CreateGame("Beta");
        _store = new InMemoryGamesStore(_alpha, _beta);
        _store.Repos.Add(Modpacks);
        _vm = _checking.CreateViewModel(new GameLibrary(_store, new PhysicalFileSystem()), _dialogs);
    }

    public void Dispose()
    {
        _checking.Dispose();
        _temp.Dispose();
    }

    private Game CreateGame(string name)
    {
        var folder = _temp.File(name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name + ".exe"), "game exe");
        return Game.FromExePath(Path.Combine(folder, name + ".exe")) with { Repo = Modpacks };
    }

    /// <summary>The game as an install interrupted at <paramref name="step"/> leaves it, with an old BepInEx moved away.</summary>
    private static void LeaveInterruptedInstall(Game game, InstallStep step)
    {
        var backup = Path.Combine(game.FolderPath, PackageInstaller.BackupFolderName);
        Directory.CreateDirectory(Path.Combine(backup, "BepInEx", "plugins"));
        File.WriteAllText(Path.Combine(backup, "BepInEx", "plugins", "Old.dll"), "old plugin");
        new InstallJournal(step, V12, [], [], HadBepInEx: true)
            .Save(Path.Combine(backup, PackageInstaller.JournalFileName));
    }

    [Fact]
    public async Task Initialize_WithInterruptedUpdate_ShowsOneMessageThenChecks()
    {
        LeaveInterruptedInstall(_alpha, InstallStep.OldMoved);
        LeaveInterruptedInstall(_beta, InstallStep.Swapped);
        _checking.Source.CheckGate = new TaskCompletionSource();

        var initializing = _vm.InitializeAsync();
        await Until(() => _checking.Source.TotalCalls == 1);

        // The message was shown before the check started.
        var (title, message) = Assert.Single(_dialogs.Messages);
        Assert.Equal(Strings.InfoTitle, title);
        Assert.Equal(
            string.Format(Strings.RecoveryRolledBackMessage, "Alpha") + Environment.NewLine +
            string.Format(Strings.RecoveryCompletedMessage, "Beta"),
            message);

        _checking.Source.CheckGate.SetResult();
        await initializing;
        Assert.Equal(V12, _store.Games.Single(g => g.Id == _beta.Id).Installed);
        Assert.Null(_store.Games.Single(g => g.Id == _alpha.Id).Installed);
        Assert.True(File.Exists(Path.Combine(_alpha.FolderPath, "BepInEx", "plugins", "Old.dll")));
    }

    [Fact]
    public async Task Initialize_RecoveryFailed_ShowsFailedMessage()
    {
        LeaveInterruptedInstall(_alpha, InstallStep.OldMoved);
        // A file where the old BepInEx must go back makes the recovery fail.
        File.WriteAllText(Path.Combine(_alpha.FolderPath, "BepInEx"), "in the way");

        await _vm.InitializeAsync();

        var (_, message) = Assert.Single(_dialogs.Messages);
        Assert.Equal(string.Format(Strings.RecoveryFailedMessage, "Alpha"), message);
    }

    [Fact]
    public async Task Initialize_NothingInterrupted_NoMessage()
    {
        await _vm.InitializeAsync();

        Assert.Empty(_dialogs.Messages);
        Assert.Equal(1, _checking.Source.TotalCalls);
    }

    private static async Task Until(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("Condition not met in 5 s.");
            await Task.Delay(10);
        }
    }
}
