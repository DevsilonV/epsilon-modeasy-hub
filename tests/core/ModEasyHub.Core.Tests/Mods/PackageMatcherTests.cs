using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Repos;

namespace ModEasyHub.Core.Tests.Mods;

public sealed class PackageMatcherTests
{
    private static ReleaseAsset Asset(string name) =>
        new(name, 1024, "https://example.test/" + name, null);

    private static ReleaseInfo Release(params string[] assetNames) =>
        new(1, "v1", assetNames.Select(Asset).ToList());

    [Fact]
    public void Match_ExactName_One()
    {
        var result = PackageMatcher.Match(Release("Other.zip", "Mewgenics.zip"), "Mewgenics.exe");

        Assert.Equal(MatchKind.One, result.Kind);
        Assert.Equal("Mewgenics.zip", result.Asset!.Name);
    }

    [Fact]
    public void Match_DifferentCase_One()
    {
        var result = PackageMatcher.Match(Release("MEWGENICS.ZIP"), "Mewgenics.exe");

        Assert.Equal(MatchKind.One, result.Kind);
        Assert.Equal("MEWGENICS.ZIP", result.Asset!.Name);
    }

    [Fact]
    public void Match_NoZip_None()
    {
        var result = PackageMatcher.Match(Release("Other.zip"), "Mewgenics.exe");

        Assert.Equal(MatchKind.None, result.Kind);
        Assert.Null(result.Asset);
    }

    [Fact]
    public void Match_EmptyRelease_None()
    {
        Assert.Equal(MatchKind.None, PackageMatcher.Match(Release(), "Mewgenics.exe").Kind);
    }

    [Fact]
    public void Match_TwoCaseVariants_Ambiguous()
    {
        var result = PackageMatcher.Match(Release("Mewgenics.zip", "mewgenics.zip"), "Mewgenics.exe");

        Assert.Equal(MatchKind.Ambiguous, result.Kind);
        Assert.Null(result.Asset);
    }

    [Fact]
    public void Match_IgnoresNonZipWithSameStem()
    {
        var result = PackageMatcher.Match(Release("Mewgenics.7z", "Mewgenics.zip"), "Mewgenics.exe");

        Assert.Equal(MatchKind.One, result.Kind);
        Assert.Equal("Mewgenics.zip", result.Asset!.Name);
    }

    [Fact]
    public void Match_SpacesInExe_MatchUnderscores()
    {
        var result = PackageMatcher.Match(Release("Very_Safe_Dino_Park.zip"), "Very Safe Dino Park.exe");

        Assert.Equal(MatchKind.One, result.Kind);
        Assert.Equal("Very_Safe_Dino_Park.zip", result.Asset!.Name);
    }

    [Fact]
    public void Match_DotsInsteadOfSpaces_None()
    {
        var result = PackageMatcher.Match(Release("Very.Safe.Dino.Park.zip"), "Very Safe Dino Park.exe");

        Assert.Equal(MatchKind.None, result.Kind);
    }
}
