using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Resources;
using ModEasyHub.Gui.Services;

namespace ModEasyHub.Gui.ViewModels;

/// <param name="checker">Comprueba los repos contra GitHub y actualiza <paramref name="registry"/>.</param>
/// <param name="registry">Lo que se sabe de cada repo (cargado de la caché al arrancar).</param>
public sealed partial class MainViewModel(
    GameLibrary library, IDialogService dialogs, ReleaseChecker checker, RepoRegistry registry) : ObservableObject
{
    /// <summary>Resultado de la última comprobación de cada repo (se acumula: una comprobación parcial no borra el resto).</summary>
    private readonly Dictionary<RepoRef, RepoCheckStatus> _lastCheck = [];

    /// <summary>Comprobaciones en marcha (puede haber más de una: al abrir y al añadir un repo).</summary>
    private int _checksRunning;

    /// <summary>Hay una comprobación de repos en marcha: las tarjetas dicen "Checking…". La interfaz sigue usable.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckForUpdatesCommand))]
    private bool _isChecking;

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
    [NotifyCanExecuteChangedFor(nameof(ChangeRepoCommand))]
    [NotifyCanExecuteChangedFor(nameof(CheckForUpdatesCommand))]
    private bool _isLoadFailed;

    public ObservableCollection<GameCardViewModel> Games { get; } = [];

    /// <summary>Tarjetas por fila (ver <see cref="GridLayout"/>).</summary>
    [ObservableProperty]
    private int _gridColumns = GridLayout.Default.Columns;

    /// <summary>Escala de la cabecera y de los márgenes.</summary>
    [ObservableProperty]
    private double _uiScale = GridLayout.Default.UiScale;

    /// <summary>Escala del contenido de cada tarjeta.</summary>
    [ObservableProperty]
    private double _cardScale = GridLayout.Default.CardScale;

    /// <summary>La ventana llama a esto al cambiar de tamaño, con su ancho.</summary>
    public void UpdateLayout(double windowWidth)
    {
        var layout = GridLayout.For(windowWidth);
        GridColumns = layout.Columns;
        UiScale = layout.UiScale;
        CardScale = layout.CardScale;
    }

    public string Title => Strings.MyGamesTitle;

    public string AddGameText => Strings.AddGameButton;

    public string EmptyStateText => Strings.EmptyState;

    public string ManageRepositoriesText => Strings.ManageRepositoriesButton;

    public string CheckForUpdatesText => Strings.CheckForUpdatesButton;

    /// <summary>Cuadrícula y botón de cabecera: ni con la lista vacía ni con la carga fallida.</summary>
    public bool ShowGames => !IsEmpty && !IsLoadFailed;

    public string LoadFailedText => Strings.LoadFailedMessage;

    public string ReloadText => Strings.ReloadButton;

    /// <summary>Carga la lista y, si la carga no falló, comprueba todos los repos.</summary>
    public async Task InitializeAsync()
    {
        await LoadAsync();
        if (!IsLoadFailed)
            await CheckAsync();
    }

    [RelayCommand]
    private Task ReloadAsync() => InitializeAsync();

    private async Task LoadAsync()
    {
        var outcome = library.Load();
        IsLoadFailed = outcome == LoadOutcome.Failed;
        Refresh();

        if (outcome == LoadOutcome.RecoveredFromCorruption)
            await dialogs.ShowMessageAsync(Strings.InfoTitle, Strings.CorruptConfigMessage);
    }

    /// <summary>
    /// Comprueba <paramref name="repos"/> (null = todos los de la lista), aplica el registro a la biblioteca
    /// (asignación automática, hash idéntico) y rehace las tarjetas. Los fallos de red no se lanzan: quedan
    /// en el estado de cada tarjeta.
    /// </summary>
    public async Task CheckAsync(IEnumerable<RepoRef>? repos = null)
    {
        var toCheck = (repos ?? library.GetRepos()).ToList();
        _checksRunning++;
        IsChecking = true;
        Refresh();
        try
        {
            var statuses = await checker.CheckAsync(toCheck, CancellationToken.None);
            foreach (var (repo, status) in statuses)
                _lastCheck[repo] = status;
        }
        finally
        {
            _checksRunning--;
            IsChecking = _checksRunning > 0;
            library.ApplyRegistry(registry);
            Refresh();
        }
    }

    private bool CanModify() => !IsLoadFailed;

    [RelayCommand(CanExecute = nameof(CanModify))]
    private async Task AddGameAsync()
    {
        var path = await dialogs.PickExeAsync();
        if (path is null)
            return;

        var result = library.Add(path);
        if (result.IsSuccess)
            library.ApplyRegistry(registry); // Sin red: con lo que ya se sabe de los repos.
        else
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
        // Un repo nuevo se comprueba en cuanto se añade, sin esperar a cerrar la ventana.
        repositories.RepoAdded += repo => _ = CheckAsync([repo]);
        await dialogs.ShowRepositoriesAsync(repositories);

        // Quitar un repo deja sin repo a sus juegos: al cerrar, los que tengan un único candidato
        // se reasignan (sin red) y las tarjetas se rehacen.
        library.ApplyRegistry(registry);
        Refresh();
    }

    private bool CanCheckForUpdates() => !IsLoadFailed && !IsChecking;

    [RelayCommand(CanExecute = nameof(CanCheckForUpdates))]
    private Task CheckForUpdatesAsync() => CheckAsync();

    /// <summary>
    /// "Change repository…" de la tarjeta: el selector solo ofrece los repos con paquete para el juego.
    /// Sin ninguno la opción está desactivada; si aun así se ejecuta (red de seguridad), avisa y no abre el selector. Elegir el mismo repo o cancelar no cambia nada.
    /// </summary>
    /// <summary>
    /// Si ningún repo de la lista tiene paquete para ese juego (también con la lista vacía), no hay nada que elegir:
    /// la opción sale desactivada en su tarjeta.
    /// </summary>
    private bool CanChangeRepo(GameCardViewModel? card) =>
        CanModify() && card is not null && library.CandidateRepos(card.Id, registry).Count > 0;

    [RelayCommand(CanExecute = nameof(CanChangeRepo))]
    private async Task ChangeRepoAsync(GameCardViewModel card)
    {
        var options = library.CandidateRepos(card.Id, registry);
        if (options.Count == 0)
        {
            await dialogs.ShowMessageAsync(Strings.InfoTitle, Strings.NoCandidateReposMessage);
            return;
        }

        var picked = await dialogs.PickRepoAsync(card.Name, options, card.Repo);
        if (picked is null || picked.Equals(card.Repo))
            return;

        var result = library.SetRepo(card.Id, picked);
        if (!result.IsSuccess)
            await dialogs.ShowMessageAsync(Strings.ErrorTitle, ErrorMessages.For(result.Error!.Value));

        // También tras un fallo: con SaveFailed el cambio queda en memoria y debe verse.
        Refresh();
    }

    private void Refresh()
    {
        Games.Clear();
        foreach (var item in library.GetGames())
            Games.Add(new GameCardViewModel(item, Evaluate(item), IsChecking)
            {
                ChangeRepoCommand = ChangeRepoCommand,
                RemoveCommand = RemoveGameCommand
            });
        IsEmpty = Games.Count == 0 && !IsLoadFailed;
        // Los repos con paquete para cada juego pueden haber cambiado (carga, comprobación, ventana de repos).
        ChangeRepoCommand.NotifyCanExecuteChanged();
    }

    private ModStatusInfo Evaluate(GameItem item)
    {
        var candidates = library.CandidateRepos(item.Game.Id, registry);
        // El repo cuyo resultado cuenta: el asignado o, sin asignar, el único candidato (ver ModStatus.Evaluate).
        var repo = item.Game.Repo ?? (candidates.Count == 1 ? candidates[0] : null);
        RepoCheckStatus? check = repo is not null && _lastCheck.TryGetValue(repo, out var status) ? status : null;
        return ModStatus.Evaluate(item, candidates, registry, check);
    }
}
