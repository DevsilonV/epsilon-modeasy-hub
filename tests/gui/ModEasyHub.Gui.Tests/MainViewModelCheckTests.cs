using ModEasyHub.Core.Games;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class MainViewModelCheckTests : IDisposable
{
    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");
    private static readonly RepoRef Other = new("someone", "other-packs");

    private readonly Game _alpha = Game.FromExePath(TestPaths.Exe("Alpha"));
    private readonly Game _beta = Game.FromExePath(TestPaths.Exe("Beta"));
    private readonly TestChecking _checking = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly InMemoryGamesStore _store;
    private readonly FakeFileSystem _fs;
    private readonly MainViewModel _vm;

    public MainViewModelCheckTests()
    {
        _store = new InMemoryGamesStore(_alpha, _beta);
        _fs = new FakeFileSystem(_alpha.ExePath, _beta.ExePath);
        _vm = _checking.CreateViewModel(new GameLibrary(_store, _fs), _dialogs);
    }

    public void Dispose() => _checking.Dispose();

    private static ReleaseInfo Release(long id, string tag, params string[] zips) =>
        new(id, tag, zips.Select(z => new ReleaseAsset(z, 1024, "https://example.test/" + z, "sha256:" + z)).ToList());

    private void Publish(RepoRef repo, ReleaseInfo release) =>
        _checking.Source.Results[repo] = new ReleaseFetchResult(FetchStatus.Fetched, release, "\"etag-" + release.Id + "\"");

    private GameCardViewModel Card(string name) => _vm.Games.Single(g => g.Name == name);

    [Fact]
    public async Task Initialize_ChecksAllReposOnce_ThenCardsShowStatus()
    {
        _store.Repos.Add(Modpacks);
        Publish(Modpacks, Release(1, "v1", "Alpha.zip", "Beta.zip"));

        await _vm.InitializeAsync();

        Assert.Equal(1, _checking.Source.TotalCalls);
        Assert.False(_vm.IsChecking);
        Assert.Equal("Mods available", Card("Alpha").StatusText);
        Assert.Equal("Mods available", Card("Beta").StatusText);
        Assert.All(_store.Games, g => Assert.Equal(Modpacks, g.Repo));
    }

    [Fact]
    public async Task Initialize_ShowsEachState()
    {
        _store.Games[0] = _alpha with { Repo = Modpacks, Installed = new InstalledPackage(1, "v1", null) };
        _store.Repos.Add(Modpacks);
        Publish(Modpacks, Release(2, "v2", "Alpha.zip"));

        await _vm.InitializeAsync();

        Assert.Equal("Update available (v2)", Card("Alpha").StatusText);
        Assert.Equal("No repository with mods", Card("Beta").StatusText);
    }

    [Fact]
    public async Task Initialize_NetworkError_ShowsCheckFailed()
    {
        _store.Games[0] = _alpha with { Repo = Modpacks };
        _store.Repos.Add(Modpacks);
        _checking.Source.Results[Modpacks] = new ReleaseFetchResult(FetchStatus.NetworkError);

        await _vm.InitializeAsync();

        Assert.Equal("Couldn't check for updates", Card("Alpha").StatusText);
        Assert.True(Card("Alpha").IsStatusWarning);
    }

    [Fact]
    public async Task Initialize_WhileChecking_CardsShowChecking()
    {
        _store.Repos.Add(Modpacks);
        Publish(Modpacks, Release(1, "v1", "Alpha.zip"));
        var gate = new TaskCompletionSource();
        _checking.Source.CheckGate = gate;

        var init = _vm.InitializeAsync();

        Assert.True(_vm.IsChecking);
        Assert.All(_vm.Games, c => Assert.Equal("Checking…", c.StatusText));
        Assert.True(_vm.AddGameCommand.CanExecute(null));

        gate.SetResult();
        await init;

        Assert.False(_vm.IsChecking);
        Assert.Equal("Mods available", Card("Alpha").StatusText);
    }

    [Fact]
    public async Task Initialize_LoadFailed_DoesNotCheck()
    {
        _store.Repos.Add(Modpacks);
        _store.ThrowOnLoad = true;

        await _vm.InitializeAsync();

        Assert.Equal(0, _checking.Source.TotalCalls);
        Assert.False(_vm.IsChecking);
    }

    [Fact]
    public async Task Initialize_SavesRepoCache()
    {
        _store.Repos.Add(Modpacks);
        Publish(Modpacks, Release(1, "v1", "Alpha.zip"));

        await _vm.InitializeAsync();

        Assert.Equal("v1", new JsonRepoCacheStore(_checking.CacheFile).Load().Get(Modpacks)!.Release.Tag);
    }

    [Fact]
    public async Task Reload_ChecksAgain()
    {
        _store.Repos.Add(Modpacks);
        Publish(Modpacks, Release(1, "v1", "Alpha.zip"));
        await _vm.InitializeAsync();

        await _vm.ReloadCommand.ExecuteAsync(null);

        Assert.Equal(2, _checking.Source.CallsFor(Modpacks));
    }

    [Fact]
    public async Task AddGame_WithRegistryAlreadyHavingPackage_AutoAssignsWithoutNetwork()
    {
        _store.Games.Clear();
        _store.Repos.Add(Modpacks);
        Publish(Modpacks, Release(1, "v1", "Alpha.zip"));
        await _vm.InitializeAsync();
        var callsBefore = _checking.Source.TotalCalls;
        _dialogs.PathToPick = _alpha.ExePath;

        await _vm.AddGameCommand.ExecuteAsync(null);

        Assert.Equal(callsBefore, _checking.Source.TotalCalls);
        Assert.Equal("Mods available", Card("Alpha").StatusText);
        Assert.Equal(Modpacks, Assert.Single(_store.Games).Repo);
    }

    [Fact]
    public async Task RepoAdded_ChecksOnlyThatRepo()
    {
        _store.Repos.Add(Other);
        Publish(Modpacks, Release(1, "v1", "Alpha.zip"));
        await _vm.InitializeAsync();
        _dialogs.WhileRepositoriesOpen = async repos =>
        {
            repos.NewRepoUrl = "https://github.com/DevsilonV/modpacks";
            await repos.AddRepoCommand.ExecuteAsync(null);
        };

        await _vm.ManageRepositoriesCommand.ExecuteAsync(null);

        Assert.Equal(1, _checking.Source.CallsFor(Modpacks));
        Assert.Equal(1, _checking.Source.CallsFor(Other));
        Assert.Equal("Mods available", Card("Alpha").StatusText);
    }
}
