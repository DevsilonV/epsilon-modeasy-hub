using ModEasyHub.Core.Games;
using ModEasyHub.Core.Repos;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Games;

public sealed class GameLibraryRegistryTests
{
    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");
    private static readonly RepoRef Other = new("someone", "other-packs");

    private static ReleaseAsset Zip(string name, string? digest = "sha256:abc") =>
        new(name, 1024, "https://example.test/" + name, digest);

    private static RepoEntry Entry(long id, string tag, params ReleaseAsset[] assets) =>
        new("\"etag-" + id + "\"", new ReleaseInfo(id, tag, assets));

    private static Game Alpha(RepoRef? repo = null, InstalledPackage? installed = null) =>
        Game.FromExePath(TestPaths.Exe("Alpha")) with { Repo = repo, Installed = installed };

    private static (GameLibrary Library, InMemoryGamesStore Store) Library(Game[] games, params RepoRef[] repos)
    {
        var store = new InMemoryGamesStore(games);
        store.Repos.AddRange(repos);
        var library = new GameLibrary(store, new FakeFileSystem());
        library.Load();
        return (library, store);
    }

    private static Game Single(GameLibrary library) => Assert.Single(library.GetGames()).Game;

    // --- CandidateRepos ---

    [Fact]
    public void CandidateRepos_OnlyListedReposWithPackage_InListOrder()
    {
        var game = Alpha();
        var third = new RepoRef("third", "packs");
        var (lib, _) = Library([game], Other, Modpacks, third);
        var registry = new RepoRegistry();
        registry.Set(Modpacks, Entry(1, "v1", Zip("Alpha.zip")));
        registry.Set(Other, Entry(2, "v2", Zip("alpha.zip"), Zip("ALPHA.ZIP")));
        registry.Set(third, Entry(3, "v3", Zip("Beta.zip")));
        registry.Set(new RepoRef("not", "listed"), Entry(4, "v4", Zip("Alpha.zip")));

        Assert.Equal([Other, Modpacks], lib.CandidateRepos(game.Id, registry));
    }

    [Fact]
    public void CandidateRepos_UnknownGame_Empty()
    {
        var (lib, _) = Library([], Modpacks);
        var registry = new RepoRegistry();
        registry.Set(Modpacks, Entry(1, "v1", Zip("Alpha.zip")));

        Assert.Empty(lib.CandidateRepos(Guid.NewGuid(), registry));
    }

    // --- ApplyRegistry: asignación automática ---

    [Fact]
    public void ApplyRegistry_SingleCandidate_Assigns()
    {
        var (lib, store) = Library([Alpha()], Modpacks, Other);
        var registry = new RepoRegistry();
        registry.Set(Modpacks, Entry(1, "v1", Zip("Alpha.zip")));
        registry.Set(Other, Entry(2, "v2", Zip("Beta.zip")));

        Assert.True(lib.ApplyRegistry(registry));

        Assert.Equal(Modpacks, Single(lib).Repo);
        Assert.Equal(Modpacks, Assert.Single(store.Games).Repo);
        Assert.Equal(1, store.SaveCalls);
    }

    [Fact]
    public void ApplyRegistry_TwoCandidates_LeavesUnassigned()
    {
        var (lib, store) = Library([Alpha()], Modpacks, Other);
        var registry = new RepoRegistry();
        registry.Set(Modpacks, Entry(1, "v1", Zip("Alpha.zip")));
        registry.Set(Other, Entry(2, "v2", Zip("Alpha.zip")));

        Assert.False(lib.ApplyRegistry(registry));

        Assert.Null(Single(lib).Repo);
        Assert.Equal(0, store.SaveCalls);
    }

    [Fact]
    public void ApplyRegistry_ExistingAssignment_NeverChanges()
    {
        // El repo asignado ya no tiene paquete y aparece otro que sí lo tiene: no se cambia.
        var (lib, _) = Library([Alpha(repo: Other)], Modpacks, Other);
        var registry = new RepoRegistry();
        registry.Set(Modpacks, Entry(1, "v1", Zip("Alpha.zip")));
        registry.Set(Other, Entry(2, "v2", Zip("Beta.zip")));

        lib.ApplyRegistry(registry);

        Assert.Equal(Other, Single(lib).Repo);
    }

    [Fact]
    public void ApplyRegistry_RepoNotInListIgnored()
    {
        var (lib, _) = Library([Alpha()], Modpacks);
        var registry = new RepoRegistry();
        registry.Set(Other, Entry(2, "v2", Zip("Alpha.zip")));

        Assert.False(lib.ApplyRegistry(registry));

        Assert.Null(Single(lib).Repo);
    }

    // --- ApplyRegistry: hash idéntico ---

    [Fact]
    public void ApplyRegistry_SameDigestNewRelease_MarksUpToDateWithoutDownload()
    {
        var (lib, store) = Library([Alpha(Modpacks, new InstalledPackage(1, "v1", "sha256:abc"))], Modpacks);
        var registry = new RepoRegistry();
        registry.Set(Modpacks, Entry(2, "v2", Zip("Alpha.zip", "sha256:abc")));

        Assert.True(lib.ApplyRegistry(registry));

        Assert.Equal(new InstalledPackage(2, "v2", "sha256:abc"), Single(lib).Installed);
        Assert.Equal(new InstalledPackage(2, "v2", "sha256:abc"), Assert.Single(store.Games).Installed);
    }

    [Fact]
    public void ApplyRegistry_NullDigest_DoesNotChangeInstalled()
    {
        var installed = new InstalledPackage(1, "v1", "sha256:abc");
        var (lib, _) = Library([Alpha(Modpacks, installed)], Modpacks);
        var registry = new RepoRegistry();
        registry.Set(Modpacks, Entry(2, "v2", Zip("Alpha.zip", digest: null)));

        Assert.False(lib.ApplyRegistry(registry));

        Assert.Equal(installed, Single(lib).Installed);
    }

    [Fact]
    public void ApplyRegistry_NoStoredDigest_DoesNotChangeInstalled()
    {
        var installed = new InstalledPackage(1, "v1", null);
        var (lib, _) = Library([Alpha(Modpacks, installed)], Modpacks);
        var registry = new RepoRegistry();
        registry.Set(Modpacks, Entry(2, "v2", Zip("Alpha.zip")));

        Assert.False(lib.ApplyRegistry(registry));

        Assert.Equal(installed, Single(lib).Installed);
    }

    [Fact]
    public void ApplyRegistry_DifferentDigest_DoesNotChangeInstalled()
    {
        var installed = new InstalledPackage(1, "v1", "sha256:abc");
        var (lib, _) = Library([Alpha(Modpacks, installed)], Modpacks);
        var registry = new RepoRegistry();
        registry.Set(Modpacks, Entry(2, "v2", Zip("Alpha.zip", "sha256:def")));

        Assert.False(lib.ApplyRegistry(registry));

        Assert.Equal(installed, Single(lib).Installed);
    }

    [Fact]
    public void ApplyRegistry_NoChanges_DoesNotSave()
    {
        var installed = new InstalledPackage(2, "v2", "sha256:abc");
        var (lib, store) = Library([Alpha(Modpacks, installed)], Modpacks);
        var registry = new RepoRegistry();
        registry.Set(Modpacks, Entry(2, "v2", Zip("Alpha.zip", "sha256:abc")));

        Assert.False(lib.ApplyRegistry(registry));

        Assert.Equal(0, store.SaveCalls);
    }

    [Fact]
    public void ApplyRegistry_LoadFailed_DoesNothing()
    {
        var store = new InMemoryGamesStore(Alpha()) { ThrowOnLoad = true };
        store.Repos.Add(Modpacks);
        var lib = new GameLibrary(store, new FakeFileSystem());
        lib.Load();
        var registry = new RepoRegistry();
        registry.Set(Modpacks, Entry(1, "v1", Zip("Alpha.zip")));

        Assert.False(lib.ApplyRegistry(registry));

        Assert.Equal(0, store.SaveCalls);
    }

    // --- SetRepo y MarkInstalled ---

    [Fact]
    public void SetRepo_Listed_AssignsKeepsInstalledAndSaves()
    {
        var installed = new InstalledPackage(1, "v1", "sha256:abc");
        var game = Alpha(Modpacks, installed);
        var (lib, store) = Library([game], Modpacks, Other);

        var result = lib.SetRepo(game.Id, new RepoRef("SOMEONE", "other-packs"));

        Assert.True(result.IsSuccess);
        Assert.Equal(Other, Single(lib).Repo);
        Assert.Equal(installed, Single(lib).Installed);
        Assert.Equal(Other, Assert.Single(store.Games).Repo);
    }

    [Fact]
    public void SetRepo_NotInList_ReturnsRepoNotInList()
    {
        var game = Alpha();
        var (lib, store) = Library([game], Modpacks);

        var result = lib.SetRepo(game.Id, Other);

        Assert.Equal(GameLibraryError.RepoNotInList, result.Error);
        Assert.Null(Single(lib).Repo);
        Assert.Equal(0, store.SaveCalls);
    }

    [Fact]
    public void SetRepo_UnknownGame_ReturnsGameNotInList()
    {
        var (lib, _) = Library([], Modpacks);

        Assert.Equal(GameLibraryError.GameNotInList, lib.SetRepo(Guid.NewGuid(), Modpacks).Error);
    }

    [Fact]
    public void MarkInstalled_SavesPackage()
    {
        var game = Alpha(Modpacks);
        var (lib, store) = Library([game], Modpacks);
        var package = new InstalledPackage(3, "v3", "sha256:abc");

        var result = lib.MarkInstalled(game.Id, package);

        Assert.True(result.IsSuccess);
        Assert.Equal(package, Single(lib).Installed);
        Assert.Equal(package, Assert.Single(store.Games).Installed);
    }

    [Fact]
    public void MarkInstalled_UnknownGame_ReturnsGameNotInList()
    {
        var (lib, _) = Library([]);

        var result = lib.MarkInstalled(Guid.NewGuid(), new InstalledPackage(3, "v3", null));

        Assert.Equal(GameLibraryError.GameNotInList, result.Error);
    }

    [Fact]
    public void MarkInstalled_SaveFails_ReturnsSaveFailedButKeepsChange()
    {
        var game = Alpha(Modpacks);
        var (lib, store) = Library([game], Modpacks);
        store.ThrowOnSave = true;
        var package = new InstalledPackage(3, "v3", null);

        var result = lib.MarkInstalled(game.Id, package);

        Assert.Equal(GameLibraryError.SaveFailed, result.Error);
        Assert.Equal(package, Single(lib).Installed);
    }
}
