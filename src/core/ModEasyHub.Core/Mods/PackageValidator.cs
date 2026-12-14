using System.IO.Compression;

namespace ModEasyHub.Core.Mods;

/// <summary>Why a mod package was rejected.</summary>
public enum PackageProblem
{
    /// <summary>The file does not open as a zip.</summary>
    NotAZip,

    /// <summary>An entry is an absolute path, has a ".." segment or is a symbolic link.</summary>
    UnsafePath,

    /// <summary>The author zipped the folder that holds BepInEx/ instead of its contents.</summary>
    WrappedInFolder,

    /// <summary>A file outside BepInEx/ that is not in the root whitelist.</summary>
    FileNotAllowed,

    /// <summary>No file under BepInEx/core/: it is not a whole BepInEx.</summary>
    MissingBepInExCore,

    /// <summary>The uncompressed size is over <see cref="PackageValidator.MaxUncompressedBytes"/>.</summary>
    TooLarge
}

/// <param name="Problem">Why it was rejected, or null if it is valid.</param>
/// <param name="Entry">
/// The offending entry as written in the zip (UnsafePath, FileNotAllowed), or the wrapping
/// folder (WrappedInFolder). Null otherwise.
/// </param>
/// <param name="UncompressedBytes">Sum of the entries' uncompressed sizes (0 if it is not a zip).</param>
public sealed record PackageValidation(PackageProblem? Problem, string? Entry, long UncompressedBytes)
{
    public bool IsValid => Problem is null;
}

/// <summary>
/// Checks a downloaded mod package before anything is extracted. Only reads the zip's
/// central directory: never extracts and never touches the game folder.
/// </summary>
public static class PackageValidator
{
    public const long MaxUncompressedBytes = 2L * 1024 * 1024 * 1024;

    private const string BepInExPrefix = "BepInEx/";
    private const string CorePrefix = "BepInEx/core/";

    /// <summary>Unix file type bits of a symbolic link (S_IFLNK), in the high 16 bits of ExternalAttributes.</summary>
    private const int UnixFileTypeMask = 0xF000;
    private const int UnixSymlink = 0xA000;

    /// <summary>Root files of the BepInEx 5 loader (Doorstop) that a package may bring. Case-sensitive.</summary>
    public static readonly IReadOnlySet<string> RootWhitelist = new HashSet<string>(StringComparer.Ordinal)
    {
        "winhttp.dll",
        "doorstop_config.ini",
        ".doorstop_version",
        "run_bepinex.sh",
        "libdoorstop.so"
    };

    public static PackageValidation Validate(string zipPath) => Validate(zipPath, MaxUncompressedBytes);

    /// <summary>Same as <see cref="Validate(string)"/> with a custom size limit, so tests need not build 2 GiB.</summary>
    internal static PackageValidation Validate(string zipPath, long maxUncompressedBytes)
    {
        List<(string Original, string Name, bool IsFolder, bool IsSymlink)> entries;
        long totalBytes = 0;
        try
        {
            using var archive = ZipFile.OpenRead(zipPath);
            entries = new List<(string, string, bool, bool)>(archive.Entries.Count);
            foreach (var entry in archive.Entries)
            {
                var name = entry.FullName.Replace('\\', '/');
                var isSymlink = ((entry.ExternalAttributes >> 16) & UnixFileTypeMask) == UnixSymlink;
                entries.Add((entry.FullName, name, name.EndsWith('/'), isSymlink));
                totalBytes += entry.Length;
            }
        }
        catch (InvalidDataException)
        {
            return new PackageValidation(PackageProblem.NotAZip, null, 0);
        }

        PackageValidation Fail(PackageProblem problem, string? entry) => new(problem, entry, totalBytes);

        // 1. Safety first, for every entry (folders included).
        foreach (var e in entries)
        {
            if (e.IsSymlink || IsAbsolute(e.Name) || e.Name.Split('/').Contains(".."))
                return Fail(PackageProblem.UnsafePath, e.Original);
        }

        // 3. Wrapped in a folder: checked before the per-entry rule so the author gets the real cause.
        var wrapper = FindWrappingFolder(entries.Select(e => e.Name).ToList());
        if (wrapper is not null)
            return Fail(PackageProblem.WrappedInFolder, wrapper);

        // 2. Only BepInEx/ and whitelisted root files. Folder entries were only checked for safety.
        foreach (var e in entries)
        {
            if (e.IsFolder || e.Name.StartsWith(BepInExPrefix, StringComparison.Ordinal))
                continue;
            if (!e.Name.Contains('/') && RootWhitelist.Contains(e.Name))
                continue;
            return Fail(PackageProblem.FileNotAllowed, e.Original);
        }

        // 4. A whole BepInEx has files in core/.
        if (!entries.Any(e => !e.IsFolder && e.Name.StartsWith(CorePrefix, StringComparison.Ordinal)))
            return Fail(PackageProblem.MissingBepInExCore, null);

        // 5. Size.
        if (totalBytes > maxUncompressedBytes)
            return Fail(PackageProblem.TooLarge, null);

        return new PackageValidation(null, null, totalBytes);
    }

    /// <summary>"/x", "\\server\x" (already "//server/x"), "C:x" or "C:/x".</summary>
    private static bool IsAbsolute(string name) =>
        name.StartsWith('/') ||
        (name.Length >= 2 && char.IsAsciiLetter(name[0]) && name[1] == ':');

    /// <summary>
    /// The folder every entry hangs from, if no entry is under BepInEx/ but that folder has a
    /// BepInEx/ inside. Null otherwise.
    /// </summary>
    private static string? FindWrappingFolder(IReadOnlyList<string> names)
    {
        if (names.Count == 0 || names.Any(n => n.StartsWith(BepInExPrefix, StringComparison.Ordinal)))
            return null;

        var slash = names[0].IndexOf('/');
        if (slash <= 0)
            return null;
        var folder = names[0][..(slash + 1)];

        if (!names.All(n => n.StartsWith(folder, StringComparison.Ordinal)))
            return null;
        if (!names.Any(n => n.StartsWith(folder + BepInExPrefix, StringComparison.Ordinal)))
            return null;

        return folder.TrimEnd('/');
    }
}
