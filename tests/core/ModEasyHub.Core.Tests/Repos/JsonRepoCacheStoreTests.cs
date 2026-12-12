using ModEasyHub.Core.Repos;

namespace ModEasyHub.Core.Tests.Repos;

public sealed class JsonRepoCacheStoreTests : IDisposable
{
    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");
    private static readonly RepoRef Other = new("someone", "other-packs");

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "modeasyhub-tests-" + Guid.NewGuid().ToString("N"));

    private string CacheFile => Path.Combine(_dir, "repos-cache.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var mewgenics = new ReleaseAsset("Mewgenics.zip", 2048, "https://example.test/Mewgenics.zip", "sha256:abc");
        var dino = new ReleaseAsset("Very_Safe_Dino_Park.zip", 4096, "https://example.test/Dino.zip", null);
        var registry = new RepoRegistry();
        registry.Set(Modpacks, new RepoEntry("\"etag-1\"", new ReleaseInfo(123, "v12", [mewgenics, dino])));
        registry.Set(Other, new RepoEntry(null, new ReleaseInfo(7, "1.0", [])));

        new JsonRepoCacheStore(CacheFile).Save(registry);
        var loaded = new JsonRepoCacheStore(CacheFile).Load();

        Assert.Equal(2, loaded.All.Count);
        var entry = loaded.Get(Modpacks)!;
        Assert.Equal("\"etag-1\"", entry.ETag);
        Assert.Equal(123, entry.Release.Id);
        Assert.Equal("v12", entry.Release.Tag);
        Assert.Equal([mewgenics, dino], entry.Release.Assets);
        var other = loaded.Get(Other)!;
        Assert.Null(other.ETag);
        Assert.Empty(other.Release.Assets);
        Assert.False(File.Exists(CacheFile + ".tmp"));
    }

    [Fact]
    public void Load_NoFile_ReturnsEmpty()
    {
        Assert.Empty(new JsonRepoCacheStore(CacheFile).Load().All);
    }

    [Theory]
    [InlineData("{ this is not json")]
    [InlineData("""{ "schemaVersion": 99, "repos": [] }""")]
    [InlineData("""{ "schemaVersion": 1 }""")]
    [InlineData("""{ "schemaVersion": 1, "repos": [ { "owner": "", "name": "x", "release": { "id": 1, "tag": "v1", "assets": [] } } ] }""")]
    [InlineData("""{ "schemaVersion": 1, "repos": [ { "owner": "a", "name": "b" } ] }""")]
    [InlineData("""{ "schemaVersion": 1, "repos": [ { "owner": "a", "name": "b", "release": { "id": 1, "tag": "v1", "assets": [ { "name": "A.zip", "size": 1 } ] } } ] }""")]
    public void Load_CorruptFile_ReturnsEmptyAndLeavesNoBak(string content)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(CacheFile, content);

        var loaded = new JsonRepoCacheStore(CacheFile).Load();

        Assert.Empty(loaded.All);
        Assert.Equal([CacheFile], Directory.GetFiles(_dir));
    }

    [Fact]
    public void Save_CreatesMissingDirectory()
    {
        new JsonRepoCacheStore(CacheFile).Save(new RepoRegistry());

        Assert.True(File.Exists(CacheFile));
    }

    [Fact]
    public void Save_UnwritableDirectory_DoesNotThrow()
    {
        Directory.CreateDirectory(_dir);
        var blocker = Path.Combine(_dir, "not-a-directory");
        File.WriteAllText(blocker, "x");
        var store = new JsonRepoCacheStore(Path.Combine(blocker, "repos-cache.json"));
        var registry = new RepoRegistry();
        registry.Set(Modpacks, new RepoEntry(null, new ReleaseInfo(1, "v1", [])));

        var exception = Record.Exception(() => store.Save(registry));

        Assert.Null(exception);
    }
}
