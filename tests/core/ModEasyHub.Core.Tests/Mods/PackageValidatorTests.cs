using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Mods;

public sealed class PackageValidatorTests : IDisposable
{
    private readonly TempDir _temp = new();

    public void Dispose() => _temp.Dispose();

    /// <summary>The smallest valid package: just BepInEx/core.</summary>
    private static ZipBuilder MinimalPackage() =>
        new ZipBuilder().Add("BepInEx/core/BepInEx.dll");

    private string Save(ZipBuilder zip) => zip.Save(_temp.File("Mewgenics.zip"));

    /// <summary>Names as stored, to prove ZipBuilder does not normalize backslashes behind our back.</summary>
    private static List<string> EntryNames(string zipPath)
    {
        using var archive = System.IO.Compression.ZipFile.OpenRead(zipPath);
        return archive.Entries.Select(e => e.FullName).ToList();
    }

    [Fact]
    public void Valid_FullBepInExPackage()
    {
        var zip = new ZipBuilder()
            .Add("winhttp.dll", new byte[100])
            .Add("doorstop_config.ini", new byte[20])
            .AddFolder("BepInEx/")
            .AddFolder("BepInEx/core/")
            .Add("BepInEx/core/BepInEx.dll", new byte[300])
            .Add("BepInEx/plugins/A.dll", new byte[50])
            .Add("BepInEx/config/A.cfg", new byte[7]);

        var result = PackageValidator.Validate(Save(zip));

        Assert.True(result.IsValid);
        Assert.Null(result.Problem);
        Assert.Null(result.Entry);
        Assert.Equal(477, result.UncompressedBytes);
    }

    [Fact]
    public void EveryWhitelistedRootFile_IsValid()
    {
        var zip = MinimalPackage();
        foreach (var name in PackageValidator.RootWhitelist)
            zip.Add(name);

        var result = PackageValidator.Validate(Save(zip));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void DotDot_IsUnsafe()
    {
        var zip = MinimalPackage().Add("BepInEx/../../evil.dll");

        var result = PackageValidator.Validate(Save(zip));

        Assert.False(result.IsValid);
        Assert.Equal(PackageProblem.UnsafePath, result.Problem);
        Assert.Equal("BepInEx/../../evil.dll", result.Entry);
    }

    [Fact]
    public void BackslashDotDot_IsUnsafe()
    {
        var path = Save(MinimalPackage().Add(@"BepInEx\..\..\x.dll"));
        Assert.Contains(@"BepInEx\..\..\x.dll", EntryNames(path));

        var result = PackageValidator.Validate(path);

        Assert.Equal(PackageProblem.UnsafePath, result.Problem);
    }

    [Fact]
    public void Backslashes_LegitPackage_IsValid()
    {
        var zip = new ZipBuilder()
            .Add(@"BepInEx\core\BepInEx.dll")
            .Add(@"BepInEx\plugins\A.dll")
            .Add("winhttp.dll");

        var result = PackageValidator.Validate(Save(zip));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("/etc/evil.dll")]
    [InlineData(@"C:\Windows\evil.dll")]
    [InlineData("C:/Windows/evil.dll")]
    [InlineData("C:evil.dll")]
    [InlineData(@"\\server\share\evil.dll")]
    public void AbsolutePath_IsUnsafe(string name)
    {
        var zip = MinimalPackage().Add(name);

        var result = PackageValidator.Validate(Save(zip));

        Assert.Equal(PackageProblem.UnsafePath, result.Problem);
        Assert.Equal(name, result.Entry);
    }

    [Fact]
    public void Symlink_IsUnsafe()
    {
        var zip = MinimalPackage().AddSymlink("BepInEx/plugins/link.dll", "/etc/passwd");

        var result = PackageValidator.Validate(Save(zip));

        Assert.Equal(PackageProblem.UnsafePath, result.Problem);
        Assert.Equal("BepInEx/plugins/link.dll", result.Entry);
    }

    [Fact]
    public void UnsafeFolderEntry_IsUnsafe()
    {
        var zip = MinimalPackage().AddFolder("BepInEx/../../outside/");

        var result = PackageValidator.Validate(Save(zip));

        Assert.Equal(PackageProblem.UnsafePath, result.Problem);
    }

    [Fact]
    public void WrappedInFolder_Detected()
    {
        var zip = new ZipBuilder()
            .AddFolder("Mewgenics/")
            .Add("Mewgenics/winhttp.dll")
            .Add("Mewgenics/BepInEx/core/BepInEx.dll")
            .Add("Mewgenics/BepInEx/plugins/A.dll");

        var result = PackageValidator.Validate(Save(zip));

        Assert.Equal(PackageProblem.WrappedInFolder, result.Problem);
        Assert.Equal("Mewgenics", result.Entry);
    }

    [Fact]
    public void WrappedInFolder_WithBackslashes_Detected()
    {
        var zip = new ZipBuilder()
            .Add(@"Mewgenics\BepInEx\core\BepInEx.dll")
            .Add(@"Mewgenics\BepInEx\plugins\A.dll");

        var result = PackageValidator.Validate(Save(zip));

        Assert.Equal(PackageProblem.WrappedInFolder, result.Problem);
    }

    [Fact]
    public void FolderWithoutBepInEx_IsFileNotAllowedNotWrapped()
    {
        var zip = new ZipBuilder().Add("Stuff/plugins/A.dll");

        var result = PackageValidator.Validate(Save(zip));

        Assert.Equal(PackageProblem.FileNotAllowed, result.Problem);
        Assert.Equal("Stuff/plugins/A.dll", result.Entry);
    }

    [Fact]
    public void UnknownRootFile_FileNotAllowedWithEntry()
    {
        var zip = MinimalPackage().Add("readme.txt");

        var result = PackageValidator.Validate(Save(zip));

        Assert.Equal(PackageProblem.FileNotAllowed, result.Problem);
        Assert.Equal("readme.txt", result.Entry);
    }

    [Fact]
    public void FileInOtherRootFolder_FileNotAllowed()
    {
        var zip = MinimalPackage().Add("Mewgenics_Data/Managed/Assembly-CSharp.dll");

        var result = PackageValidator.Validate(Save(zip));

        Assert.Equal(PackageProblem.FileNotAllowed, result.Problem);
        Assert.Equal("Mewgenics_Data/Managed/Assembly-CSharp.dll", result.Entry);
    }

    [Fact]
    public void NoCore_MissingBepInExCore()
    {
        var zip = new ZipBuilder()
            .Add("winhttp.dll")
            .Add("BepInEx/plugins/A.dll");

        var result = PackageValidator.Validate(Save(zip));

        Assert.Equal(PackageProblem.MissingBepInExCore, result.Problem);
    }

    [Fact]
    public void EmptyCoreFolder_MissingBepInExCore()
    {
        var zip = new ZipBuilder()
            .AddFolder("BepInEx/core/")
            .Add("BepInEx/plugins/A.dll");

        var result = PackageValidator.Validate(Save(zip));

        Assert.Equal(PackageProblem.MissingBepInExCore, result.Problem);
    }

    [Fact]
    public void NotAZip()
    {
        var path = _temp.File("Mewgenics.zip");
        File.WriteAllText(path, "this is not a zip file");

        var result = PackageValidator.Validate(path);

        Assert.Equal(PackageProblem.NotAZip, result.Problem);
        Assert.Equal(0, result.UncompressedBytes);
    }

    [Fact]
    public void EmptyFile_NotAZip()
    {
        var path = _temp.File("Mewgenics.zip");
        File.WriteAllBytes(path, Array.Empty<byte>());

        var result = PackageValidator.Validate(path);

        Assert.Equal(PackageProblem.NotAZip, result.Problem);
    }

    [Fact]
    public void TooLarge()
    {
        var zip = new ZipBuilder()
            .Add("BepInEx/core/BepInEx.dll", new byte[600])
            .Add("BepInEx/plugins/A.dll", new byte[500]);

        var result = PackageValidator.Validate(Save(zip), maxUncompressedBytes: 1000);

        Assert.Equal(PackageProblem.TooLarge, result.Problem);
        Assert.Equal(1100, result.UncompressedBytes);
    }

    [Fact]
    public void ExactlyAtLimit_IsValid()
    {
        var zip = new ZipBuilder().Add("BepInEx/core/BepInEx.dll", new byte[1000]);

        var result = PackageValidator.Validate(Save(zip), maxUncompressedBytes: 1000);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void MaxUncompressedBytes_IsTwoGiB()
    {
        Assert.Equal(2L * 1024 * 1024 * 1024, PackageValidator.MaxUncompressedBytes);
    }
}
