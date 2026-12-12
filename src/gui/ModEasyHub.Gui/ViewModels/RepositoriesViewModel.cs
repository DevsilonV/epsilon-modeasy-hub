using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Resources;
using ModEasyHub.Gui.Services;

namespace ModEasyHub.Gui.ViewModels;

/// <summary>Ventana "Manage repositories": la lista global de repos de GitHub.</summary>
public sealed partial class RepositoriesViewModel : ObservableObject
{
    private readonly GameLibrary _library;
    private readonly IDialogService _dialogs;

    public RepositoriesViewModel(GameLibrary library, IDialogService dialogs)
    {
        _library = library;
        _dialogs = dialogs;
        Refresh();
    }

    /// <summary>Se lanza al añadir un repo (también con SaveFailed: el repo queda en la lista en memoria).</summary>
    public event Action<RepoRef>? RepoAdded;

    public ObservableCollection<RepoRef> Repos { get; } = [];

    [ObservableProperty]
    private string _newRepoUrl = string.Empty;

    [ObservableProperty]
    private bool _isEmpty;

    public string Title => Strings.RepositoriesTitle;

    public string UrlWatermark => Strings.RepoUrlWatermark;

    public string AddText => Strings.AddRepoButton;

    public string RemoveText => Strings.RemoveButton;

    public string EmptyText => Strings.NoReposText;

    [RelayCommand]
    private async Task AddRepoAsync()
    {
        var result = _library.AddRepo(NewRepoUrl);
        Refresh();

        // Con SaveFailed el repo sí se añadió (en memoria): se limpia el campo y se avisa del fallo.
        if (result.Repo is not null)
        {
            NewRepoUrl = string.Empty;
            RepoAdded?.Invoke(result.Repo);
        }

        if (!result.IsSuccess)
            await _dialogs.ShowMessageAsync(Strings.ErrorTitle, ErrorMessages.For(result.Error!.Value));
    }

    [RelayCommand]
    private async Task RemoveRepoAsync(RepoRef repo)
    {
        // Si hay juegos que lo usan, el aviso los nombra, uno por línea: se quedarán sin repo.
        var users = _library.GamesUsingRepo(repo);
        var message = users.Count == 0
            ? string.Format(Strings.RemoveRepoConfirmMessage, repo)
            : string.Format(Strings.RemoveRepoUsedConfirmMessage, repo, string.Join("\n", users.Select(g => "• " + g.Name)));
        var confirmed = await _dialogs.ConfirmAsync(Strings.RemoveRepoConfirmTitle, message, Strings.RemoveButton);
        if (!confirmed)
            return;

        var result = _library.RemoveRepo(repo);
        Refresh();
        if (!result.IsSuccess)
            await _dialogs.ShowMessageAsync(Strings.ErrorTitle, ErrorMessages.For(result.Error!.Value));
    }

    private void Refresh()
    {
        Repos.Clear();
        foreach (var repo in _library.GetRepos())
            Repos.Add(repo);
        IsEmpty = Repos.Count == 0;
    }
}
