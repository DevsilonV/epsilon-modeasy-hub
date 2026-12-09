using ModEasyHub.Core.Icons;
using ModEasyHub.Core.IO;
using ModEasyHub.Core.Storage;

namespace ModEasyHub.Core.Games;

/// <param name="iconStore">Opcional: sin almacén no se guardan ni se muestran iconos.</param>
public sealed class GameLibrary(IGamesStore store, IFileSystem fileSystem, IIconStore? iconStore = null)
{
    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly List<Game> _games = [];
    private bool _loadFailed;

    /// <summary>
    /// Carga la lista desde el almacén. Se puede volver a llamar (por ejemplo, para recargar tras un fallo).
    /// Nunca escribe en el almacén de juegos.
    /// Si la carga fue normal, guarda los iconos que falten y borra los huérfanos (ver <see cref="SyncIcons"/>).
    /// </summary>
    public LoadOutcome Load()
    {
        StoreLoadResult result;
        try
        {
            result = store.Load();
        }
        catch (GamesStoreException)
        {
            _games.Clear();
            _loadFailed = true;
            return LoadOutcome.Failed;
        }

        _games.Clear();
        _games.AddRange(result.Games);
        _loadFailed = false;
        var outcome = result.RecoveredFromCorruption ? LoadOutcome.RecoveredFromCorruption : LoadOutcome.Loaded;
        SyncIcons(cleanOrphans: outcome == LoadOutcome.Loaded);
        return outcome;
    }

    /// <summary>El estado se calcula en cada llamada: no se guarda.</summary>
    public IReadOnlyList<GameItem> GetGames() =>
        _games
            .Select(g => new GameItem(
                g,
                fileSystem.FileExists(g.ExePath) ? GameStatus.Found : GameStatus.NotFound,
                TryGetIconPath(g.Id)))
            .ToList();

    /// <summary>
    /// Añade un juego a partir de la ruta de su .exe y guarda la lista.
    /// Se rechaza si la última carga falló: guardar sobrescribiría un archivo que no se pudo leer.
    /// Orden de validación: la primera comprobación que falla decide el error.
    /// </summary>
    public OperationResult Add(string exePath)
    {
        if (_loadFailed)
            return OperationResult.Failure(GameLibraryError.LoadFailed);

        if (string.IsNullOrWhiteSpace(exePath)
            || !string.Equals(Path.GetExtension(exePath), ".exe", StringComparison.OrdinalIgnoreCase))
            return OperationResult.Failure(GameLibraryError.NotExeFile);

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(exePath);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return OperationResult.Failure(GameLibraryError.NotExeFile);
        }

        if (!fileSystem.FileExists(fullPath))
            return OperationResult.Failure(GameLibraryError.FileNotFound);

        if (_games.Any(g => string.Equals(g.ExePath, fullPath, PathComparison)))
            return OperationResult.Failure(GameLibraryError.AlreadyAdded);

        var game = Game.FromExePath(fullPath);
        _games.Add(game);
        var result = Persist(game);
        TryStoreIcon(game);
        return result;
    }

    /// <summary>
    /// Quita un juego de la lista y guarda. Solo toca la lista de la app: nunca archivos del juego.
    /// Se rechaza si la última carga falló (mismo motivo que en Add).
    /// </summary>
    public OperationResult Remove(Guid id)
    {
        if (_loadFailed)
            return OperationResult.Failure(GameLibraryError.LoadFailed);

        var game = _games.FirstOrDefault(g => g.Id == id);
        if (game is null)
            return OperationResult.Failure(GameLibraryError.GameNotInList);

        _games.Remove(game);
        var result = Persist(game);
        BestEffort(() => iconStore?.Delete(id));
        return result;
    }

    /// <summary>
    /// Guarda la lista completa. Si falla, el cambio se mantiene en memoria y se devuelve SaveFailed
    /// con el juego afectado; la siguiente operación vuelve a intentar guardar la lista entera.
    /// </summary>
    private OperationResult Persist(Game affected)
    {
        try
        {
            // T3 añade la lista de repos de la biblioteca; de momento se guarda vacía.
            store.Save(_games, []);
        }
        catch (GamesStoreException)
        {
            return OperationResult.Failure(GameLibraryError.SaveFailed, affected);
        }

        return OperationResult.Success(affected);
    }

    // --- Iconos: todo de mejor esfuerzo. Un fallo nunca cambia el resultado de una operación ni se avisa. ---

    /// <summary>
    /// Guarda el icono de cada juego que no lo tenga y cuyo .exe exista (juegos añadidos antes de esta función).
    /// Con <paramref name="cleanOrphans"/>, borra además los iconos de juegos que ya no están en la lista.
    /// No se limpia tras recuperar un archivo corrupto: la lista vacía haría parecer huérfanos todos los iconos
    /// (decisión del desarrollador, 2026-12-09).
    /// </summary>
    private void SyncIcons(bool cleanOrphans)
    {
        if (iconStore is null)
            return;

        foreach (var game in _games)
            if (TryGetIconPath(game.Id) is null && fileSystem.FileExists(game.ExePath))
                TryStoreIcon(game);

        if (!cleanOrphans)
            return;

        IReadOnlyCollection<Guid> stored = [];
        BestEffort(() => stored = iconStore.ListIds());
        var listed = _games.Select(g => g.Id).ToHashSet();
        foreach (var id in stored.Where(id => !listed.Contains(id)))
            BestEffort(() => iconStore.Delete(id));
    }

    /// <summary>Extrae el icono del .exe y lo guarda. Si no hay icono o algo falla, no hace nada.</summary>
    private void TryStoreIcon(Game game)
    {
        if (iconStore is null)
            return;

        BestEffort(() =>
        {
            byte[]? icon;
            using (var exe = fileSystem.OpenRead(game.ExePath))
                icon = ExeIconReader.TryReadLargestIcon(exe);
            if (icon is not null)
                iconStore.Save(game.Id, icon);
        });
    }

    private string? TryGetIconPath(Guid id)
    {
        string? path = null;
        BestEffort(() => path = iconStore?.GetPath(id));
        return path;
    }

    private static void BestEffort(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Los iconos son decorativos: un fallo de disco no debe impedir gestionar la lista.
        }
    }
}
