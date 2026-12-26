using System.IO.Compression;

namespace ModEasyHub.Core.Inspection;

/// <summary>
/// Finds the BepInEx mods of a game or of a package. Only reads: the .dll files are never loaded,
/// run or extracted.
/// </summary>
public static class ModScanner
{
    private const string PluginsPrefix = "BepInEx/plugins/";

    /// <summary>A bigger .dll inside a zip is not read into memory: it is reported as unreadable.</summary>
    private const long MaxDllBytes = 200L * 1024 * 1024;

    /// <summary>Like BepInEx, looks in every subfolder. The depth limit stops loops of symbolic links.</summary>
    private static readonly EnumerationOptions AllDlls = new()
    {
        RecurseSubdirectories = true,
        MaxRecursionDepth = 16,
        MatchCasing = MatchCasing.CaseInsensitive,
        AttributesToSkip = 0
    };

    /// <summary>The mods in a plugins/ folder. Empty if the folder does not exist.</summary>
    public static ModScan ScanFolder(string pluginsPath)
    {
        if (!Directory.Exists(pluginsPath))
            return new ModScan([], []);

        return Scan(Directory.EnumerateFiles(pluginsPath, "*.dll", AllDlls).Select(path => (
            Path.GetRelativePath(pluginsPath, path).Replace('\\', '/'),
            (Func<Stream>)(() => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))));
    }

    /// <summary>The mods in the BepInEx/plugins/ of a package that <c>PackageValidator</c> already accepted.</summary>
    /// <exception cref="InvalidDataException">It is not a zip.</exception>
    public static ModScan ScanZip(string zipPath)
    {
        using var archive = ZipFile.OpenRead(zipPath);
        return Scan(
            from entry in archive.Entries
            let name = entry.FullName.Replace('\\', '/')
            where name.StartsWith(PluginsPrefix, StringComparison.Ordinal)
                && name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
            select (name[PluginsPrefix.Length..], (Func<Stream>)(() => ReadToMemory(entry))));
    }

    /// <summary>
    /// When the mods in a plugins/ folder last changed (local time). It also looks at the folders: a .dll from a zip
    /// keeps its old date, and a removed one leaves no other trace. Null if there is no folder or it cannot be read.
    /// </summary>
    public static DateTime? LastChange(string pluginsPath)
    {
        if (!Directory.Exists(pluginsPath))
            return null;

        try
        {
            return Directory.EnumerateDirectories(pluginsPath, "*", AllDlls)
                .Select(Directory.GetLastWriteTime)
                .Concat(Directory.EnumerateFiles(pluginsPath, "*.dll", AllDlls).Select(File.GetLastWriteTime))
                .Append(Directory.GetLastWriteTime(pluginsPath))
                .Max();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static ModScan Scan(IEnumerable<(string File, Func<Stream> Open)> dlls)
    {
        var mods = new List<InspectedMod>();
        var unreadable = new List<string>();
        foreach (var (file, open) in dlls.OrderBy(d => d.File, StringComparer.Ordinal))
        {
            try
            {
                using var stream = open();
                mods.AddRange(ModAssemblyReader.Read(stream, file));
            }
            catch (Exception e) when (AssemblyFile.IsReadError(e))
            {
                unreadable.Add(file);
            }
        }
        return new ModScan(mods, unreadable);
    }

    /// <summary>The metadata reader needs to jump around, and a zip entry can only be read in order.</summary>
    private static MemoryStream ReadToMemory(ZipArchiveEntry entry)
    {
        if (entry.Length > MaxDllBytes)
            throw new InvalidDataException("The .dll is too big.");

        var memory = new MemoryStream();
        using var stream = entry.Open();
        stream.CopyTo(memory);
        memory.Position = 0;
        return memory;
    }
}
