using ModEasyHub.Core.Games;
using ModEasyHub.Core.Mods;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class GameCardViewModelTests
{
    private static GameCardViewModel Card(GameItem item) =>
        new(item, new ModStatusInfo(ModState.NoRepoWithPackage, null, null), isChecking: false);

    [Fact]
    public void ExposesGameData()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));

        var vm = Card(new GameItem(g, GameStatus.Found));

        Assert.Equal(g.Id, vm.Id);
        Assert.Equal("Alpha", vm.Name);
        Assert.Equal(g.ExePath, vm.ExePath);
    }

    [Fact]
    public void RemoveText_ComesFromStrings()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));

        var vm = Card(new GameItem(g, GameStatus.Found));

        Assert.Equal("Remove", vm.RemoveText);
    }

    [Fact]
    public void NotFoundStatus_SetsIsNotFound()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));

        Assert.True(Card(new GameItem(g, GameStatus.NotFound)).IsNotFound);
        Assert.False(Card(new GameItem(g, GameStatus.Found)).IsNotFound);
    }

    [Fact]
    public void NotFoundText_ComesFromStrings()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));

        var vm = Card(new GameItem(g, GameStatus.NotFound));

        Assert.Equal("Not found", vm.NotFoundText);
    }

    [Fact]
    public void IconPath_ComesFromTheItem_AndHasIconIsTrue()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));

        var vm = Card(new GameItem(g, GameStatus.Found, "/icons/alpha.png"));

        Assert.Equal("/icons/alpha.png", vm.IconPath);
        Assert.True(vm.HasIcon);
    }

    [Fact]
    public void NoIconPath_HasIconIsFalse()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));

        var vm = Card(new GameItem(g, GameStatus.Found));

        Assert.Null(vm.IconPath);
        Assert.False(vm.HasIcon);
    }

    [Fact]
    public void NotFoundGameWithIcon_KeepsIcon()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));

        var vm = Card(new GameItem(g, GameStatus.NotFound, "/icons/alpha.png"));

        Assert.True(vm.IsNotFound);
        Assert.True(vm.HasIcon);
    }
}
