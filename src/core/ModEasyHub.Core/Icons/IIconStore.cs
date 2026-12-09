namespace ModEasyHub.Core.Icons;

/// <summary>
/// Iconos de los juegos guardados por la app, uno por Id. Nunca toca la carpeta del juego.
/// Los fallos de disco salen como IOException o UnauthorizedAccessException: los captura quien llama.
/// </summary>
public interface IIconStore
{
    /// <summary>Guarda (o sobrescribe) el icono de un juego.</summary>
    void Save(Guid gameId, byte[] image);

    /// <summary>Ruta del icono guardado, o null si no hay.</summary>
    string? GetPath(Guid gameId);

    /// <summary>Borra el icono de un juego. No falla si no existe.</summary>
    void Delete(Guid gameId);

    /// <summary>Ids que tienen icono guardado (para limpiar los huérfanos).</summary>
    IReadOnlyCollection<Guid> ListIds();
}
