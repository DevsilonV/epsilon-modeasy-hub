using System.IO.Compression;
using System.Text;

namespace ModEasyHub.Core.Tests.TestDoubles;

/// <summary>
/// Builds a zip with entries named exactly as given (no normalization), so tests can create
/// the odd zips that real tools produce: backslashes, "..", absolute paths, symbolic links.
/// </summary>
public sealed class ZipBuilder
{
    /// <summary>Unix mode of a symbolic link (S_IFLNK | 0777) in the high 16 bits.</summary>
    public const int SymlinkAttributes = unchecked((int)(0xA1FFu << 16));

    private readonly List<(string Name, byte[] Data, bool IsSymlink)> _entries = new();

    public ZipBuilder Add(string name, byte[] data)
    {
        _entries.Add((name, data, false));
        return this;
    }

    public ZipBuilder Add(string name, string text = "x") => Add(name, Encoding.UTF8.GetBytes(text));

    /// <summary>A folder entry: the name should end in "/".</summary>
    public ZipBuilder AddFolder(string name) => Add(name, Array.Empty<byte>());

    /// <summary>A symbolic link entry pointing at <paramref name="target"/>.</summary>
    public ZipBuilder AddSymlink(string name, string target)
    {
        _entries.Add((name, Encoding.UTF8.GetBytes(target), true));
        return this;
    }

    public string Save(string path)
    {
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, data, isSymlink) in _entries)
        {
            var entry = archive.CreateEntry(name);
            if (isSymlink)
                entry.ExternalAttributes = SymlinkAttributes;
            using var stream = entry.Open();
            stream.Write(data);
        }
        return path;
    }
}
