using System.Buffers.Binary;
using ModEasyHub.Core.Icons;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Icons;

public sealed class ExeIconReaderTests
{
    private static byte[]? Read(byte[] exe) => ExeIconReader.TryReadLargestIcon(new MemoryStream(exe));

    [Fact]
    public void PngIcon_ReturnsPngBytesAsIs()
    {
        var exe = PeTestFile.WithIcons([new IconSpec(256, 32, PeTestFile.Png(256))]);

        Assert.Equal(PeTestFile.Png(256), Read(exe));
    }

    [Fact]
    public void DibIcon_ReturnsSingleImageIco()
    {
        var dib = PeTestFile.Dib(48);
        var exe = PeTestFile.WithIcons([new IconSpec(48, 32, dib)]);

        var result = Read(exe);

        Assert.NotNull(result);
        Assert.Equal(new byte[] { 0, 0, 1, 0, 1, 0 }, result[..6]);
        Assert.Equal(22u, BinaryPrimitives.ReadUInt32LittleEndian(result.AsSpan(18)));
        Assert.Equal(22 + dib.Length, result.Length);
        Assert.Equal(dib, result[22..]);
    }

    [Fact]
    public void SeveralIcons_PicksTheLargest()
    {
        var exe = PeTestFile.WithIcons(
        [
            new IconSpec(16, 32, PeTestFile.Dib(16)),
            new IconSpec(256, 32, PeTestFile.Png(256)),
            new IconSpec(48, 32, PeTestFile.Dib(48)),
        ]);

        Assert.Equal(PeTestFile.Png(256), Read(exe));
    }

    [Fact]
    public void SameWidth_PrefersMoreBitsPerPixel()
    {
        var dib32 = PeTestFile.Dib(48, 32);
        var exe = PeTestFile.WithIcons(
        [
            new IconSpec(48, 8, PeTestFile.Dib(48, 8)),
            new IconSpec(48, 32, dib32),
        ]);

        var result = Read(exe);

        Assert.NotNull(result);
        Assert.Equal(dib32, result[22..]);
    }

    [Fact]
    public void Pe32_IsSupported()
    {
        var exe = PeTestFile.WithIcons([new IconSpec(256, 32, PeTestFile.Png(256))], pe32: true);

        Assert.Equal(PeTestFile.Png(256), Read(exe));
    }

    [Fact]
    public void NoResources_ReturnsNull()
    {
        Assert.Null(Read(PeTestFile.WithoutResources()));
    }

    [Fact]
    public void NoGroupIcon_ReturnsNull()
    {
        Assert.Null(Read(PeTestFile.WithoutGroupIcon()));
    }

    [Fact]
    public void NotAPeFile_ReturnsNull()
    {
        var garbage = new byte[512];
        new Random(1).NextBytes(garbage);
        garbage[0] = (byte)'M';
        garbage[1] = (byte)'Z';

        Assert.Null(Read(garbage));
        Assert.Null(Read([]));
    }

    [Fact]
    public void TruncatedAtAnyPoint_ReturnsNullWithoutThrowing()
    {
        var valid = PeTestFile.WithIcons([new IconSpec(256, 32, PeTestFile.Png(256))]);

        foreach (var n in new[] { 0, 1, 2, 0x3C, 0x40, 0x80, 0x100, valid.Length - 1 })
            Assert.Null(Read(valid.Take(n).ToArray()));
    }

    [Fact]
    public void IconLargerThanFile_ReturnsNull()
    {
        Assert.Null(Read(PeTestFile.WithOversizedIconEntry()));
    }

    [Fact]
    public void CyclicResourceDirectory_TerminatesWithNull()
    {
        Assert.Null(Read(PeTestFile.WithCyclicResourceDirectory()));
    }

    [Fact]
    public void LargeExe_DoesNotReadTheWholeFile()
    {
        var exe = PeTestFile.WithIcons([new IconSpec(256, 32, PeTestFile.Png(256))], paddingBytes: 8 * 1024 * 1024);
        var stream = new CountingStream(new MemoryStream(exe));

        var result = ExeIconReader.TryReadLargestIcon(stream);

        Assert.NotNull(result);
        Assert.True(stream.BytesRead < 1024 * 1024, $"Read {stream.BytesRead} bytes");
    }
}
