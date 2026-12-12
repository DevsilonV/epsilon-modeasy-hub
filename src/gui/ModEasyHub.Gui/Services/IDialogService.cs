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
    Task<bool> ConfirmAsync(string title, string message, string confirmText);

    /// <summary>Abre la ventana modal "Manage repositories" y vuelve cuando se cierra.</summary>
    Task ShowRepositoriesAsync(RepositoriesViewModel vm);
}
