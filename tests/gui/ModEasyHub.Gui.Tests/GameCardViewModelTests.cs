using ModEasyHub.Core.Games;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class GameCardViewModelTests
{
    [Fact]
    public void ExposesGameData()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));

        var vm = new GameCardViewModel(new GameItem(g, GameStatus.Found));

        Assert.Equal(g.Id, vm.Id);
        Assert.Equal("Alpha", vm.Name);
        Assert.Equal(g.ExePath, vm.ExePath);
    }

    [Fact]
    public void RemoveText_ComesFromStrings()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));

        var vm = new GameCardViewModel(new GameItem(g, GameStatus.Found));

        Assert.Equal("Remove", vm.RemoveText);
    }

    [Fact]
    public void NotFoundStatus_SetsIsNotFound()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));

        Assert.True(new GameCardViewModel(new GameItem(g, GameStatus.NotFound)).IsNotFound);
        Assert.False(new GameCardViewModel(new GameItem(g, GameStatus.Found)).IsNotFound);
    }

    [Fact]
    public void NotFoundText_ComesFromStrings()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));

        var vm = new GameCardViewModel(new GameItem(g, GameStatus.NotFound));

        Assert.Equal("Not found", vm.NotFoundText);
    }
}
