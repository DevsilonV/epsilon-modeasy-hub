using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Services;

/// <summary>Todo lo que abre ventanas va detrás de esta interfaz, para poder probar los ViewModels sin ventanas.</summary>
public interface IDialogService
{
    /// <summary>Abre el selector de archivos. Devuelve la ruta local elegida o <c>null</c> si se cancela.</summary>
    Task<string?> PickExeAsync();

    /// <summary>Muestra un aviso modal con un único botón OK.</summary>
    Task ShowMessageAsync(string title, string message);

    /// <summary>Pide confirmación. Devuelve <c>true</c> solo si se pulsa confirmar; cerrar la ventana equivale a cancelar.</summary>
    /// <param name="cancelText">Text of the other button; by default, "Cancel".</param>
    Task<bool> ConfirmAsync(string title, string message, string confirmText, string? cancelText = null);

    /// <summary>Abre la ventana modal "Manage repositories" y vuelve cuando se cierra.</summary>
    Task ShowRepositoriesAsync(RepositoriesViewModel vm);

    /// <summary>
    /// Abre el selector de repo para un juego, con <paramref name="options"/> como únicas opciones.
    /// Devuelve el elegido, o <c>null</c> si se cancela.
    /// </summary>
    Task<RepoRef?> PickRepoAsync(string gameName, IReadOnlyList<RepoRef> options, RepoRef? current);

    /// <summary>Abre <paramref name="url"/> en el navegador del sistema.</summary>
    Task OpenInBrowserAsync(string url);

    /// <summary>Opens the diagnosis window, which starts <paramref name="vm"/>. Returns when it is closed.</summary>
    Task ShowDiagnosisAsync(DiagnosisViewModel vm);

    /// <summary>Shows the problems of a package. True only for "Install anyway": closing the window cancels.</summary>
    Task<bool> ShowReviewAsync(ReviewViewModel vm);

    /// <summary>Copies <paramref name="text"/> to the clipboard.</summary>
    Task CopyTextAsync(string text);
}
