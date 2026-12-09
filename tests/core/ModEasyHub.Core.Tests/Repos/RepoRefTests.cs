using ModEasyHub.Core.Repos;

namespace ModEasyHub.Core.Tests.Repos;

public class RepoRefTests
{
    [Theory]
    [InlineData("https://github.com/DevsilonV/modpacks", "DevsilonV", "modpacks")]
    [InlineData("  https://github.com/DevsilonV/modpacks/  ", "DevsilonV", "modpacks")]
    [InlineData("https://github.com/DevsilonV/modpacks.git", "DevsilonV", "modpacks")]
    [InlineData("https://github.com/DevsilonV/modpacks/releases/tag/v3", "DevsilonV", "modpacks")]
    [InlineData("http://www.github.com/DevsilonV/my.mod-pack_2", "DevsilonV", "my.mod-pack_2")]
    public void TryParse_ValidUrls(string url, string owner, string name)
    {
        Assert.True(RepoRef.TryParse(url, out var repo));
        Assert.NotNull(repo);
        Assert.Equal(owner, repo.Owner);
        Assert.Equal(name, repo.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("github.com/a/b")]
    [InlineData("https://gitlab.com/a/b")]
    [InlineData("https://github.com/a")]
    [InlineData("https://github.com/")]
    [InlineData("https://github.com/a b/c")]
    public void TryParse_InvalidUrls_ReturnsFalse(string? url)
    {
        Assert.False(RepoRef.TryParse(url, out var repo));
        Assert.Null(repo);
    }

    [Fact]
    public void Equality_IgnoresCase()
    {
        var upper = new RepoRef("A", "B");
        var lower = new RepoRef("a", "b");

        Assert.Equal(upper, lower);
        Assert.True(upper == lower);
        Assert.Equal(upper.GetHashCode(), lower.GetHashCode());
    }

    [Fact]
    public void ToString_KeepsCaseAsWritten()
    {
        Assert.Equal("DevsilonV/ModPacks", new RepoRef("DevsilonV", "ModPacks").ToString());
    }
}
