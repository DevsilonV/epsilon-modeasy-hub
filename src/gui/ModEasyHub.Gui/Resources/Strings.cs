using System.Resources;

namespace ModEasyHub.Gui.Resources;

/// <summary>Textos de la app (inglés, cultura neutra). Para traducir: añadir Strings.&lt;cultura&gt;.resx.</summary>
public static class Strings
{
    private static readonly ResourceManager Manager =
        new("ModEasyHub.Gui.Resources.Strings", typeof(Strings).Assembly);

    private static string Get(string key) => Manager.GetString(key) ?? string.Empty;

    public static string AppTitle => Get(nameof(AppTitle));
    public static string MyGamesTitle => Get(nameof(MyGamesTitle));
    public static string AddGameButton => Get(nameof(AddGameButton));
    public static string EmptyState => Get(nameof(EmptyState));
    public static string NotFoundLabel => Get(nameof(NotFoundLabel));
    public static string RemoveButton => Get(nameof(RemoveButton));
    public static string RemoveConfirmTitle => Get(nameof(RemoveConfirmTitle));
    public static string RemoveConfirmMessage => Get(nameof(RemoveConfirmMessage));
    public static string CancelButton => Get(nameof(CancelButton));
    public static string OkButton => Get(nameof(OkButton));
    public static string ErrorTitle => Get(nameof(ErrorTitle));
    public static string InfoTitle => Get(nameof(InfoTitle));
    public static string PickExeTitle => Get(nameof(PickExeTitle));
    public static string PickExeFilterName => Get(nameof(PickExeFilterName));
    public static string ErrorNotExeFile => Get(nameof(ErrorNotExeFile));
    public static string ErrorFileNotFound => Get(nameof(ErrorFileNotFound));
    public static string ErrorAlreadyAdded => Get(nameof(ErrorAlreadyAdded));
    public static string ErrorGameNotInList => Get(nameof(ErrorGameNotInList));
    public static string ErrorSaveFailed => Get(nameof(ErrorSaveFailed));
    public static string CorruptConfigMessage => Get(nameof(CorruptConfigMessage));
    public static string LoadFailedMessage => Get(nameof(LoadFailedMessage));
    public static string ReloadButton => Get(nameof(ReloadButton));
}
