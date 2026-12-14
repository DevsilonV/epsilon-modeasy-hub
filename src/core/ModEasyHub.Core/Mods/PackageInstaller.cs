using ModEasyHub.Core.Games;

namespace ModEasyHub.Core.Mods;

public enum InstallError
{
    /// <summary>A file could not be moved or written (usually the game is running).</summary>
    FilesInUse,

    /// <summary>No permission to write in the game folder (e.g. under Program Files).</summary>
    PermissionDenied,

    /// <summary>Anything else.</summary>
    Failed
}

/// <summary>
/// Swaps the game's <c>BepInEx/</c> and whitelisted root files for a staged package, keeping a
/// backup and a journal so that a failure before the end leaves the game exactly as it was.
/// Never saves anything to <c>games.json</c>: that is the caller's job when this succeeds.
/// </summary>
/// <param name="beforeStep">
/// Test hook, called before working towards each step; it may throw to simulate a failure there.
/// </param>
public sealed class PackageInstaller(Action<InstallStep>? beforeStep = null)
{
    public const string BackupFolderName = ".modeasy-backup";
    public const string JournalFileName = "journal.json";

    private const string BepInExFolderName = "BepInEx";
    private const string RootFolderName = "root";

    /// <summary>Installs <paramref name="staged"/> into <paramref name="gameFolder"/>. Null on success.</summary>
    public InstallError? Install(StagedPackage staged, string gameFolder, InstalledPackage package)
    {
        var backupPath = Path.Combine(gameFolder, BackupFolderName);
        var journalPath = Path.Combine(backupPath, JournalFileName);
        var gameBepInEx = Path.Combine(gameFolder, BepInExFolderName);
        InstallJournal? journal = null;

        try
        {
            // 1. Started
            beforeStep?.Invoke(InstallStep.Started);
            var replaced = staged.RootFiles.Where(f => File.Exists(Path.Combine(gameFolder, f))).ToList();
            var created = staged.RootFiles.Except(replaced).ToList();
            CreateHiddenFolder(backupPath);
            journal = new InstallJournal(InstallStep.Started, package, replaced, created, Directory.Exists(gameBepInEx));
            journal.Save(journalPath);

            // 2. RootBackedUp
            beforeStep?.Invoke(InstallStep.RootBackedUp);
            var rootBackup = Path.Combine(backupPath, RootFolderName);
            Directory.CreateDirectory(rootBackup);
            foreach (var file in replaced)
                File.Copy(Path.Combine(gameFolder, file), Path.Combine(rootBackup, file), overwrite: true);
            journal = Advance(journal, InstallStep.RootBackedUp, journalPath);

            // 3. OldMoved
            beforeStep?.Invoke(InstallStep.OldMoved);
            if (journal.HadBepInEx)
                Directory.Move(gameBepInEx, Path.Combine(backupPath, BepInExFolderName));
            journal = Advance(journal, InstallStep.OldMoved, journalPath);

            // 4. NewPlaced
            beforeStep?.Invoke(InstallStep.NewPlaced);
            Directory.Move(staged.BepInExPath, gameBepInEx);
            journal = Advance(journal, InstallStep.NewPlaced, journalPath);

            // 5. Swapped
            beforeStep?.Invoke(InstallStep.Swapped);
            var stagedRoot = Path.Combine(staged.StagingPath, RootFolderName);
            foreach (var file in staged.RootFiles)
                File.Copy(Path.Combine(stagedRoot, file), Path.Combine(gameFolder, file), overwrite: true);
            Advance(journal, InstallStep.Swapped, journalPath);
        }
        catch (Exception e)
        {
            TryRollBack(gameFolder, staged.StagingPath, journal);
            return e switch
            {
                UnauthorizedAccessException => InstallError.PermissionDenied,
                IOException => InstallError.FilesInUse,
                _ => InstallError.Failed
            };
        }

        // 6. The game is updated: clean up. If this fails, recovery (T16) finishes it.
        TryDelete(staged.StagingPath);
        TryDelete(backupPath);
        return null;
    }

    private static InstallJournal Advance(InstallJournal journal, InstallStep step, string journalPath)
    {
        var next = journal with { Step = step };
        next.Save(journalPath);
        return next;
    }

    /// <summary>
    /// Puts the game back as it was before the install, given the last step the journal recorded
    /// (null if not even the journal was written). If undoing fails, the backup and journal are
    /// kept so recovery (T16) can try again.
    /// </summary>
    private static void TryRollBack(string gameFolder, string stagingPath, InstallJournal? journal)
    {
        var backupPath = Path.Combine(gameFolder, BackupFolderName);
        try
        {
            if (journal is not null)
                RollBack(gameFolder, stagingPath, journal);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return;
        }

        TryDelete(stagingPath);
        TryDelete(backupPath);
    }

    private static void RollBack(string gameFolder, string stagingPath, InstallJournal journal)
    {
        var backupPath = Path.Combine(gameFolder, BackupFolderName);
        var gameBepInEx = Path.Combine(gameFolder, BepInExFolderName);
        var backupBepInEx = Path.Combine(backupPath, BepInExFolderName);
        var stagedBepInEx = Path.Combine(stagingPath, BepInExFolderName);

        // Root files: only touched from step 5 on, which starts once NewPlaced is recorded.
        if (journal.Step >= InstallStep.NewPlaced)
        {
            var rootBackup = Path.Combine(backupPath, RootFolderName);
            foreach (var file in journal.RootFilesReplaced)
                File.Copy(Path.Combine(rootBackup, file), Path.Combine(gameFolder, file), overwrite: true);
            foreach (var file in journal.RootFilesCreated)
                File.Delete(Path.Combine(gameFolder, file));
        }

        // BepInEx: decided by what is on disk, so it also works if the move happened but the
        // journal was not updated yet.
        if (Directory.Exists(backupBepInEx))
        {
            // The old one was moved away: whatever is in the game now is the new one.
            if (Directory.Exists(gameBepInEx))
                Directory.Delete(gameBepInEx, recursive: true);
            Directory.Move(backupBepInEx, gameBepInEx);
        }
        else if (!journal.HadBepInEx && Directory.Exists(gameBepInEx) && !Directory.Exists(stagedBepInEx))
        {
            // First install and the staged folder already moved into the game.
            Directory.Delete(gameBepInEx, recursive: true);
        }
    }

    private static void CreateHiddenFolder(string path)
    {
        Directory.CreateDirectory(path);
        if (OperatingSystem.IsWindows())
            File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.Hidden);
    }

    private static void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Best effort: recovery (T16) removes leftovers.
        }
    }
}
