using ModEasyHub.Core.Games;
using ModEasyHub.Core.Repos;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Games;

public sealed class GameLibraryRepoTests
{
    private const string ModpacksUrl = "https://github.com/DevsilonV/modpacks";

    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");
    private static readonly RepoRef Other = new("someone", "other-packs");

    [Fact]
    public void AddRepo_Valid_PersistsAndReturnsRepo()
    {
        var store = new InMemoryGamesStore();
        var lib = new GameLibrary(store, new FakeFileSystem());
        lib.Load();

        var result = lib.AddRepo(ModpacksUrl);

        Assert.True(result.IsSuccess);
        Assert.Equal(Modpacks, result.Repo);
        var reloaded = new GameLibrary(store, new FakeFileSystem());
        reloaded.Load();
        Assert.Equal([Modpacks], reloaded.GetRepos());
    }

    [Fact]
    public void AddRepo_InvalidUrl_ReturnsInvalidRepoUrl()
    {
        var store = new InMemoryGamesStore();
        var lib = new GameLibrary(store, new FakeFileSystem());
        lib.Load();

        var result = lib.AddRepo("https://gitlab.com/DevsilonV/modpacks");

        Assert.Equal(GameLibraryError.InvalidRepoUrl, result.Error);
        Assert.Null(result.Repo);
        Assert.Empty(lib.GetRepos());
        Assert.Equal(0, store.SaveCalls);
    }

    [Fact]
    public void AddRepo_SameRepoDifferentCase_ReturnsRepoAlreadyAdded()
    {
        var lib = new GameLibrary(new InMemoryGamesStore(), new FakeFileSystem());
        lib.Load();
        lib.AddRepo(ModpacksUrl);

        var result = lib.AddRepo("https://github.com/devsilonv/MODPACKS.git");

        Assert.Equal(GameLibraryError.RepoAlreadyAdded, result.Error);
        Assert.Single(lib.GetRepos());
    }

    [Fact]
    public void GetRepos_KeepsInsertionOrder()
    {
        var lib = new GameLibrary(new InMemoryGamesStore(), new FakeFileSystem());
        lib.Load();
        lib.AddRepo("https://github.com/someone/other-packs");
        lib.AddRepo(ModpacksUrl);

        Assert.Equal([Other, Modpacks], lib.GetRepos());
    }

    [Fact]
    public void RemoveRepo_UnlinksGamesButKeepsInstalled()
    {
        var installed = new InstalledPackage(42, "v12", "sha256:abc");
        var game = Game.FromExePath(TestPaths.Exe("Alpha")) with { Repo = Modpacks, Installed = installed };
        var store = new InMemoryGamesStore(game);
        store.Repos.Add(Modpacks);
        var lib = new GameLibrary(store, new FakeFileSystem());
        lib.Load();

        var result = lib.RemoveRepo(new RepoRef("devsilonv", "Modpacks"));

        Assert.True(result.IsSuccess);
        Assert.Empty(lib.GetRepos());
        var after = Assert.Single(lib.GetGames()).Game;
        Assert.Null(after.Repo);
        Assert.Equal(installed, after.Installed);
        Assert.Empty(store.Repos);
        Assert.Null(Assert.Single(store.Games).Repo);
    }

    [Fact]
    public void RemoveRepo_NotInList_ReturnsRepoNotInList()
    {
        var store = new InMemoryGamesStore();
        var lib = new GameLibrary(store, new FakeFileSystem());
        lib.Load();

        var result = lib.RemoveRepo(Modpacks);

        Assert.Equal(GameLibraryError.RepoNotInList, result.Error);
        Assert.Equal(0, store.SaveCalls);
    }

    [Fact]
    public void GamesUsingRepo_ReturnsOnlyLinkedGames()
    {
        var alpha = Game.FromExePath(TestPaths.Exe("Alpha")) with { Repo = Modpacks };
        var beta = Game.FromExePath(TestPaths.Exe("Beta")) with { Repo = Other };
        var gamma = Game.FromExePath(TestPaths.Exe("Gamma"));
        var store = new InMemoryGamesStore(alpha, beta, gamma);
        store.Repos.AddRange([Modpacks, Other]);
        var lib = new GameLibrary(store, new FakeFileSystem());
        lib.Load();

        var using_ = lib.GamesUsingRepo(new RepoRef("DEVSILONV", "modpacks"));

        Assert.Equal([alpha.Id], using_.Select(g => g.Id));
    }

    [Fact]
    public void RepoOps_AfterFailedLoad_ReturnLoadFailed()
    {
        var store = new InMemoryGamesStore { ThrowOnLoad = true };
        var lib = new GameLibrary(store, new FakeFileSystem());
        lib.Load();

        Assert.Equal(GameLibraryError.LoadFailed, lib.AddRepo(ModpacksUrl).Error);
        Assert.Equal(GameLibraryError.LoadFailed, lib.RemoveRepo(Modpacks).Error);
        Assert.Empty(lib.GetRepos());
        Assert.Equal(0, store.SaveCalls);
    }

    [Fact]
    public void AddRepo_SaveFails_ReturnsSaveFailedAndKeepsInMemory()
    {
        var store = new InMemoryGamesStore { ThrowOnSave = true };
        var lib = new GameLibrary(store, new FakeFileSystem());
        lib.Load();

        var result = lib.AddRepo(ModpacksUrl);

        Assert.Equal(GameLibraryError.SaveFailed, result.Error);
        Assert.Equal(Modpacks, result.Repo);
        Assert.Equal([Modpacks], lib.GetRepos());
    }

    [Fact]
    public void AddGame_AfterAddRepo_SavesReposToo()
    {
        var exe = TestPaths.Exe("Alpha");
        var store = new InMemoryGamesStore();
        var lib = new GameLibrary(store, new FakeFileSystem(exe));
        lib.Load();
        lib.AddRepo(ModpacksUrl);
        store.Repos.Clear();

        lib.Add(exe);

        Assert.Equal([Modpacks], store.Repos);
    }
}
