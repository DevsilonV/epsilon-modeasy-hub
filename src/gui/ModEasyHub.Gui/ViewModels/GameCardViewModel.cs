using ModEasyHub.Core.Games;
using ModEasyHub.Gui.Resources;

namespace ModEasyHub.Gui.ViewModels;

public sealed class GameCardViewModel(GameItem item)
{
    public Guid Id => item.Game.Id;

    public string Name => item.Game.Name;

    /// <summary>Ruta completa del .exe; se muestra como tooltip.</summary>
    public string ExePath => item.Game.ExePath;

    public string RemoveText => Strings.RemoveButton;

    public bool IsNotFound => item.Status == GameStatus.NotFound;

    public string NotFoundText => Strings.NotFoundLabel;
}
