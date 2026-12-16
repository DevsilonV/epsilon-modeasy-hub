using ModEasyHub.Core.Repos;

namespace ModEasyHub.Core.AppUpdates;

/// <summary>Hay una versión más nueva del programa: <see cref="ReleaseUrl"/> es la página de su release.</summary>
public sealed record AppUpdate(AppVersion Latest, AppVersion Current, string ReleaseUrl);

/// <summary>
/// Mira si hay una versión del programa más nueva que la instalada, en la última release de su repositorio.
/// Nunca da errores: sin conexión, sin releases o con una etiqueta que no se entiende, no hay aviso.
/// </summary>
public sealed class AppUpdateChecker(IReleaseSource source)
{
    /// <summary>Repositorio del programa (público). Un fork que publique sus propias releases debe cambiarlo.</summary>
    public static readonly RepoRef AppRepo = new("DevsilonV", "epsilon-modeasy-hub");

    /// <summary>
    /// Devuelve la versión nueva, o <c>null</c> si no la hay o no se pudo saber. Con <paramref name="current"/>
    /// <c>null</c> (versión de desarrollo) no consulta nada. Solo lanza si se cancela con <paramref name="ct"/>.
    /// </summary>
    public async Task<AppUpdate?> CheckAsync(AppVersion? current, CancellationToken ct)
    {
        if (current is null)
            return null;

        ReleaseFetchResult result;
        try
        {
            result = await source.GetLatestAsync(AppRepo, etag: null, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // GitHubReleaseSource traduce los fallos habituales a un estado, pero no todos (proxy o TLS rotos).
            // El aviso es opcional: un fallo inesperado no debe cerrar la app al abrirla.
            return null;
        }

        if (result.Status != FetchStatus.Fetched
            || result.Release is null
            || !AppVersion.TryParse(result.Release.Tag, out var latest)
            || latest.CompareTo(current) <= 0)
            return null;

        var url = $"https://github.com/{AppRepo.Owner}/{AppRepo.Name}/releases/tag/{Uri.EscapeDataString(result.Release.Tag)}";
        return new AppUpdate(latest, current, url);
    }
}
