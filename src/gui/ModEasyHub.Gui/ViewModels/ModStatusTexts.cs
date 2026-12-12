using ModEasyHub.Core.Mods;
using ModEasyHub.Gui.Resources;

namespace ModEasyHub.Gui.ViewModels;

/// <summary>Text of a card's mod status. <see cref="ModState.ExeNotFound"/> has none: the card already says "Not found".</summary>
public static class ModStatusTexts
{
    public static string For(ModStatusInfo status) => status.State switch
    {
        ModState.ExeNotFound => string.Empty,
        ModState.NoRepoWithPackage => Strings.StatusNoRepo,
        ModState.ChooseRepo => Strings.StatusChooseRepo,
        ModState.CheckFailed => Strings.StatusCheckFailed,
        ModState.NoPackage => Strings.StatusNoPackage,
        ModState.AmbiguousPackage => Strings.StatusAmbiguous,
        ModState.NotInstalled => Strings.StatusNotInstalled,
        ModState.UpdateAvailable => string.Format(Strings.StatusUpdateAvailable, status.LatestTag),
        ModState.UpToDate => string.Format(Strings.StatusUpToDate, status.InstalledTag),
        _ => throw new ArgumentOutOfRangeException(nameof(status), status.State, null)
    };
}
