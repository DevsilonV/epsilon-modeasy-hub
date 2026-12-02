using CommunityToolkit.Mvvm.ComponentModel;
using ModEasyHub.Core.Games;
using ModEasyHub.Gui.Resources;

namespace ModEasyHub.Gui.ViewModels;

public sealed partial class MainViewModel(GameLibrary library) : ObservableObject
{
    /// <summary>Falso hasta que se carga la lista, para no parpadear el estado vacío.</summary>
    [ObservableProperty]
    private bool _isEmpty;

    public string Title => Strings.MyGamesTitle;

    public string AddGameText => Strings.AddGameButton;

    public string EmptyStateText => Strings.EmptyState;

    public Task InitializeAsync()
    {
        library.Load();
        IsEmpty = library.GetGames().Count == 0;
        return Task.CompletedTask;
    }
}
