using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Resources;
using ModEasyHub.Gui.ViewModels;
using ModEasyHub.Gui.Views;

namespace ModEasyHub.Gui.Services;

public sealed class AvaloniaDialogService(Window mainWindow) : IDialogService
{
    // Ventanas modales abiertas por este servicio: los avisos salen sobre la de más arriba,
    // no detrás de ella sobre la ventana principal.
    private readonly Stack<Window> _owners = new([mainWindow]);

    private Window Owner => _owners.Peek();

    public async Task<string?> PickExeAsync()
    {
        var files = await Owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Strings.PickExeTitle,
            AllowMultiple = false,
            // En Linux los patrones distinguen mayúsculas: se piden las dos formas.
            FileTypeFilter =
            [
                new FilePickerFileType(Strings.PickExeFilterName) { Patterns = ["*.exe", "*.EXE"] }
            ]
        });

        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    public Task ShowMessageAsync(string title, string message) =>
        new MessageDialog(title, message).ShowDialog(Owner);

    public async Task<bool> ConfirmAsync(string title, string message, string confirmText, string? cancelText = null) =>
        await MessageDialog.CreateConfirm(title, message, confirmText, cancelText).ShowDialog<bool>(Owner);

    public async Task ShowRepositoriesAsync(RepositoriesViewModel vm)
    {
        var window = new RepositoriesWindow { DataContext = vm };
        var owner = Owner;
        _owners.Push(window);
        try
        {
            await window.ShowDialog(owner);
        }
        finally
        {
            _owners.Pop();
        }
    }

    public Task<RepoRef?> PickRepoAsync(string gameName, IReadOnlyList<RepoRef> options, RepoRef? current) =>
        new RepoPickerWindow { DataContext = new RepoPickerViewModel(gameName, options, current) }
            .ShowDialog<RepoRef?>(Owner);

    public async Task OpenInBrowserAsync(string url)
    {
        var launcher = TopLevel.GetTopLevel(mainWindow)?.Launcher;
        if (launcher is not null)
            await launcher.LaunchUriAsync(new Uri(url));
    }

    public Task ShowDiagnosisAsync(DiagnosisViewModel vm) => new DiagnosisWindow { DataContext = vm }.ShowDialog(Owner);

    public Task<bool> ShowReviewAsync(ReviewViewModel vm) => new ReviewWindow { DataContext = vm }.ShowDialog<bool>(Owner);

    public async Task CopyTextAsync(string text)
    {
        if (mainWindow.Clipboard is { } clipboard)
            await clipboard.SetTextAsync(text);
    }
}
