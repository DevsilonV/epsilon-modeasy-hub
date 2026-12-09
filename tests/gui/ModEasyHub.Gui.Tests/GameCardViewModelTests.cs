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

    [Fact]
    public void IconPath_ComesFromTheItem_AndHasIconIsTrue()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));

        var vm = new GameCardViewModel(new GameItem(g, GameStatus.Found, "/icons/alpha.png"));

        Assert.Equal("/icons/alpha.png", vm.IconPath);
        Assert.True(vm.HasIcon);
    }

    [Fact]
    public void NoIconPath_HasIconIsFalse()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));

        var vm = new GameCardViewModel(new GameItem(g, GameStatus.Found));

        Assert.Null(vm.IconPath);
        Assert.False(vm.HasIcon);
    }

    [Fact]
    public void NotFoundGameWithIcon_KeepsIcon()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));

        var vm = new GameCardViewModel(new GameItem(g, GameStatus.NotFound, "/icons/alpha.png"));

        Assert.True(vm.IsNotFound);
        Assert.True(vm.HasIcon);
    }
}
