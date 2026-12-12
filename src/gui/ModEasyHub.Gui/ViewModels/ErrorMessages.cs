using ModEasyHub.Core.Games;
using ModEasyHub.Gui.Resources;

namespace ModEasyHub.Gui.ViewModels;

public static class ErrorMessages
{
    public static string For(GameLibraryError error) => error switch
    {
        GameLibraryError.NotExeFile => Strings.ErrorNotExeFile,
        GameLibraryError.FileNotFound => Strings.ErrorFileNotFound,
        GameLibraryError.AlreadyAdded => Strings.ErrorAlreadyAdded,
        GameLibraryError.GameNotInList => Strings.ErrorGameNotInList,
        GameLibraryError.SaveFailed => Strings.ErrorSaveFailed,
        GameLibraryError.LoadFailed => Strings.LoadFailedMessage,
        GameLibraryError.InvalidRepoUrl => Strings.ErrorInvalidRepoUrl,
        GameLibraryError.RepoAlreadyAdded => Strings.ErrorRepoAlreadyAdded,
        GameLibraryError.RepoNotInList => Strings.ErrorRepoNotInList,
        _ => throw new ArgumentOutOfRangeException(nameof(error), error, null)
    };
}
