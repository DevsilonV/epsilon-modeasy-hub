using ModEasyHub.Core.Games;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class MainViewModelLoadTests : IDisposable
{
    private readonly TestChecking _checking = new();

    public void Dispose() => _checking.Dispose();

    private MainViewModel Create(InMemoryGamesStore store, FakeFileSystem fs, FakeDialogService? dialogs = null) =>
        _checking.CreateViewModel(new GameLibrary(store, fs), dialogs ?? new FakeDialogService());

    [Fact]
    public async Task Initialize_NoGames_IsEmptyTrue()
    {
        var vm = Create(new InMemoryGamesStore(), new FakeFileSystem());

        await vm.InitializeAsync();

        Assert.True(vm.IsEmpty);
    }

    [Fact]
    public async Task Initialize_WithStoredGames_IsEmptyFalse()
    {
        var alpha = Game.FromExePath(TestPaths.Exe("Alpha"));
        var beta = Game.FromExePath(TestPaths.Exe("Beta"));
        var vm = Create(new InMemoryGamesStore(alpha, beta), new FakeFileSystem(alpha.ExePath, beta.ExePath));

        await vm.InitializeAsync();

        Assert.False(vm.IsEmpty);
    }

    [Fact]
    public async Task Initialize_WithStoredGames_ShowsOneCardPerGame()
    {
        var alpha = Game.FromExePath(TestPaths.Exe("Alpha"));
        var beta = Game.FromExePath(TestPaths.Exe("Beta"));
        var vm = Create(new InMemoryGamesStore(alpha, beta), new FakeFileSystem(alpha.ExePath, beta.ExePath));

        await vm.InitializeAsync();

        Assert.Equal(new[] { "Alpha", "Beta" }, vm.Games.Select(g => g.Name));
    }

    [Fact]
    public async Task Initialize_MissingExe_ShowsNotFoundCard()
    {
        var alpha = Game.FromExePath(TestPaths.Exe("Alpha"));
        var vm = Create(new InMemoryGamesStore(alpha), new FakeFileSystem());

        await vm.InitializeAsync();

        Assert.True(Assert.Single(vm.Games).IsNotFound);
    }

    [Fact]
    public void Texts_AreEnglishFromStrings()
    {
        var vm = Create(new InMemoryGamesStore(), new FakeFileSystem());

        Assert.Equal("My games", vm.Title);
        Assert.Equal("+ Add game", vm.AddGameText);
        Assert.Equal("No games added yet.", vm.EmptyStateText);
        Assert.Equal("Reload", vm.ReloadText);
        Assert.Equal("The games list could not be loaded. Your saved games have not been changed.", vm.LoadFailedText);
    }

    [Fact]
    public async Task Initialize_LoadFails_IsLoadFailedTrue_NotEmpty_NoCards()
    {
        var store = new InMemoryGamesStore { ThrowOnLoad = true };
        var vm = Create(store, new FakeFileSystem());

        await vm.InitializeAsync();

        Assert.True(vm.IsLoadFailed);
        Assert.False(vm.IsEmpty);
        Assert.Empty(vm.Games);
        Assert.Equal(0, store.SaveCalls);
    }

    [Fact]
    public async Task Reload_AfterFailure_ShowsGames_AndClearsFailedState()
    {
        var alpha = Game.FromExePath(TestPaths.Exe("Alpha"));
        var store = new InMemoryGamesStore(alpha) { ThrowOnLoad = true };
        var vm = Create(store, new FakeFileSystem(alpha.ExePath));
        await vm.InitializeAsync();

        store.ThrowOnLoad = false;
        await vm.ReloadCommand.ExecuteAsync(null);

        Assert.False(vm.IsLoadFailed);
        Assert.Single(vm.Games);
    }

    [Fact]
    public async Task Reload_StillFailing_KeepsFailedState()
    {
        var store = new InMemoryGamesStore { ThrowOnLoad = true };
        var vm = Create(store, new FakeFileSystem());
        await vm.InitializeAsync();

        await vm.ReloadCommand.ExecuteAsync(null);

        Assert.True(vm.IsLoadFailed);
        Assert.Empty(vm.Games);
    }

    [Fact]
    public async Task AddGame_WhileLoadFailed_CannotExecute()
    {
        var vm = Create(new InMemoryGamesStore { ThrowOnLoad = true }, new FakeFileSystem());

        await vm.InitializeAsync();

        Assert.False(vm.AddGameCommand.CanExecute(null));
    }

    [Fact]
    public async Task Initialize_RecoveredFromCorruption_ShowsNoticeOnce_AndEmptyList()
    {
        var dialogs = new FakeDialogService();
        var vm = Create(new InMemoryGamesStore { RecoveredFromCorruption = true }, new FakeFileSystem(), dialogs);

        await vm.InitializeAsync();

        var (title, msg) = Assert.Single(dialogs.Messages);
        Assert.Equal("Notice", title);
        Assert.Equal("The games list file could not be read. It was kept as a backup and a new empty list was started.", msg);
        Assert.True(vm.IsEmpty);
    }

    [Fact]
    public async Task Initialize_Normal_ShowsNoNotice()
    {
        var dialogs = new FakeDialogService();
        var vm = Create(new InMemoryGamesStore(), new FakeFileSystem(), dialogs);

        await vm.InitializeAsync();

        Assert.Empty(dialogs.Messages);
    }

    [Fact]
    public async Task Initialize_LoadFailed_ShowsNoCorruptNotice()
    {
        var dialogs = new FakeDialogService();
        var vm = Create(new InMemoryGamesStore { ThrowOnLoad = true }, new FakeFileSystem(), dialogs);

        await vm.InitializeAsync();

        Assert.Empty(dialogs.Messages);
    }

    [Fact]
    public async Task Reload_FindsCorruptFile_ShowsNotice()
    {
        var dialogs = new FakeDialogService();
        var store = new InMemoryGamesStore { ThrowOnLoad = true };
        var vm = Create(store, new FakeFileSystem(), dialogs);
        await vm.InitializeAsync();

        store.ThrowOnLoad = false;
        store.RecoveredFromCorruption = true;
        await vm.ReloadCommand.ExecuteAsync(null);

        Assert.Single(dialogs.Messages);
    }
}
