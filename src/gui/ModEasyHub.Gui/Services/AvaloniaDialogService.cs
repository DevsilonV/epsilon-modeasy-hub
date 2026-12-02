using Avalonia.Controls;
using Avalonia.Platform.Storage;
using ModEasyHub.Gui.Resources;
using ModEasyHub.Gui.Views;

namespace ModEasyHub.Gui.Services;

public sealed class AvaloniaDialogService(Window owner) : IDialogService
{
    public async Task<string?> PickExeAsync()
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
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
        new MessageDialog(title, message).ShowDialog(owner);

    public async Task<bool> ConfirmAsync(string title, string message, string confirmText) =>
        await MessageDialog.CreateConfirm(title, message, confirmText).ShowDialog<bool>(owner);
}
