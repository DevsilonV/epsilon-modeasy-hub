using System.Text.Json;
using System.Text.Json.Serialization;
using ModEasyHub.Core.Games;

namespace ModEasyHub.Core.Mods;

/// <summary>Steps of an install, in order. The journal holds the last one completed.</summary>
public enum InstallStep
{
    /// <summary>Backup folder created; nothing in the game changed yet.</summary>
    Started,

    /// <summary>Root files that will be replaced are copied to <c>.modeasy-backup/root/</c>.</summary>
    RootBackedUp,

    /// <summary>The old <c>BepInEx/</c> (if any) is in <c>.modeasy-backup/BepInEx</c>.</summary>
    OldMoved,

    /// <summary>The staged <c>BepInEx/</c> is in the game.</summary>
    NewPlaced,

    /// <summary>Root files copied too: the game is fully updated, only cleaning up is left.</summary>
    Swapped
}

/// <summary>
/// What an install has done so far, saved in <c>.modeasy-backup/journal.json</c> after each step,
/// so an interrupted install can be undone or completed (T16).
/// </summary>
/// <param name="Step">Last step completed.</param>
/// <param name="Package">The package being installed, to mark it installed if the install completes.</param>
/// <param name="RootFilesReplaced">Root files the game already had and the package replaces (backed up).</param>
/// <param name="RootFilesCreated">Root files the game did not have: undoing deletes them.</param>
/// <param name="HadBepInEx">Whether the game had a <c>BepInEx/</c> before the install.</param>
public sealed record InstallJournal(
    InstallStep Step,
    InstalledPackage Package,
    IReadOnlyList<string> RootFilesReplaced,
    IReadOnlyList<string> RootFilesCreated,
    bool HadBepInEx)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Writes the journal atomically (<c>.tmp</c> + move). Disk errors are thrown.</summary>
    public void Save(string path)
    {
        var tempPath = path + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(this, JsonOptions));
        File.Move(tempPath, path, overwrite: true);
    }

    /// <summary>The journal at <paramref name="path"/>, or null if it is missing, unreadable or damaged.</summary>
    public static InstallJournal? TryLoad(string path)
    {
        try
        {
            if (!File.Exists(path))
                return null;
            var journal = JsonSerializer.Deserialize<InstallJournal>(File.ReadAllText(path), JsonOptions);
            if (journal?.Package?.Tag is null || journal.RootFilesReplaced is null || journal.RootFilesCreated is null)
                return null;
            return journal;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
