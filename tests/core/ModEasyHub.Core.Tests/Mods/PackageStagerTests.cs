using System.Security.Cryptography;
using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Mods;

public sealed class PackageStagerTests : IDisposable
{
    private readonly TempDir _temp = new();
    private readonly string _game;
    private readonly string _zip;

    public PackageStagerTests()
    {
        _game = _temp.File("Mewgenics");
        Directory.CreateDirectory(_game);
        _zip = _temp.File("Mewgenics.zip");
        Write("Mewgenics.exe", "game exe");
    }

    public void Dispose() => _temp.Dispose();

    /// <summary>Writes a file in the fake game folder.</summary>
    private void Write(string relative, string content)
    {
        var path = Path.Combine(_game, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    /// <summary>The player's existing BepInEx: their own plugin, configs, patchers, cache and log.</summary>
    private void GivePlayerBepInEx()
    {
        Write("winhttp.dll", "old loader");
        Write("BepInEx/core/BepInEx.dll", "old core");
        Write("BepInEx/plugins/PlayerMod.dll", "player plugin");
        Write("BepInEx/plugins/A.dll", "old A");
        Write("BepInEx/config/A.cfg", "player A settings");
        Write("BepInEx/config/Orphan.cfg", "config of a removed mod");
        Write("BepInEx/config/Sub/Nested.cfg", "player nested");
        Write("BepInEx/patchers/x.dll", "player patcher");
        Write("BepInEx/cache/chainloader.dat", "cache");
        Write("BepInEx/LogOutput.log", "log");
    }

    /// <summary>A valid package with core, plugin A, its config and a new config.</summary>
    private ZipBuilder Package() => new ZipBuilder()
        .Add("winhttp.dll", "new loader")
        .Add("doorstop_config.ini", "doorstop")
        .AddFolder("BepInEx/")
        .Add("BepInEx/core/BepInEx.dll", "new core")
        .Add("BepInEx/plugins/A.dll", "new A")
        .Add("BepInEx/config/A.cfg", "author A settings")
        .Add("BepInEx/config/B.cfg", "author B settings");

    private StagedPackage Stage(ZipBuilder zip)
    {
        zip.Save(_zip);
        return PackageStager.Stage(_zip, _game);
    }

    private static string Read(string folder, string relative) =>
        File.ReadAllText(Path.Combine(folder, relative));

    /// <summary>Relative path → content hash of every file, and every folder, outside the staging folder.</summary>
    private Dictionary<string, string> Snapshot()
    {
        var result = new Dictionary<string, string>();
        foreach (var path in Directory.EnumerateFileSystemEntries(_game, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(_game, path).Replace('\\', '/');
            if (relative.StartsWith(PackageStager.StagingFolderName, StringComparison.Ordinal))
                continue;
            result[relative] = Directory.Exists(path)
                ? "<folder>"
                : Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        }
        return result;
    }

    [Fact]
    public void Stage_ReturnsPathsInsideGameFolder()
    {
        var staged = Stage(Package());

        Assert.Equal(Path.Combine(_game, ".modeasy-staging"), staged.StagingPath);
        Assert.Equal(Path.Combine(staged.StagingPath, "BepInEx"), staged.BepInExPath);
        Assert.True(Directory.Exists(staged.BepInExPath));
    }

    [Fact]
    public void Stage_PluginsEqualZip()
    {
        GivePlayerBepInEx();

        var staged = Stage(Package());

        Assert.Equal("new A", Read(staged.BepInExPath, "plugins/A.dll"));
        Assert.False(File.Exists(Path.Combine(staged.BepInExPath, "plugins/PlayerMod.dll")));
        Assert.Equal("new core", Read(staged.BepInExPath, "core/BepInEx.dll"));
    }

    [Fact]
    public void Stage_ExistingConfigKeptFromPlayer()
    {
        GivePlayerBepInEx();

        var staged = Stage(Package());

        Assert.Equal("player A settings", Read(staged.BepInExPath, "config/A.cfg"));
    }

    [Fact]
    public void Stage_NewConfigFromZip()
    {
        GivePlayerBepInEx();

        var staged = Stage(Package());

        Assert.Equal("author B settings", Read(staged.BepInExPath, "config/B.cfg"));
    }

    [Fact]
    public void Stage_OrphanPlayerConfigKept()
    {
        GivePlayerBepInEx();

        var staged = Stage(Package());

        Assert.Equal("config of a removed mod", Read(staged.BepInExPath, "config/Orphan.cfg"));
        Assert.Equal("player nested", Read(staged.BepInExPath, "config/Sub/Nested.cfg"));
    }

    [Fact]
    public void Stage_PlayerPatchersAndCacheNotCarried()
    {
        GivePlayerBepInEx();

        var staged = Stage(Package());

        Assert.False(Directory.Exists(Path.Combine(staged.BepInExPath, "patchers")));
        Assert.False(Directory.Exists(Path.Combine(staged.BepInExPath, "cache")));
        Assert.False(File.Exists(Path.Combine(staged.BepInExPath, "LogOutput.log")));
    }

    [Fact]
    public void Stage_RootFilesExtractedToRootFolder()
    {
        var staged = Stage(Package());

        Assert.Equal(new[] { "doorstop_config.ini", "winhttp.dll" }, staged.RootFiles.OrderBy(f => f, StringComparer.Ordinal));
        var root = Path.Combine(staged.StagingPath, "root");
        Assert.Equal("new loader", Read(root, "winhttp.dll"));
        Assert.Equal("doorstop", Read(root, "doorstop_config.ini"));
        Assert.False(File.Exists(Path.Combine(staged.BepInExPath, "winhttp.dll")));
    }

    [Fact]
    public void Stage_NoRootFiles_EmptyListAndRootFolderExists()
    {
        var staged = Stage(new ZipBuilder().Add("BepInEx/core/BepInEx.dll", "core"));

        Assert.Empty(staged.RootFiles);
        Assert.True(Directory.Exists(Path.Combine(staged.StagingPath, "root")));
    }

    [Fact]
    public void Stage_BackslashNames_ExtractedAsFolders()
    {
        var staged = Stage(new ZipBuilder()
            .Add(@"BepInEx\core\BepInEx.dll", "core")
            .Add(@"BepInEx\plugins\A.dll", "A"));

        Assert.Equal("core", Read(staged.BepInExPath, "core/BepInEx.dll"));
        Assert.Equal("A", Read(staged.BepInExPath, "plugins/A.dll"));
    }

    [Fact]
    public void Stage_EmptyFolderInZip_Created()
    {
        var staged = Stage(Package().AddFolder("BepInEx/patchers/"));

        Assert.True(Directory.Exists(Path.Combine(staged.BepInExPath, "patchers")));
    }

    [Fact]
    public void Stage_NoExistingBepInEx_Works()
    {
        var staged = Stage(Package());

        Assert.Equal("author A settings", Read(staged.BepInExPath, "config/A.cfg"));
        Assert.Equal("author B settings", Read(staged.BepInExPath, "config/B.cfg"));
        Assert.Equal("new A", Read(staged.BepInExPath, "plugins/A.dll"));
    }

    [Fact]
    public void Stage_PreviousStagingDeleted()
    {
        Write(".modeasy-staging/BepInEx/plugins/Leftover.dll", "from an interrupted update");
        Write(".modeasy-staging/root/libdoorstop.so", "leftover root file");

        var staged = Stage(Package());

        Assert.False(File.Exists(Path.Combine(staged.BepInExPath, "plugins/Leftover.dll")));
        Assert.False(File.Exists(Path.Combine(staged.StagingPath, "root/libdoorstop.so")));
        Assert.DoesNotContain("libdoorstop.so", staged.RootFiles);
    }

    [Fact]
    public void Stage_GameFolderUnchanged()
    {
        GivePlayerBepInEx();
        var before = Snapshot();

        Stage(Package());

        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void Stage_OnlyCreatesStagingFolderInGame()
    {
        var before = Directory.EnumerateFileSystemEntries(_game).Select(Path.GetFileName).ToHashSet();

        Stage(Package());

        var after = Directory.EnumerateFileSystemEntries(_game).Select(Path.GetFileName).ToHashSet();
        after.ExceptWith(before);
        Assert.Equal(new[] { ".modeasy-staging" }, after);
    }

    [Fact]
    public void Stage_UnsafeEntry_ThrowsAndWritesNothingOutsideStaging()
    {
        var zip = Package().Add("BepInEx/../../Escaped.dll", "evil");

        Assert.Throws<InvalidOperationException>(() => Stage(zip));
        Assert.False(File.Exists(_temp.File("Escaped.dll")));
        Assert.False(File.Exists(Path.Combine(_game, "Escaped.dll")));
    }
}
