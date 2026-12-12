using ModEasyHub.Core.Games;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class MainViewModelRepositoriesTests : IDisposable
{
    private readonly TestChecking _checking = new();
    private readonly InMemoryGamesStore _store = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly MainViewModel _vm;

    public MainViewModelRepositoriesTests()
    {
        _vm = _checking.CreateViewModel(new GameLibrary(_store, new FakeFileSystem()), _dialogs);
    }

    public void Dispose() => _checking.Dispose();

    [Fact]
    public async Task ManageRepositories_OpensWindowWithLibraryRepos()
    {
        await _vm.InitializeAsync();

        await _vm.ManageRepositoriesCommand.ExecuteAsync(null);

        Assert.Single(_dialogs.RepositoriesShown);
    }

    [Fact]
    public async Task ManageRepositories_WhileLoadFailed_CannotExecute()
    {
        _store.ThrowOnLoad = true;
        await _vm.InitializeAsync();

        Assert.True(_vm.IsLoadFailed);
        Assert.False(_vm.ManageRepositoriesCommand.CanExecute(null));
    }

    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");
    private static readonly RepoRef Other = new("someone", "other-packs");

    private void Publish(RepoRef repo, params string[] zips) =>
        _checking.Source.Results[repo] = new ReleaseFetchResult(
            FetchStatus.Fetched,
            new ReleaseInfo(1, "v1", zips.Select(z => new ReleaseAsset(z, 1, "https://example.test/" + z, null)).ToList()),
            "\"etag\"");

    [Fact]
    public async Task RemoveRepo_ThenClose_ReassignsWhenSingleCandidateLeft()
    {
        var alpha = Game.FromExePath(TestPaths.Exe("Alpha")) with { Repo = Modpacks };
        _store.Games.Add(alpha);
        _store.Repos.AddRange([Modpacks, Other]);
        Publish(Modpacks, "Alpha.zip");
        Publish(Other, "Alpha.zip");
        await _vm.InitializeAsync();
        _dialogs.ConfirmResult = true;
        _dialogs.WhileRepositoriesOpen = repos => repos.RemoveRepoCommand.ExecuteAsync(Modpacks);

        await _vm.ManageRepositoriesCommand.ExecuteAsync(null);

        Assert.Equal(Other, Assert.Single(_store.Games).Repo);
        Assert.Equal(Other, Assert.Single(_vm.Games).Repo);
    }

    [Fact]
    public async Task CheckForUpdates_ChecksAllRepos()
    {
        _store.Repos.AddRange([Modpacks, Other]);
        await _vm.InitializeAsync();

        await _vm.CheckForUpdatesCommand.ExecuteAsync(null);

        Assert.Equal(2, _checking.Source.CallsFor(Modpacks));
        Assert.Equal(2, _checking.Source.CallsFor(Other));
    }

    [Fact]
    public async Task CheckForUpdates_WhileChecking_CannotExecute()
    {
        _store.Repos.Add(Modpacks);
        var gate = new TaskCompletionSource();
        _checking.Source.CheckGate = gate;

        var init = _vm.InitializeAsync();

        Assert.False(_vm.CheckForUpdatesCommand.CanExecute(null));
        gate.SetResult();
        await init;
        Assert.True(_vm.CheckForUpdatesCommand.CanExecute(null));
    }

    [Fact]
    public async Task CheckForUpdates_WhileLoadFailed_CannotExecute()
    {
        _store.ThrowOnLoad = true;
        await _vm.InitializeAsync();

        Assert.False(_vm.CheckForUpdatesCommand.CanExecute(null));
    }
}
