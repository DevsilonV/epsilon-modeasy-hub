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
    [NotifyPropertyChangedFor(nameof(ShowGames))]
    private bool _isEmpty;

    /// <summary>Verdadero si la última carga devolvió <see cref="LoadOutcome.Failed"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowGames))]
    [NotifyCanExecuteChangedFor(nameof(AddGameCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveGameCommand))]
    [NotifyCanExecuteChangedFor(nameof(ManageRepositoriesCommand))]
    private bool _isLoadFailed;

    public ObservableCollection<GameCardViewModel> Games { get; } = [];

    public string Title => Strings.MyGamesTitle;

    public string AddGameText => Strings.AddGameButton;

    public string EmptyStateText => Strings.EmptyState;

    public string ManageRepositoriesText => Strings.ManageRepositoriesButton;

    /// <summary>Cuadrícula y botón de cabecera: ni con la lista vacía ni con la carga fallida.</summary>
    public bool ShowGames => !IsEmpty && !IsLoadFailed;

    public string LoadFailedText => Strings.LoadFailedMessage;

    public string ReloadText => Strings.ReloadButton;

    public Task InitializeAsync() => LoadAsync();

    [RelayCommand]
    private Task ReloadAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        var outcome = library.Load();
        IsLoadFailed = outcome == LoadOutcome.Failed;
        Refresh();

        if (outcome == LoadOutcome.RecoveredFromCorruption)
            await dialogs.ShowMessageAsync(Strings.InfoTitle, Strings.CorruptConfigMessage);
    }

    private bool CanModify() => !IsLoadFailed;

    [RelayCommand(CanExecute = nameof(CanModify))]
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

    [RelayCommand(CanExecute = nameof(CanModify))]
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

    [RelayCommand(CanExecute = nameof(CanModify))]
    private async Task ManageRepositoriesAsync()
    {
        var repositories = new RepositoriesViewModel(library, dialogs);
        await dialogs.ShowRepositoriesAsync(repositories);

        // Quitar un repo deja sin repo a sus juegos: las tarjetas se rehacen al cerrar.
        Refresh();
    }

    private void Refresh()
    {
        Games.Clear();
        foreach (var item in library.GetGames())
            Games.Add(new GameCardViewModel(item));
        IsEmpty = Games.Count == 0 && !IsLoadFailed;
    }
}
