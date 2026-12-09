namespace ModEasyHub.Core.Games;

public enum GameStatus
{
    Found,
    NotFound
}

/// <summary>Un juego de la lista con su estado actual y, si hay icono guardado, su ruta (también si el .exe se perdió).</summary>
public sealed record GameItem(Game Game, GameStatus Status, string? IconPath = null);
