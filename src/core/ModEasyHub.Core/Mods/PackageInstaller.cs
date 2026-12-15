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

public enum RecoveryKind
{
    /// <summary>No interrupted install (at most a leftover staging folder, now deleted).</summary>
    Nothing,

    /// <summary>An install was interrupted before the end: the game is back as it was.</summary>
    RolledBack,

    /// <summary>An install was interrupted while cleaning up: the game has the new package.</summary>
    Completed,

    /// <summary>The leftovers could not be dealt with; <c>.modeasy-backup</c> is kept.</summary>
    Failed
}

/// <param name="Package">With <see cref="RecoveryKind.Completed"/>: the package now in the game.</param>
public sealed record RecoveryOutcome(RecoveryKind Kind, InstalledPackage? Package = null);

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

    /// <summary>
    /// Test hook: when an install fails, leave the disk as it is (as a crash would) instead of undoing.
    /// </summary>
    internal bool SkipRollback { get; init; }

    /// <summary>Installs <paramref name="staged"/> into <paramref name="gameFolder"/>. Null on success.</summary>
    public InstallError? Install(StagedPackage staged, string gameFolder, InstalledPackage package)
    {
        var backupPath = Path.Combine(gameFolder, BackupFolderName);
        var journalPath = Path.Combine(backupPath, JournalFileName);
        var gameBepInEx = Path.Combine(gameFolder, BepInExFolderName);
        InstallJournal? journal = null;

        // Leftovers of an interrupted install must be recovered first (ModUpdater does it before
        // staging): installing over them would mix two backups.
        if (Directory.Exists(backupPath))
            return InstallError.Failed;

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
            if (!SkipRollback)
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

    /// <summary>
    /// Deals with the leftovers of an install interrupted by a crash or a closed app, using the
    /// journal: undoes it if it stopped before the end, or finishes the clean-up if the game was
    /// already updated. Never throws. A missing game folder is <see cref="RecoveryKind.Nothing"/>.
    /// </summary>
    public RecoveryOutcome Recover(string gameFolder)
    {
        var stagingPath = Path.Combine(gameFolder, PackageStager.StagingFolderName);
        var backupPath = Path.Combine(gameFolder, BackupFolderName);

        try
        {
            if (!Directory.Exists(gameFolder))
                return new RecoveryOutcome(RecoveryKind.Nothing);

            if (!Directory.Exists(backupPath))
            {
                DeleteIfExists(stagingPath);
                return new RecoveryOutcome(RecoveryKind.Nothing);
            }

            var journal = InstallJournal.TryLoad(Path.Combine(backupPath, JournalFileName));
            RecoveryOutcome outcome;
            if (journal is { Step: InstallStep.Swapped })
                outcome = new RecoveryOutcome(RecoveryKind.Completed, journal.Package);
            else if (journal is not null)
            {
                RollBack(gameFolder, stagingPath, journal);
                outcome = new RecoveryOutcome(RecoveryKind.RolledBack);
            }
            else
                outcome = RollBackWithoutJournal(gameFolder);

            DeleteIfExists(stagingPath);
            DeleteIfExists(backupPath);
            return outcome;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new RecoveryOutcome(RecoveryKind.Failed);
        }
    }

    /// <summary>
    /// The journal is missing or damaged. Journal writes are atomic, so this only happens if the app
    /// stopped before the first one (nothing changed yet) or someone edited the file. If the old
    /// <c>BepInEx/</c> is in the backup it goes back, with the backed-up root files; root files the
    /// install may have created cannot be known and stay.
    /// </summary>
    private static RecoveryOutcome RollBackWithoutJournal(string gameFolder)
    {
        var backupPath = Path.Combine(gameFolder, BackupFolderName);
        var backupBepInEx = Path.Combine(backupPath, BepInExFolderName);
        if (!Directory.Exists(backupBepInEx))
            return new RecoveryOutcome(RecoveryKind.Nothing);

        var gameBepInEx = Path.Combine(gameFolder, BepInExFolderName);
        if (Directory.Exists(gameBepInEx))
            Directory.Delete(gameBepInEx, recursive: true);
        Directory.Move(backupBepInEx, gameBepInEx);

        var rootBackup = Path.Combine(backupPath, RootFolderName);
        if (Directory.Exists(rootBackup))
            foreach (var file in Directory.EnumerateFiles(rootBackup))
                File.Copy(file, Path.Combine(gameFolder, Path.GetFileName(file)), overwrite: true);

        return new RecoveryOutcome(RecoveryKind.RolledBack);
    }

    private static void DeleteIfExists(string folder)
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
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
            // Best effort: recovery removes leftovers.
        }
    }
}
