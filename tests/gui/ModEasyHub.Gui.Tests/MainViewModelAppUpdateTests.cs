using ModEasyHub.Core.AppUpdates;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class MainViewModelAppUpdateTests : IDisposable
{
    private static readonly AppVersion V030 = new(0, 3, 0);
    private static readonly RepoRef AppRepo = AppUpdateChecker.AppRepo;
    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");

    private readonly Game _alpha = Game.FromExePath(TestPaths.Exe("Alpha"));
    private readonly TestChecking _checking = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly InMemoryGamesStore _store;
    private readonly FakeFileSystem _fs;

    public MainViewModelAppUpdateTests()
    {
        _store = new InMemoryGamesStore(_alpha);
        _fs = new FakeFileSystem(_alpha.ExePath);
    }

    public void Dispose() => _checking.Dispose();

    private MainViewModel Create(AppVersion? currentVersion = null) =>
        _checking.CreateViewModel(new GameLibrary(_store, _fs), _dialogs, currentVersion ?? V030);

    private void Publish(RepoRef repo, string tag, params string[] zips) =>
        _checking.Source.Results[repo] = new ReleaseFetchResult(
            FetchStatus.Fetched,
            new ReleaseInfo(1, tag, zips.Select(z => new ReleaseAsset(z, 1024, "https://example.test/" + z, null)).ToList()));

    [Fact]
    public async Task Initialize_NewerVersion_ShowsNotice()
    {
        Publish(AppRepo, "v0.4.0");
        var vm = Create();

        await vm.InitializeAsync();

        Assert.True(vm.ShowUpdateNotice);
        Assert.Equal("ModEasy Hub v0.4.0 is available", vm.UpdateNoticeTitle);
        Assert.Equal("You have v0.3.0.", vm.UpdateNoticeMessage);
        Assert.Equal("Download it on GitHub", vm.UpdateNoticeLinkText);
    }

    [Fact]
    public async Task Initialize_SameVersion_NoNotice()
    {
        Publish(AppRepo, "v0.3.0");
        var vm = Create();

        await vm.InitializeAsync();

        Assert.False(vm.ShowUpdateNotice);
    }

    [Fact]
    public async Task Initialize_NetworkError_NoNoticeAndNoMessage()
    {
        _checking.Source.Results[AppRepo] = new ReleaseFetchResult(FetchStatus.NetworkError);
        var vm = Create();

        await vm.InitializeAsync();

        Assert.False(vm.ShowUpdateNotice);
        Assert.Empty(_dialogs.Messages);
    }

    [Fact]
    public async Task Initialize_Dev_DoesNotAskForTheApp()
    {
        Publish(AppRepo, "v0.4.0");
        var vm = _checking.CreateViewModel(new GameLibrary(_store, _fs), _dialogs, currentVersion: null);

        await vm.InitializeAsync();

        Assert.Equal(0, _checking.Source.CallsFor(AppRepo));
        Assert.False(vm.ShowUpdateNotice);
    }

    [Fact]
    public async Task Initialize_LoadFailed_StillShowsUpdateNotice()
    {
        _store.ThrowOnLoad = true;
        Publish(AppRepo, "v0.4.0");
        var vm = Create();

        await vm.InitializeAsync();

        Assert.True(vm.IsLoadFailed);
        Assert.True(vm.ShowUpdateNotice);
    }

    [Fact]
    public async Task Initialize_StillChecksModRepos()
    {
        _store.Repos.Add(Modpacks);
        Publish(Modpacks, "v1", "Alpha.zip");
        Publish(AppRepo, "v0.4.0");
        var vm = Create();

        await vm.InitializeAsync();

        Assert.Equal(1, _checking.Source.CallsFor(Modpacks));
        Assert.Equal(1, _checking.Source.CallsFor(AppRepo));
        Assert.Equal("Mods available", vm.Games.Single().StatusText);
        Assert.True(vm.ShowUpdateNotice);
    }

    [Fact]
    public async Task Dismiss_HidesNotice()
    {
        Publish(AppRepo, "v0.4.0");
        var vm = Create();
        await vm.InitializeAsync();

        vm.DismissUpdateNoticeCommand.Execute(null);

        Assert.False(vm.ShowUpdateNotice);
    }

    [Fact]
    public async Task OpenUpdatePage_OpensReleaseUrl()
    {
        Publish(AppRepo, "v0.4.0");
        var vm = Create();
        await vm.InitializeAsync();

        await vm.OpenUpdatePageCommand.ExecuteAsync(null);

        Assert.Equal(["https://github.com/DevsilonV/epsilon-modeasy-hub/releases/tag/v0.4.0"], _dialogs.OpenedUrls);
    }

    [Fact]
    public async Task OpenUpdatePage_BrowserFails_DoesNotThrow()
    {
        Publish(AppRepo, "v0.4.0");
        var vm = Create();
        await vm.InitializeAsync();
        _dialogs.ThrowOnOpenInBrowser = true;

        await vm.OpenUpdatePageCommand.ExecuteAsync(null);

        Assert.True(vm.ShowUpdateNotice);
    }
}
