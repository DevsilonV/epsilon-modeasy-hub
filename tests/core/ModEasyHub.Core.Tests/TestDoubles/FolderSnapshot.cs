using System.Security.Cryptography;

namespace ModEasyHub.Core.Tests.TestDoubles;

public static class FolderSnapshot
{
    /// <summary>
    /// Relative path ("/" separators) → content hash of every file and "&lt;folder&gt;" for every folder,
    /// skipping anything whose relative path starts with one of <paramref name="excludePrefixes"/>.
    /// </summary>
    public static Dictionary<string, string> Take(string folder, params string[] excludePrefixes)
    {
        var result = new Dictionary<string, string>();
        foreach (var path in Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(folder, path).Replace('\\', '/');
            if (excludePrefixes.Any(p => relative.StartsWith(p, StringComparison.Ordinal)))
                continue;
            result[relative] = Directory.Exists(path)
                ? "<folder>"
                : Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        }
        return result;
    }
}
