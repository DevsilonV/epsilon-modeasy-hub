using ModEasyHub.Core.Repos;

namespace ModEasyHub.Core.Tests.Repos;

public sealed class RepoRegistryTests
{
    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");

    private static RepoEntry Entry(long id, string tag) =>
        new("\"etag-" + id + "\"", new ReleaseInfo(id, tag, []));

    [Fact]
    public void Registry_GetIgnoresRepoCase()
    {
        var registry = new RepoRegistry();
        var entry = Entry(1, "v1");
        registry.Set(Modpacks, entry);

        Assert.Equal(entry, registry.Get(new RepoRef("devsilonv", "MODPACKS")));
    }

    [Fact]
    public void Get_Unknown_ReturnsNull()
    {
        Assert.Null(new RepoRegistry().Get(Modpacks));
    }

    [Fact]
    public void Set_SameRepoDifferentCase_ReplacesEntry()
    {
        var registry = new RepoRegistry();
        registry.Set(Modpacks, Entry(1, "v1"));

        registry.Set(new RepoRef("devsilonv", "modpacks"), Entry(2, "v2"));

        var (_, entry) = Assert.Single(registry.All);
        Assert.Equal(2, entry.Release.Id);
    }

    [Fact]
    public void Remove_DeletesEntry_AndUnknownIsIgnored()
    {
        var registry = new RepoRegistry();
        registry.Set(Modpacks, Entry(1, "v1"));

        registry.Remove(new RepoRef("DEVSILONV", "modpacks"));
        registry.Remove(new RepoRef("someone", "else"));

        Assert.Empty(registry.All);
    }
}
