using System.Windows.Input;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Resources;

namespace ModEasyHub.Gui.ViewModels;

/// <param name="isChecking">Hay una comprobación de repos en marcha: la tarjeta dice "Checking…" en vez del estado.</param>
public sealed class GameCardViewModel(GameItem item, ModStatusInfo status, bool isChecking)
{
    public ModStatusInfo Status => status;

    /// <summary>Estado de los mods. Vacío si el .exe no se encuentra (ya lo dice <see cref="NotFoundText"/>).</summary>
    public string StatusText =>
        status.State == ModState.ExeNotFound ? string.Empty
        : isChecking ? Strings.CheckingText
        : ModStatusTexts.For(status);

    public bool HasStatusText => StatusText.Length > 0;

    /// <summary>Estados que indican un problema: se muestran resaltados.</summary>
    public bool IsStatusWarning =>
        !isChecking && status.State is ModState.CheckFailed or ModState.AmbiguousPackage;

    public Guid Id => item.Game.Id;

    public string Name => item.Game.Name;

    /// <summary>Repo asignado al juego, o null.</summary>
    public RepoRef? Repo => item.Game.Repo;

    /// <summary>
    /// Comandos de MainViewModel para el menú "⋮" (reciben la tarjeta como parámetro). Van en la tarjeta porque
    /// el menú se abre en un popup aparte, donde una vinculación a la ventana (<c>$parent[Window]</c>) puede no resolverse.
    /// </summary>
    public ICommand? ChangeRepoCommand { get; init; }

    public ICommand? RemoveCommand { get; init; }

    public string ChangeRepoText => Strings.ChangeRepoMenuItem;

    public string MoreOptionsTooltip => Strings.MoreOptionsTooltip;

    /// <summary>Ruta completa del .exe; se muestra como tooltip.</summary>
    public string ExePath => item.Game.ExePath;

    public string RemoveText => Strings.RemoveButton;

    public bool IsNotFound => item.Status == GameStatus.NotFound;

    /// <summary>Ruta del icono guardado del juego, o null. Se conserva aunque el .exe se haya perdido.</summary>
    public string? IconPath => item.IconPath;

    public bool HasIcon => IconPath is not null;

    public string NotFoundText => Strings.NotFoundLabel;
}
