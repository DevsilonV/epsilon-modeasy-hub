using ModEasyHub.Core.Games;
using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Repos;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Mods;

public sealed class ModStatusTests
{
    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");
    private static readonly RepoRef Other = new("someone", "other-packs");

    private static ReleaseAsset Zip(string name) =>
        new(name, 1024, "https://example.test/" + name, "sha256:abc");

    private static RepoRegistry RegistryWith(RepoRef repo, long id, string tag, params ReleaseAsset[] assets)
    {
        var registry = new RepoRegistry();
        registry.Set(repo, new RepoEntry("\"etag\"", new ReleaseInfo(id, tag, assets)));
        return registry;
    }

    private static GameItem Item(
        RepoRef? repo = null, InstalledPackage? installed = null, GameStatus status = GameStatus.Found) =>
        new(Game.FromExePath(TestPaths.Exe("Alpha")) with { Repo = repo, Installed = installed }, status);

    [Fact]
    public void ExeNotFound_EvenWithRepoAndPackage()
    {
        var registry = RegistryWith(Modpacks, 2, "v2", Zip("Alpha.zip"));

        var status = ModStatus.Evaluate(
            Item(Modpacks, new InstalledPackage(1, "v1", null), GameStatus.NotFound), [Modpacks], registry, RepoCheckStatus.Ok);

        Assert.Equal(ModState.ExeNotFound, status.State);
    }

    [Fact]
    public void NoRepo_NoCandidates_NoRepoWithPackage()
    {
        var status = ModStatus.Evaluate(Item(), [], new RepoRegistry(), null);

        Assert.Equal(ModState.NoRepoWithPackage, status.State);
    }

    [Fact]
    public void NoRepo_TwoCandidates_ChooseRepo()
    {
        var registry = RegistryWith(Modpacks, 2, "v2", Zip("Alpha.zip"));
        registry.Set(Other, new RepoEntry(null, new ReleaseInfo(3, "v3", [Zip("Alpha.zip")])));

        var status = ModStatus.Evaluate(Item(), [Modpacks, Other], registry, null);

        Assert.Equal(ModState.ChooseRepo, status.State);
    }

    [Fact]
    public void NoRepo_SingleCandidate_EvaluatesThatRepo()
    {
        var registry = RegistryWith(Modpacks, 2, "v2", Zip("Alpha.zip"));

        var status = ModStatus.Evaluate(Item(), [Modpacks], registry, RepoCheckStatus.Ok);

        Assert.Equal(ModState.NotInstalled, status.State);
    }

    [Theory]
    [InlineData(RepoCheckStatus.NetworkError)]
    [InlineData(RepoCheckStatus.RateLimited)]
    public void CheckFailedWithoutEntry_CheckFailed(RepoCheckStatus check)
    {
        var status = ModStatus.Evaluate(Item(Modpacks), [], new RepoRegistry(), check);

        Assert.Equal(ModState.CheckFailed, status.State);
    }

    [Fact]
    public void CheckFailedWithOldEntry_UsesOldEntry()
    {
        var registry = RegistryWith(Modpacks, 2, "v2", Zip("Alpha.zip"));

        var status = ModStatus.Evaluate(
            Item(Modpacks, new InstalledPackage(1, "v1", null)), [Modpacks], registry, RepoCheckStatus.NetworkError);

        Assert.Equal(ModState.UpdateAvailable, status.State);
    }

    [Fact]
    public void NoEntry_NoPackage()
    {
        var status = ModStatus.Evaluate(Item(Modpacks), [], new RepoRegistry(), RepoCheckStatus.NoRelease);

        Assert.Equal(ModState.NoPackage, status.State);
    }

    [Fact]
    public void NoZipInRelease_NoPackage()
    {
        var registry = RegistryWith(Modpacks, 2, "v2", Zip("Beta.zip"));

        var status = ModStatus.Evaluate(Item(Modpacks), [], registry, RepoCheckStatus.Ok);

        Assert.Equal(ModState.NoPackage, status.State);
        Assert.Equal("v2", status.LatestTag);
    }

    [Fact]
    public void TwoZipsInRelease_AmbiguousPackage()
    {
        var registry = RegistryWith(Modpacks, 2, "v2", Zip("Alpha.zip"), Zip("ALPHA.zip"));

        var status = ModStatus.Evaluate(Item(Modpacks), [Modpacks], registry, RepoCheckStatus.Ok);

        Assert.Equal(ModState.AmbiguousPackage, status.State);
    }

    [Fact]
    public void NothingInstalled_NotInstalled()
    {
        var registry = RegistryWith(Modpacks, 2, "v2", Zip("Alpha.zip"));

        var status = ModStatus.Evaluate(Item(Modpacks), [Modpacks], registry, RepoCheckStatus.Ok);

        Assert.Equal(new ModStatusInfo(ModState.NotInstalled, null, "v2"), status);
    }

    [Fact]
    public void OlderReleaseInstalled_UpdateAvailable()
    {
        var registry = RegistryWith(Modpacks, 2, "v2", Zip("Alpha.zip"));

        var status = ModStatus.Evaluate(
            Item(Modpacks, new InstalledPackage(1, "v1", null)), [Modpacks], registry, RepoCheckStatus.Ok);

        Assert.Equal(new ModStatusInfo(ModState.UpdateAvailable, "v1", "v2"), status);
    }

    [Fact]
    public void LatestReleaseInstalled_UpToDate()
    {
        var registry = RegistryWith(Modpacks, 2, "v2", Zip("Alpha.zip"));

        var status = ModStatus.Evaluate(
            Item(Modpacks, new InstalledPackage(2, "v2", "sha256:abc")), [Modpacks], registry, null);

        Assert.Equal(new ModStatusInfo(ModState.UpToDate, "v2", "v2"), status);
    }
}
