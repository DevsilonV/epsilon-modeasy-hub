using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModEasyHub.Core.Games;
using ModEasyHub.Gui.Resources;
using ModEasyHub.Gui.Services;

namespace ModEasyHub.Gui.ViewModels;

public sealed partial class MainViewModel(GameLibrary library, IDialogService dialogs) : ObservableObject
{
    /// <summary>Falso hasta que se carga la lista, para no parpadear el estado vacío.</summary>
    [ObservableProperty]
    private bool _isEmpty;

    public ObservableCollection<GameCardViewModel> Games { get; } = [];

    public string Title => Strings.MyGamesTitle;

    public string AddGameText => Strings.AddGameButton;

    public string EmptyStateText => Strings.EmptyState;

    public Task InitializeAsync()
    {
        library.Load();
        Refresh();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task AddGameAsync()
    {
        var path = await dialogs.PickExeAsync();
        if (path is null)
            return;

        var result = library.Add(path);
        if (!result.IsSuccess)
            await dialogs.ShowMessageAsync(Strings.ErrorTitle, ErrorMessages.For(result.Error!.Value));

        // También tras un fallo: con SaveFailed el juego queda en memoria y debe verse.
        Refresh();
    }

    [RelayCommand]
    private async Task RemoveGameAsync(GameCardViewModel card)
    {
        var confirmed = await dialogs.ConfirmAsync(
            Strings.RemoveConfirmTitle, Strings.RemoveConfirmMessage, Strings.RemoveButton);
        if (!confirmed)
            return;

        var result = library.Remove(card.Id);
        if (!result.IsSuccess)
            await dialogs.ShowMessageAsync(Strings.ErrorTitle, ErrorMessages.For(result.Error!.Value));

        // También tras un fallo: con SaveFailed el juego ya salió de la lista en memoria.
        Refresh();
    }

    private void Refresh()
    {
        Games.Clear();
        foreach (var item in library.GetGames())
            Games.Add(new GameCardViewModel(item));
        IsEmpty = Games.Count == 0;
    }
}
