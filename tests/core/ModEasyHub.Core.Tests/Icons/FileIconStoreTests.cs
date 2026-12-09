using ModEasyHub.Core.Icons;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Icons;

public sealed class FileIconStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "modeasyhub-tests-" + Guid.NewGuid().ToString("N"), "icons");

    private FileIconStore Store() => new(_dir);

    private static readonly byte[] PngBytes = PeTestFile.Png(32);
    private static readonly byte[] IcoBytes = [0, 0, 1, 0, 1, 0, 9, 9, 9];

    public void Dispose()
    {
        var parent = Path.GetDirectoryName(_dir)!;
        if (Directory.Exists(parent)) Directory.Delete(parent, recursive: true);
    }

    [Fact]
    public void Save_PngBytes_WritesPngFile_AndGetPathReturnsIt()
    {
        var id = Guid.NewGuid();

        Store().Save(id, PngBytes);

        var path = Store().GetPath(id);
        Assert.Equal(Path.Combine(_dir, id + ".png"), path);
        Assert.Equal(PngBytes, File.ReadAllBytes(path!));
    }

    [Fact]
    public void Save_NonPngBytes_WritesIcoFile()
    {
        var id = Guid.NewGuid();

        Store().Save(id, IcoBytes);

        Assert.Equal(Path.Combine(_dir, id + ".ico"), Store().GetPath(id));
    }

    [Fact]
    public void Save_Overwrites_AndRemovesTheOtherExtension()
    {
        var id = Guid.NewGuid();
        Store().Save(id, PngBytes);

        Store().Save(id, IcoBytes);

        Assert.False(File.Exists(Path.Combine(_dir, id + ".png")));
        Assert.Equal(IcoBytes, File.ReadAllBytes(Store().GetPath(id)!));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void Save_CreatesDirectoryWhenMissing()
    {
        Assert.False(Directory.Exists(_dir));

        Store().Save(Guid.NewGuid(), PngBytes);

        Assert.True(Directory.Exists(_dir));
    }

    [Fact]
    public void GetPath_NothingSaved_ReturnsNull()
    {
        Assert.Null(Store().GetPath(Guid.NewGuid()));
    }

    [Fact]
    public void Delete_RemovesTheIcon_AndIsIdempotent()
    {
        var id = Guid.NewGuid();
        Store().Save(id, PngBytes);

        Store().Delete(id);
        Store().Delete(id);

        Assert.Null(Store().GetPath(id));
    }

    [Fact]
    public void Delete_DoesNotTouchOtherGamesIcons()
    {
        var deleted = Guid.NewGuid();
        var kept = Guid.NewGuid();
        Store().Save(deleted, PngBytes);
        Store().Save(kept, IcoBytes);

        Store().Delete(deleted);

        Assert.NotNull(Store().GetPath(kept));
    }

    [Fact]
    public void ListIds_ReturnsOnlyGuidNamedImages()
    {
        var png = Guid.NewGuid();
        var ico = Guid.NewGuid();
        Store().Save(png, PngBytes);
        Store().Save(ico, IcoBytes);
        File.WriteAllBytes(Path.Combine(_dir, Guid.NewGuid() + ".png.tmp"), PngBytes);
        File.WriteAllText(Path.Combine(_dir, "notes.txt"), "x");
        File.WriteAllBytes(Path.Combine(_dir, "abc.png"), PngBytes);

        Assert.Equal(new[] { png, ico }.Order(), Store().ListIds().Order());
    }

    [Fact]
    public void ListIds_DirectoryMissing_ReturnsEmpty()
    {
        Assert.Empty(Store().ListIds());
    }
}
