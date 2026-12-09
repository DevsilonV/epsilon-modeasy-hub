using ModEasyHub.Core.IO;

namespace ModEasyHub.Core.Tests.IO;

public sealed class PhysicalFileSystemTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "modeasyhub-tests-" + Guid.NewGuid().ToString("N"));

    public PhysicalFileSystemTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private string WriteFile(byte[] content)
    {
        var path = Path.Combine(_dir, "Game.exe");
        File.WriteAllBytes(path, content);
        return path;
    }

    [Fact]
    public void OpenRead_ExistingFile_ReturnsItsContent()
    {
        var path = WriteFile([1, 2, 3]);

        using var stream = new PhysicalFileSystem().OpenRead(path);
        var copy = new MemoryStream();
        stream.CopyTo(copy);

        Assert.Equal(new byte[] { 1, 2, 3 }, copy.ToArray());
    }

    [Fact]
    public void OpenRead_MissingFile_ThrowsFileNotFoundException()
    {
        Assert.Throws<FileNotFoundException>(() => new PhysicalFileSystem().OpenRead(Path.Combine(_dir, "missing.exe")));
    }

    [Fact]
    public void OpenRead_DoesNotLockFileAgainstOtherReaders()
    {
        var path = WriteFile([1]);
        var fs = new PhysicalFileSystem();

        using var first = fs.OpenRead(path);
        using var second = fs.OpenRead(path);

        Assert.True(second.CanRead);
    }
}
