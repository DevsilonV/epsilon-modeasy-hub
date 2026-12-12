using System.ComponentModel;
using ModEasyHub.Core.Games;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class GridLayoutTests
{
    [Theory]
    [InlineData(480, 3)]
    [InlineData(600, 4)]
    [InlineData(800, 5)]
    [InlineData(1159, 5)]
    [InlineData(1160, 6)]
    [InlineData(1520, 7)]
    [InlineData(1880, 8)]
    [InlineData(1920, 8)]
    [InlineData(2560, 8)]
    public void Columns_FiveByDefault_EightAtFullScreen(double width, int columns)
    {
        Assert.Equal(columns, GridLayout.For(width).Columns);
    }

    [Theory]
    [InlineData(600, 1.0)]
    [InlineData(800, 1.0)]
    [InlineData(1360, 1.2)]
    [InlineData(1920, 1.4)]
    [InlineData(2560, 1.4)]
    public void UiScale_NeverBelowDefault_GrowsWithWindow(double width, double scale)
    {
        Assert.Equal(scale, GridLayout.For(width).UiScale, precision: 6);
    }

    [Fact]
    public void CardScale_AboutOneByDefault()
    {
        Assert.InRange(GridLayout.For(800).CardScale, 0.99, 1.02);
    }

    [Fact]
    public void CardScale_CountsTheInsetInsideTheScrollArea()
    {
        // 800 − 2·24 de margen − 2·2 de holgura = 748; 5 columnas y 4 separaciones de 12 → 140 por tarjeta.
        Assert.Equal(1.0, GridLayout.For(800).CardScale, precision: 9);
    }

    [Fact]
    public void CardScale_CardsGrowAtFullScreen()
    {
        Assert.True(GridLayout.For(1920).CardScale > 1.4);
    }

    [Theory]
    [InlineData(300)]
    [InlineData(480)]
    [InlineData(1159)]
    public void CardScale_NeverBelowMinimum(double width)
    {
        Assert.True(GridLayout.For(width).CardScale >= 0.9);
    }

    [Fact]
    public void MainViewModel_StartsWithDefaultLayout_AndUpdatesOnResize()
    {
        using var checking = new TestChecking();
        var vm = checking.CreateViewModel(new GameLibrary(new InMemoryGamesStore(), new FakeFileSystem()), new FakeDialogService());
        Assert.Equal(5, vm.GridColumns);
        Assert.Equal(1.0, vm.UiScale);
        var changed = new List<string?>();
        ((INotifyPropertyChanged)vm).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.UpdateLayout(1920);

        Assert.Equal(8, vm.GridColumns);
        Assert.Equal(1.4, vm.UiScale, precision: 6);
        Assert.Equal(GridLayout.For(1920).CardScale, vm.CardScale);
        Assert.Contains(nameof(MainViewModel.GridColumns), changed);
        Assert.Contains(nameof(MainViewModel.UiScale), changed);
        Assert.Contains(nameof(MainViewModel.CardScale), changed);
    }
}
