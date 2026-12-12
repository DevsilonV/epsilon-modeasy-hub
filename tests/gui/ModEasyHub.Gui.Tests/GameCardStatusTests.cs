using ModEasyHub.Core.Games;
using ModEasyHub.Core.Mods;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class GameCardStatusTests
{
    private static GameItem Item(GameStatus status = GameStatus.Found) =>
        new(Game.FromExePath(TestPaths.Exe("Alpha")), status);

    private static ModStatusInfo Status(ModState state) => new(state, "v1", "v2");

    [Fact]
    public void ModStatusTexts_EveryStateHasNonEmptyText()
    {
        foreach (var state in Enum.GetValues<ModState>().Where(s => s != ModState.ExeNotFound))
            Assert.False(string.IsNullOrWhiteSpace(ModStatusTexts.For(Status(state))), state.ToString());
    }

    [Fact]
    public void ModStatusTexts_ExeNotFound_IsEmpty()
    {
        Assert.Equal(string.Empty, ModStatusTexts.For(Status(ModState.ExeNotFound)));
    }

    [Fact]
    public void UpToDate_IncludesInstalledTag()
    {
        Assert.Equal("Up to date (v12)", ModStatusTexts.For(new ModStatusInfo(ModState.UpToDate, "v12", "v12")));
    }

    [Fact]
    public void UpdateAvailable_IncludesLatestTag()
    {
        Assert.Equal("Update available (v13)", ModStatusTexts.For(new ModStatusInfo(ModState.UpdateAvailable, "v12", "v13")));
    }

    [Fact]
    public void Card_ShowsStatusText()
    {
        var card = new GameCardViewModel(Item(), Status(ModState.NotInstalled), isChecking: false);

        Assert.Equal("Mods available", card.StatusText);
        Assert.False(card.IsStatusWarning);
    }

    [Fact]
    public void Card_WhileChecking_ShowsChecking()
    {
        var card = new GameCardViewModel(Item(), Status(ModState.UpToDate), isChecking: true);

        Assert.Equal("Checking…", card.StatusText);
    }

    [Fact]
    public void Card_ExeNotFound_HasNoStatusText_EvenWhileChecking()
    {
        var card = new GameCardViewModel(Item(GameStatus.NotFound), Status(ModState.ExeNotFound), isChecking: true);

        Assert.Equal(string.Empty, card.StatusText);
        Assert.True(card.IsNotFound);
    }

    [Theory]
    [InlineData(ModState.CheckFailed, true)]
    [InlineData(ModState.AmbiguousPackage, true)]
    [InlineData(ModState.UpdateAvailable, false)]
    [InlineData(ModState.NoPackage, false)]
    public void Card_IsStatusWarning_OnlyForErrors(ModState state, bool warning)
    {
        var card = new GameCardViewModel(Item(), Status(state), isChecking: false);

        Assert.Equal(warning, card.IsStatusWarning);
    }
}
