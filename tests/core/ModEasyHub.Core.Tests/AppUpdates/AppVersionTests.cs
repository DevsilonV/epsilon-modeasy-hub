using ModEasyHub.Core.AppUpdates;

namespace ModEasyHub.Core.Tests.AppUpdates;

public class AppVersionTests
{
    [Theory]
    [InlineData("0.3.0", 0, 3, 0)]
    [InlineData("v0.3.0", 0, 3, 0)]
    [InlineData("V1.20.300", 1, 20, 300)]
    public void TryParse_ValidVersion(string text, int major, int minor, int patch)
    {
        Assert.True(AppVersion.TryParse(text, out var version));
        Assert.Equal(new AppVersion(major, minor, patch), version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0.3")]
    [InlineData("0.3.0.1")]
    [InlineData("0.3.0-beta")]
    [InlineData("0.0.0-dev")]
    [InlineData(" 0.3.0")]
    [InlineData("v-1.0.0")]
    [InlineData("vv0.3.0")]
    [InlineData("abc")]
    [InlineData("99999999999.0.0")]
    public void TryParse_Invalid_ReturnsFalse(string? text)
    {
        Assert.False(AppVersion.TryParse(text, out var version));
        Assert.Null(version);
    }

    [Fact]
    public void CompareTo_UsesNumbersNotText() =>
        Assert.True(new AppVersion(0, 10, 0).CompareTo(new AppVersion(0, 9, 0)) > 0);

    [Fact]
    public void CompareTo_Equal_IsZero() =>
        Assert.Equal(0, new AppVersion(1, 2, 3).CompareTo(new AppVersion(1, 2, 3)));

    [Fact]
    public void CompareTo_MajorWinsOverMinor() =>
        Assert.True(new AppVersion(1, 0, 0).CompareTo(new AppVersion(0, 99, 99)) > 0);

    [Fact]
    public void CompareTo_PatchDecidesWhenTheRestIsEqual() =>
        Assert.True(new AppVersion(0, 3, 0).CompareTo(new AppVersion(0, 3, 1)) < 0);

    [Fact]
    public void ToString_IsWithoutV() => Assert.Equal("0.3.0", new AppVersion(0, 3, 0).ToString());

    [Fact]
    public void FromInformationalVersion_StripsCommitSuffix() =>
        Assert.Equal(new AppVersion(0, 3, 0), AppVersion.FromInformationalVersion("0.3.0+abc123"));

    [Fact]
    public void FromInformationalVersion_PlainVersion() =>
        Assert.Equal(new AppVersion(0, 3, 0), AppVersion.FromInformationalVersion("0.3.0"));

    [Theory]
    [InlineData(null)]
    [InlineData("0.0.0-dev")]
    [InlineData("0.0.0-dev+abc123")]
    [InlineData("garbage")]
    public void FromInformationalVersion_DevOrUnknown_IsNull(string? info) =>
        Assert.Null(AppVersion.FromInformationalVersion(info));
}
