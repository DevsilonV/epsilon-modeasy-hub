using System.IO.Compression;

namespace ModEasyHub.Core.Mods;

/// <param name="StagingPath">The working folder, <c>&lt;game&gt;/.modeasy-staging</c>.</param>
/// <param name="BepInExPath">The final BepInEx folder, ready to replace the game's: <c>&lt;staging&gt;/BepInEx</c>.</param>
/// <param name="RootFiles">Names of the root files the zip brings, already extracted to <c>&lt;staging&gt;/root/</c>.</param>
public sealed record StagedPackage(string StagingPath, string BepInExPath, IReadOnlyList<string> RootFiles);

/// <summary>
/// Builds the final BepInEx folder of an update inside <c>&lt;game&gt;/.modeasy-staging</c>:
/// the zip's BepInEx with the player's configs on top. Never touches anything else in the game
/// folder. Disk errors come out as <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/>.
/// </summary>
public static class PackageStager
{
    public const string StagingFolderName = ".modeasy-staging";

    private const string BepInExFolderName = "BepInEx";
    private const string RootFolderName = "root";
    private const string BepInExPrefix = BepInExFolderName + "/";

    /// <summary>
    /// Stages a package that <see cref="PackageValidator"/> accepted. A zip it would reject
    /// (unsafe path) throws <see cref="InvalidOperationException"/> before anything escapes the staging folder.
    /// </summary>
    public static StagedPackage Stage(string zipPath, string gameFolder)
    {
        var stagingPath = Path.Combine(gameFolder, StagingFolderName);
        var bepInExPath = Path.Combine(stagingPath, BepInExFolderName);
        var rootPath = Path.Combine(stagingPath, RootFolderName);

        if (Directory.Exists(stagingPath))
            Directory.Delete(stagingPath, recursive: true);

        Directory.CreateDirectory(stagingPath);
        if (OperatingSystem.IsWindows())
            File.SetAttributes(stagingPath, File.GetAttributes(stagingPath) | FileAttributes.Hidden);
        Directory.CreateDirectory(bepInExPath);
        Directory.CreateDirectory(rootPath);

        var rootFiles = ExtractZip(zipPath, bepInExPath, rootPath);
        CopyPlayerConfigs(Path.Combine(gameFolder, BepInExFolderName, "config"), Path.Combine(bepInExPath, "config"));

        return new StagedPackage(stagingPath, bepInExPath, rootFiles);
    }

    /// <summary>BepInEx/** goes to <paramref name="bepInExPath"/>, whitelisted root files to <paramref name="rootPath"/>; the rest is ignored.</summary>
    private static List<string> ExtractZip(string zipPath, string bepInExPath, string rootPath)
    {
        var rootFiles = new List<string>();
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');

            if (name.StartsWith(BepInExPrefix, StringComparison.Ordinal))
            {
                var relative = name[BepInExPrefix.Length..];
                if (relative.Length == 0)
                    continue;
                var destination = SafeCombine(bepInExPath, relative);
                if (name.EndsWith('/'))
                {
                    Directory.CreateDirectory(destination);
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                entry.ExtractToFile(destination, overwrite: true);
            }
            else if (!name.Contains('/') && PackageValidator.RootWhitelist.Contains(name))
            {
                entry.ExtractToFile(Path.Combine(rootPath, name), overwrite: true);
                if (!rootFiles.Contains(name))
                    rootFiles.Add(name);
            }
        }
        return rootFiles;
    }

    /// <summary>Every file of the player's config folder, overwriting the zip's: the player's settings win.</summary>
    private static void CopyPlayerConfigs(string playerConfig, string stagedConfig)
    {
        if (!Directory.Exists(playerConfig))
            return;

        foreach (var file in Directory.EnumerateFiles(playerConfig, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(stagedConfig, Path.GetRelativePath(playerConfig, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: true);
        }
    }

    /// <summary>Joins a zip path to a folder, refusing anything that would land outside it.</summary>
    private static string SafeCombine(string folder, string relative)
    {
        var root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(root, relative));
        if (!full.StartsWith(root, StringComparison.Ordinal) && full + Path.DirectorySeparatorChar != root)
            throw new InvalidOperationException($"Zip entry escapes the staging folder: {relative}");
        return full;
    }
}
