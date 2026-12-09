using ModEasyHub.Core.Games;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Games;

public sealed class GameLibraryIconTests
{
    private static readonly byte[] IconPng = PeTestFile.Png(256);
    private static readonly byte[] ExeWithIcon = PeTestFile.WithIcons([new IconSpec(256, 32, IconPng)]);

    private static readonly Game Alpha = Game.FromExePath(TestPaths.Exe("Alpha"));
    private static readonly Game Beta = Game.FromExePath(TestPaths.Exe("Beta"));

    private sealed record Setup(GameLibrary Lib, InMemoryGamesStore Store, FakeFileSystem Fs, InMemoryIconStore Icons);

    private static Setup Create(params Game[] stored)
    {
        var store = new InMemoryGamesStore(stored);
        var fs = new FakeFileSystem();
        var icons = new InMemoryIconStore();
        return new Setup(new GameLibrary(store, fs, icons), store, fs, icons);
    }

    // --- Add ---

    [Fact]
    public void Add_ExeWithIcon_SavesTheIcon()
    {
        var s = Create();
        s.Fs.Add(Alpha.ExePath, ExeWithIcon);
        s.Lib.Load();

        var result = s.Lib.Add(Alpha.ExePath);

        Assert.True(result.IsSuccess);
        Assert.Equal(IconPng, s.Icons.Icons[result.Game!.Id]);
    }

    [Fact]
    public void Add_ExeWithoutIcon_AddsGameAndSavesNothing()
    {
        var s = Create();
        s.Fs.Add(Alpha.ExePath, PeTestFile.WithoutResources());
        s.Lib.Load();

        var result = s.Lib.Add(Alpha.ExePath);

        Assert.True(result.IsSuccess);
        Assert.Empty(s.Icons.Icons);
    }

    [Fact]
    public void Add_WhenIconSaveFails_StillSucceeds()
    {
        var s = Create();
        s.Fs.Add(Alpha.ExePath, ExeWithIcon);
        s.Icons.ThrowOnSave = true;
        s.Lib.Load();

        var result = s.Lib.Add(Alpha.ExePath);

        Assert.True(result.IsSuccess);
        Assert.Single(s.Lib.GetGames());
    }

    [Fact]
    public void Add_WhenIconSaveFails_AndListSaveFails_ReturnsSaveFailedAsBefore()
    {
        var s = Create();
        s.Fs.Add(Alpha.ExePath, ExeWithIcon);
        s.Icons.ThrowOnSave = true;
        s.Store.ThrowOnSave = true;
        s.Lib.Load();

        Assert.Equal(GameLibraryError.SaveFailed, s.Lib.Add(Alpha.ExePath).Error);
    }

    // --- Remove ---

    [Fact]
    public void Remove_DeletesTheIcon()
    {
        var s = Create(Alpha);
        s.Icons.Icons[Alpha.Id] = IconPng;
        s.Lib.Load();

        Assert.True(s.Lib.Remove(Alpha.Id).IsSuccess);
        Assert.Empty(s.Icons.Icons);
    }

    [Fact]
    public void Remove_WhenIconDeleteFails_StillSucceeds()
    {
        var s = Create(Alpha);
        s.Icons.Icons[Alpha.Id] = IconPng;
        s.Lib.Load();
        s.Icons.ThrowOnDelete = true;

        Assert.True(s.Lib.Remove(Alpha.Id).IsSuccess);
        Assert.Empty(s.Lib.GetGames());
    }

    [Fact]
    public void Remove_OnlyDeletesThatGamesIcon()
    {
        var s = Create(Alpha, Beta);
        s.Icons.Icons[Alpha.Id] = IconPng;
        s.Icons.Icons[Beta.Id] = IconPng;
        s.Lib.Load();

        s.Lib.Remove(Alpha.Id);

        Assert.Equal([Beta.Id], s.Icons.Icons.Keys);
    }

    // --- Load ---

    [Fact]
    public void Load_BackfillsMissingIcon_WhenExeExists()
    {
        var s = Create(Alpha);
        s.Fs.Add(Alpha.ExePath, ExeWithIcon);

        s.Lib.Load();

        Assert.Equal(IconPng, s.Icons.Icons[Alpha.Id]);
    }

    [Fact]
    public void Load_DoesNotBackfill_WhenExeIsMissing()
    {
        var s = Create(Alpha);

        s.Lib.Load();

        Assert.Empty(s.Icons.Icons);
    }

    [Fact]
    public void Load_DoesNotOverwriteAnExistingIcon()
    {
        var s = Create(Alpha);
        s.Fs.Add(Alpha.ExePath, ExeWithIcon);
        byte[] previous = [1, 2, 3];
        s.Icons.Icons[Alpha.Id] = previous;

        s.Lib.Load();

        Assert.Same(previous, s.Icons.Icons[Alpha.Id]);
    }

    [Fact]
    public void Load_DeletesOrphanIcons()
    {
        var s = Create(Alpha);
        var orphan = Guid.NewGuid();
        s.Icons.Icons[Alpha.Id] = IconPng;
        s.Icons.Icons[orphan] = IconPng;

        s.Lib.Load();

        Assert.Equal([Alpha.Id], s.Icons.Icons.Keys);
    }

    [Fact]
    public void Load_Failed_DeletesNoIcons()
    {
        var s = Create(Alpha);
        s.Icons.Icons[Alpha.Id] = IconPng;
        s.Icons.Icons[Guid.NewGuid()] = IconPng;
        s.Store.ThrowOnLoad = true;

        Assert.Equal(LoadOutcome.Failed, s.Lib.Load());
        Assert.Equal(0, s.Icons.DeleteCalls);
        Assert.Equal(2, s.Icons.Icons.Count);
    }

    /// <summary>Decisión del desarrollador (2026-12-09): tras recuperar un archivo corrupto no se limpia nada.</summary>
    [Fact]
    public void Load_RecoveredFromCorruption_DeletesNoIcons()
    {
        var s = Create();
        s.Store.RecoveredFromCorruption = true;
        s.Icons.Icons[Alpha.Id] = IconPng;

        Assert.Equal(LoadOutcome.RecoveredFromCorruption, s.Lib.Load());
        Assert.Equal(0, s.Icons.DeleteCalls);
        Assert.Single(s.Icons.Icons);
    }

    [Fact]
    public void Load_WhenOrphanDeleteFails_StillLoads()
    {
        var s = Create(Alpha);
        s.Icons.Icons[Guid.NewGuid()] = IconPng;
        s.Icons.ThrowOnDelete = true;

        Assert.Equal(LoadOutcome.Loaded, s.Lib.Load());
        Assert.Single(s.Lib.GetGames());
    }

    // --- GetGames ---

    [Fact]
    public void GetGames_NotFoundGame_KeepsItsIconPath()
    {
        var s = Create(Alpha);
        s.Icons.Icons[Alpha.Id] = IconPng;
        s.Lib.Load();

        var item = Assert.Single(s.Lib.GetGames());

        Assert.Equal(GameStatus.NotFound, item.Status);
        Assert.Equal(s.Icons.GetPath(Alpha.Id), item.IconPath);
    }

    [Fact]
    public void GetGames_GameWithoutIcon_HasNullIconPath()
    {
        var s = Create(Alpha);
        s.Fs.Add(Alpha.ExePath, PeTestFile.WithoutResources());
        s.Lib.Load();

        Assert.Null(Assert.Single(s.Lib.GetGames()).IconPath);
    }

    [Fact]
    public void WithoutIconStore_EverythingStillWorks()
    {
        var store = new InMemoryGamesStore(Alpha);
        var fs = new FakeFileSystem();
        fs.Add(Alpha.ExePath, ExeWithIcon);
        fs.Add(Beta.ExePath, ExeWithIcon);
        var lib = new GameLibrary(store, fs);

        Assert.Equal(LoadOutcome.Loaded, lib.Load());
        Assert.True(lib.Add(Beta.ExePath).IsSuccess);
        Assert.True(lib.Remove(Alpha.Id).IsSuccess);
        Assert.Null(Assert.Single(lib.GetGames()).IconPath);
    }
}
