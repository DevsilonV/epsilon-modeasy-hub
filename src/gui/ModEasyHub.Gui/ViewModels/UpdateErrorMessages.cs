using ModEasyHub.Core.Mods;
using ModEasyHub.Gui.Resources;

namespace ModEasyHub.Gui.ViewModels;

/// <summary>Text shown when a mod update fails: one sentence with the cause and what to do.</summary>
public static class UpdateErrorMessages
{
    public static string For(UpdateResult result) => result.Error switch
    {
        UpdateError.InvalidPackage when result.Validation is { Problem: { } problem } validation =>
            For(problem, validation.Entry),
        UpdateError.UpdateInProgress => Strings.UpdateErrorUpdateInProgress,
        UpdateError.ExeNotFound => Strings.UpdateErrorExeNotFound,
        UpdateError.NoRepo => Strings.UpdateErrorNoRepo,
        UpdateError.NoPackage => Strings.UpdateErrorNoPackage,
        UpdateError.AmbiguousPackage => Strings.UpdateErrorAmbiguousPackage,
        UpdateError.DownloadFailed => Strings.UpdateErrorDownloadFailed,
        UpdateError.Cancelled => Strings.UpdateErrorCancelled,
        UpdateError.InvalidPackage => Strings.UpdateErrorInvalidPackage,
        UpdateError.NotEnoughSpace => Strings.UpdateErrorNotEnoughSpace,
        UpdateError.FilesInUse => Strings.UpdateErrorFilesInUse,
        UpdateError.PermissionDenied => Strings.UpdateErrorPermissionDenied,
        UpdateError.InstallFailed => Strings.UpdateErrorInstallFailed,
        UpdateError.SaveFailed => Strings.UpdateErrorSaveFailed,
        _ => throw new ArgumentOutOfRangeException(nameof(result), result.Error, null)
    };

    private static string For(PackageProblem problem, string? entry) => problem switch
    {
        PackageProblem.NotAZip => Strings.PackageProblemNotAZip,
        PackageProblem.UnsafePath => string.Format(Strings.PackageProblemUnsafePath, entry),
        PackageProblem.WrappedInFolder => Strings.PackageProblemWrappedInFolder,
        PackageProblem.FileNotAllowed => string.Format(Strings.PackageProblemFileNotAllowed, entry),
        PackageProblem.MissingBepInExCore => Strings.PackageProblemMissingBepInExCore,
        PackageProblem.TooLarge => Strings.PackageProblemTooLarge,
        _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, null)
    };
}
