using ModEasyHub.Core.Games;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Resources;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class RepositoriesViewModelTests
{
    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");

    private readonly InMemoryGamesStore _store = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly GameLibrary _library;

    public RepositoriesViewModelTests()
    {
        _library = new GameLibrary(_store, new FakeFileSystem());
        _library.Load();
    }

    private RepositoriesViewModel CreateVm() => new(_library, _dialogs);

    [Fact]
    public void Repos_StartWithLibraryRepos()
    {
        _library.AddRepo("https://github.com/DevsilonV/modpacks");

        var vm = CreateVm();

        Assert.Equal([Modpacks], vm.Repos);
        Assert.False(vm.IsEmpty);
    }

    [Fact]
    public async Task AddRepo_Valid_AddsToListClearsFieldAndRaisesRepoAdded()
    {
        var vm = CreateVm();
        RepoRef? raised = null;
        vm.RepoAdded += r => raised = r;
        vm.NewRepoUrl = "https://github.com/DevsilonV/modpacks/releases";

        await vm.AddRepoCommand.ExecuteAsync(null);

        Assert.Equal([Modpacks], vm.Repos);
        Assert.Equal(string.Empty, vm.NewRepoUrl);
        Assert.Equal(Modpacks, raised);
        Assert.Empty(_dialogs.Messages);
        Assert.Equal([Modpacks], _store.Repos);
        Assert.False(vm.IsEmpty);
    }

    [Fact]
    public async Task AddRepo_Invalid_ShowsErrorAndKeepsText()
    {
        var vm = CreateVm();
        var raised = false;
        vm.RepoAdded += _ => raised = true;
        vm.NewRepoUrl = "github.com/oops";

        await vm.AddRepoCommand.ExecuteAsync(null);

        var (_, message) = Assert.Single(_dialogs.Messages);
        Assert.Equal(Strings.ErrorInvalidRepoUrl, message);
        Assert.Equal("github.com/oops", vm.NewRepoUrl);
        Assert.Empty(vm.Repos);
        Assert.False(raised);
    }

    [Fact]
    public async Task AddRepo_Duplicate_ShowsAlreadyAdded()
    {
        _library.AddRepo("https://github.com/DevsilonV/modpacks");
        var vm = CreateVm();
        vm.NewRepoUrl = "https://github.com/devsilonv/MODPACKS";

        await vm.AddRepoCommand.ExecuteAsync(null);

        var (_, message) = Assert.Single(_dialogs.Messages);
        Assert.Equal(Strings.ErrorRepoAlreadyAdded, message);
        Assert.Single(vm.Repos);
    }

    [Fact]
    public async Task AddRepo_SaveFails_ShowsMessageButListsRepo()
    {
        var vm = CreateVm();
        _store.ThrowOnSave = true;
        vm.NewRepoUrl = "https://github.com/DevsilonV/modpacks";

        await vm.AddRepoCommand.ExecuteAsync(null);

        var (_, message) = Assert.Single(_dialogs.Messages);
        Assert.Equal(Strings.ErrorSaveFailed, message);
        Assert.Equal([Modpacks], vm.Repos);
    }

    [Fact]
    public async Task RemoveRepo_Confirmed_RemovesFromList()
    {
        _library.AddRepo("https://github.com/DevsilonV/modpacks");
        _dialogs.ConfirmResult = true;
        var vm = CreateVm();

        await vm.RemoveRepoCommand.ExecuteAsync(Modpacks);

        Assert.Empty(vm.Repos);
        Assert.True(vm.IsEmpty);
        Assert.Empty(_store.Repos);
        Assert.Equal("Remove DevsilonV/modpacks from the list? Installed mods are not touched.", _dialogs.LastConfirmMessage);
    }

    [Fact]
    public async Task RemoveRepo_Cancelled_KeepsIt()
    {
        _library.AddRepo("https://github.com/DevsilonV/modpacks");
        _dialogs.ConfirmResult = false;
        var vm = CreateVm();
        var savesBefore = _store.SaveCalls;

        await vm.RemoveRepoCommand.ExecuteAsync(Modpacks);

        Assert.Equal([Modpacks], vm.Repos);
        Assert.Equal(savesBefore, _store.SaveCalls);
    }

    [Fact]
    public async Task RemoveRepo_UsedByGames_MessageListsGameNames()
    {
        var alpha = Game.FromExePath(TestPaths.Exe("Alpha")) with { Repo = Modpacks };
        var beta = Game.FromExePath(TestPaths.Exe("Beta")) with { Repo = Modpacks };
        var gamma = Game.FromExePath(TestPaths.Exe("Gamma"));
        _store.Games.AddRange([alpha, beta, gamma]);
        _store.Repos.Add(Modpacks);
        _library.Load();
        var vm = CreateVm();

        await vm.RemoveRepoCommand.ExecuteAsync(Modpacks);

        Assert.Equal(
            "Remove DevsilonV/modpacks?\n" +
            "These games will be left without a repository (their installed mods are not touched):\n" +
            "• Alpha\n" +
            "• Beta",
            _dialogs.LastConfirmMessage);
    }
}
