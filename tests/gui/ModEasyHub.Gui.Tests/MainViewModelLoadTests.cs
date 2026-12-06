using ModEasyHub.Core.Games;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class MainViewModelLoadTests
{
    private static MainViewModel Create(InMemoryGamesStore store, FakeFileSystem fs) =>
        new(new GameLibrary(store, fs), new FakeDialogService());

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
    }
}
