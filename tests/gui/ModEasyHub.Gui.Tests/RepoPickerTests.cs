using ModEasyHub.Core.Games;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Resources;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class RepoPickerTests : IDisposable
{
    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");
    private static readonly RepoRef Other = new("someone", "other-packs");
    private static readonly RepoRef Third = new("third", "packs");

    private readonly Game _alpha = Game.FromExePath(TestPaths.Exe("Alpha"));
    private readonly TestChecking _checking = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly InMemoryGamesStore _store;
    private readonly MainViewModel _vm;

    public RepoPickerTests()
    {
        _store = new InMemoryGamesStore(_alpha);
        _store.Repos.AddRange([Modpacks, Other, Third]);
        _vm = _checking.CreateViewModel(new GameLibrary(_store, new FakeFileSystem(_alpha.ExePath)), _dialogs);
    }

    public void Dispose() => _checking.Dispose();

    private void Publish(RepoRef repo, params string[] zips) =>
        _checking.Source.Results[repo] = new ReleaseFetchResult(
            FetchStatus.Fetched,
            new ReleaseInfo(1, "v1", zips.Select(z => new ReleaseAsset(z, 1, "https://example.test/" + z, null)).ToList()),
            "\"etag\"");

    private GameCardViewModel Alpha => Assert.Single(_vm.Games);

    [Fact]
    public async Task ChangeRepo_ShowsOnlyCandidates()
    {
        Publish(Modpacks, "Alpha.zip");
        Publish(Other, "Beta.zip");
        Publish(Third, "Alpha.zip");
        await _vm.InitializeAsync();

        await _vm.ChangeRepoCommand.ExecuteAsync(Alpha);

        var (gameName, options, current) = Assert.Single(_dialogs.RepoPicks);
        Assert.Equal("Alpha", gameName);
        Assert.Equal([Modpacks, Third], options);
        Assert.Null(current);
    }

    [Fact]
    public async Task ChangeRepo_Pick_SetsRepoAndRefreshes()
    {
        Publish(Modpacks, "Alpha.zip");
        Publish(Third, "Alpha.zip");
        await _vm.InitializeAsync();
        Assert.Equal(Strings.StatusChooseRepo, Alpha.StatusText);
        _dialogs.RepoToPick = Third;

        await _vm.ChangeRepoCommand.ExecuteAsync(Alpha);

        Assert.Equal(Third, Assert.Single(_store.Games).Repo);
        Assert.Equal(Third, Alpha.Repo);
        Assert.Equal("Mods available", Alpha.StatusText);
    }

    [Fact]
    public async Task ChangeRepo_PassesCurrentRepo()
    {
        _store.Games[0] = _alpha with { Repo = Modpacks };
        Publish(Modpacks, "Alpha.zip");
        Publish(Third, "Alpha.zip");
        await _vm.InitializeAsync();

        await _vm.ChangeRepoCommand.ExecuteAsync(Alpha);

        Assert.Equal(Modpacks, Assert.Single(_dialogs.RepoPicks).Current);
    }

    [Fact]
    public async Task ChangeRepo_Cancel_KeepsRepo()
    {
        _store.Games[0] = _alpha with { Repo = Modpacks };
        Publish(Modpacks, "Alpha.zip");
        Publish(Third, "Alpha.zip");
        await _vm.InitializeAsync();
        var savesBefore = _store.SaveCalls;
        _dialogs.RepoToPick = null;

        await _vm.ChangeRepoCommand.ExecuteAsync(Alpha);

        Assert.Equal(Modpacks, Assert.Single(_store.Games).Repo);
        Assert.Equal(savesBefore, _store.SaveCalls);
    }

    [Fact]
    public async Task ChangeRepo_NoCandidates_IsDisabled()
    {
        Publish(Modpacks, "Beta.zip");
        await _vm.InitializeAsync();

        Assert.False(_vm.ChangeRepoCommand.CanExecute(Alpha));
    }

    [Fact]
    public async Task ChangeRepo_WithCandidate_IsEnabled()
    {
        Publish(Modpacks, "Alpha.zip");
        await _vm.InitializeAsync();

        Assert.True(_vm.ChangeRepoCommand.CanExecute(Alpha));
    }

    [Fact]
    public async Task ChangeRepo_NoCandidates_IfRunAnyway_ShowsMessageWithoutPicker()
    {
        // Red de seguridad: la opción sale desactivada, pero si se ejecutara igualmente (la lista cambia justo
        // al pulsar), avisa en vez de abrir un selector vacío.
        Publish(Modpacks, "Beta.zip");
        await _vm.InitializeAsync();

        await _vm.ChangeRepoCommand.ExecuteAsync(Alpha);

        Assert.Empty(_dialogs.RepoPicks);
        var (_, message) = Assert.Single(_dialogs.Messages);
        Assert.Equal("No repository in your list has a package for this game.", message);
    }

    [Fact]
    public async Task ChangeRepo_WhileLoadFailed_CannotExecute()
    {
        _store.ThrowOnLoad = true;
        await _vm.InitializeAsync();

        Assert.False(_vm.ChangeRepoCommand.CanExecute(null));
    }

    [Fact]
    public void PickerViewModel_TitleOptionsAndInitialSelection()
    {
        var picker = new RepoPickerViewModel("Alpha", [Modpacks, Third], Third);

        Assert.Equal("Choose a repository for Alpha", picker.Title);
        Assert.Equal([Modpacks, Third], picker.Options);
        Assert.Equal(Third, picker.Selected);
    }

    [Fact]
    public void PickerViewModel_NoCurrent_SelectsNothing()
    {
        var picker = new RepoPickerViewModel("Alpha", [Modpacks, Third], null);

        Assert.Null(picker.Selected);
        Assert.False(picker.CanConfirm);
        picker.Selected = Modpacks;
        Assert.True(picker.CanConfirm);
    }

    [Fact]
    public async Task Card_CarriesMenuCommands()
    {
        await _vm.InitializeAsync();

        Assert.Same(_vm.ChangeRepoCommand, Alpha.ChangeRepoCommand);
        Assert.Same(_vm.RemoveGameCommand, Alpha.RemoveCommand);
    }

    [Fact]
    public async Task ChangeRepo_NoReposInList_CannotExecute()
    {
        _store.Repos.Clear();
        await _vm.InitializeAsync();

        Assert.False(_vm.ChangeRepoCommand.CanExecute(Alpha));
    }

    [Fact]
    public async Task ChangeRepo_AfterAddingFirstRepo_CanExecute()
    {
        _store.Repos.Clear();
        Publish(Modpacks, "Alpha.zip");
        await _vm.InitializeAsync();
        var raised = false;
        _vm.ChangeRepoCommand.CanExecuteChanged += (_, _) => raised = true;
        _dialogs.WhileRepositoriesOpen = async repos =>
        {
            repos.NewRepoUrl = "https://github.com/DevsilonV/modpacks";
            await repos.AddRepoCommand.ExecuteAsync(null);
        };

        await _vm.ManageRepositoriesCommand.ExecuteAsync(null);

        Assert.True(raised);
        Assert.True(_vm.ChangeRepoCommand.CanExecute(Alpha));
    }

    [Fact]
    public async Task ChangeRepo_AfterRemovingLastRepo_CannotExecute()
    {
        _store.Repos.Clear();
        _store.Repos.Add(Modpacks);
        Publish(Modpacks, "Alpha.zip");
        await _vm.InitializeAsync();
        Assert.True(_vm.ChangeRepoCommand.CanExecute(Alpha));
        _dialogs.ConfirmResult = true;
        _dialogs.WhileRepositoriesOpen = repos => repos.RemoveRepoCommand.ExecuteAsync(Modpacks);

        await _vm.ManageRepositoriesCommand.ExecuteAsync(null);

        Assert.False(_vm.ChangeRepoCommand.CanExecute(Alpha));
    }
}
