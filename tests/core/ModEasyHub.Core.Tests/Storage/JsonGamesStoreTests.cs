using ModEasyHub.Core.Games;
using ModEasyHub.Core.Repos;
using ModEasyHub.Core.Storage;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Storage;

public sealed class JsonGamesStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "modeasyhub-tests-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_dir, "games.json");

    private JsonGamesStore Store() => new(FilePath);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Load_NoFile_ReturnsEmptyNotRecovered()
    {
        var r = Store().Load();
        Assert.Empty(r.Games);
        Assert.False(r.RecoveredFromCorruption);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsGames()
    {
        var g = Game.FromExePath(TestPaths.Exe("Alpha"));
        Store().Save([g], []);

        var r = Store().Load();

        Assert.Equal(new[] { g }, r.Games);
        Assert.False(r.RecoveredFromCorruption);
    }

    [Fact]
    public void Save_CreatesMissingDirectory()
    {
        Assert.False(Directory.Exists(_dir));
        Store().Save([], []);
        Assert.True(File.Exists(FilePath));
    }

    [Theory]
    [InlineData("not json {{{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"schemaVersion\":1}")]
    [InlineData("{\"schemaVersion\":99,\"games\":[]}")]
    [InlineData("{\"schemaVersion\":1,\"games\":[{\"id\":\"00000000-0000-0000-0000-000000000000\",\"name\":\"\",\"exePath\":\"\"}]}")]
    public void Load_Corrupt_BacksUpAndReturnsEmpty(string content)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, content);

        var r = Store().Load();

        Assert.Empty(r.Games);
        Assert.True(r.RecoveredFromCorruption);
        Assert.False(File.Exists(FilePath));
        var backup = Assert.Single(Directory.GetFiles(_dir, "*.bak"));
        Assert.Equal(content, File.ReadAllText(backup));
    }

    [Fact]
    public void Save_AfterCorruptRecovery_DoesNotTouchBackup()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "not json {{{");
        var store = Store();
        store.Load();

        store.Save([Game.FromExePath(TestPaths.Exe("Alpha"))], []);

        var backup = Assert.Single(Directory.GetFiles(_dir, "*.bak"));
        Assert.Equal("not json {{{", File.ReadAllText(backup));
        Assert.True(File.Exists(FilePath));
    }

    [Fact]
    public void Save_WhenMoveFails_ThrowsAndLeavesNoTmpFile()
    {
        // Un directorio en el lugar de games.json hace fallar File.Move tras escribir el .tmp
        Directory.CreateDirectory(FilePath);

        Assert.Throws<GamesStoreException>(() => Store().Save([Game.FromExePath(TestPaths.Exe("Alpha"))], []));

        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void SaveThenLoad_RoundTripsReposAndGameLinks()
    {
        var modpacks = new RepoRef("DevsilonV", "modpacks");
        var other = new RepoRef("Someone", "other-pack");
        var linked = Game.FromExePath(TestPaths.Exe("Alpha")) with
        {
            Repo = modpacks,
            Installed = new InstalledPackage(123, "v12", "sha256:abc")
        };
        var noDigest = Game.FromExePath(TestPaths.Exe("Beta")) with
        {
            Repo = other,
            Installed = new InstalledPackage(456, "v1", null)
        };
        var unlinked = Game.FromExePath(TestPaths.Exe("Gamma"));

        Store().Save([linked, noDigest, unlinked], [modpacks, other]);
        var r = Store().Load();

        Assert.Equal(new[] { linked, noDigest, unlinked }, r.Games);
        Assert.Equal(new[] { modpacks, other }, r.Repos);
        Assert.Equal("DevsilonV", r.Repos[0].Owner);
        Assert.False(r.RecoveredFromCorruption);
    }

    [Fact]
    public void Load_SchemaV1File_LoadsGamesWithNoRepos()
    {
        var id = Guid.NewGuid();
        var exe = TestPaths.Exe("Alpha");
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath,
            $$"""{"schemaVersion":1,"games":[{"id":"{{id}}","name":"Alpha","exePath":{{System.Text.Json.JsonSerializer.Serialize(exe)}}}]}""");

        var r = Store().Load();

        var game = Assert.Single(r.Games);
        Assert.Equal(new Game(id, "Alpha", exe), game);
        Assert.Null(game.Repo);
        Assert.Null(game.Installed);
        Assert.Empty(r.Repos);
        Assert.False(r.RecoveredFromCorruption);
    }

    [Fact]
    public void Save_AlwaysWritesSchemaV2()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, """{"schemaVersion":1,"games":[]}""");
        var store = Store();
        var r = store.Load();

        store.Save(r.Games, r.Repos);

        Assert.Contains("\"schemaVersion\": 2", File.ReadAllText(FilePath));
    }

    [Fact]
    public void Load_SchemaV3_TreatedAsCorrupt()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, """{"schemaVersion":3,"repos":[],"games":[]}""");

        var r = Store().Load();

        Assert.True(r.RecoveredFromCorruption);
        Assert.Single(Directory.GetFiles(_dir, "*.bak"));
    }

    [Fact]
    public void Load_GameRepoNotInRepoList_TreatedAsCorrupt()
    {
        var game = Game.FromExePath(TestPaths.Exe("Alpha")) with { Repo = new RepoRef("DevsilonV", "modpacks") };
        Store().Save([game], []);

        var r = Store().Load();

        Assert.Empty(r.Games);
        Assert.True(r.RecoveredFromCorruption);
        Assert.Single(Directory.GetFiles(_dir, "*.bak"));
    }
}
