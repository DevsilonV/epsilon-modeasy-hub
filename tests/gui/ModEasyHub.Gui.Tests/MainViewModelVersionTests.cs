using ModEasyHub.Core.AppUpdates;
using ModEasyHub.Core.Games;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class MainViewModelVersionTests : IDisposable
{
    private readonly TestChecking _checking = new();

    public void Dispose() => _checking.Dispose();

    private MainViewModel Create(AppVersion? currentVersion) =>
        _checking.CreateViewModel(
            new GameLibrary(new InMemoryGamesStore(), new FakeFileSystem()), new FakeDialogService(), currentVersion);

    [Fact]
    public void VersionText_Release_ShowsVWithVersion() =>
        Assert.Equal("v0.3.0", Create(new AppVersion(0, 3, 0)).VersionText);

    [Fact]
    public void VersionText_Dev_ShowsDev() => Assert.Equal("dev", Create(null).VersionText);
}
