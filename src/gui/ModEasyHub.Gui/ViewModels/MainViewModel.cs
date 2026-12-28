using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModEasyHub.Core.AppUpdates;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Resources;
using ModEasyHub.Gui.Services;

namespace ModEasyHub.Gui.ViewModels;

/// <param name="checker">Comprueba los repos contra GitHub y actualiza <paramref name="registry"/>.</param>
/// <param name="registry">Lo que se sabe de cada repo (cargado de la caché al arrancar).</param>
/// <param name="updater">Instala o actualiza los mods de un juego (uno cada vez).</param>
/// <param name="appUpdates">Mira si hay una versión más nueva del programa.</param>
/// <param name="currentVersion">Versión del programa; <c>null</c> en la versión de desarrollo ("dev").</param>
/// <param name="diagnosis">Runs the Doctor on a game ("Diagnose problems…").</param>
/// <param name="reviewer">The one <paramref name="updater"/> uses: its steps are shown on the card, and it can be skipped.</param>
public sealed partial class MainViewModel(
    GameLibrary library, IDialogService dialogs, ReleaseChecker checker, RepoRegistry registry, ModUpdater updater,
    AppUpdateChecker appUpdates, AppVersion? currentVersion, DiagnosisLauncher diagnosis, PackageReviewer reviewer)
    : ObservableObject
{
    /// <summary>Resultado de la última comprobación de cada repo (se acumula: una comprobación parcial no borra el resto).</summary>
    private readonly Dictionary<RepoRef, RepoCheckStatus> _lastCheck = [];

    /// <summary>Comprobaciones en marcha (puede haber más de una: al abrir y al añadir un repo).</summary>
    private int _checksRunning;

    /// <summary>Tarjeta que se está actualizando: <see cref="Refresh"/> la reutiliza para no perder el progreso.</summary>
    private GameCardViewModel? _updatingCard;

    /// <summary>Cancela la descarga o la revisión en marcha; null si no hay actualización.</summary>
    private CancellationTokenSource? _updateCts;

    /// <summary>
    /// Hay una actualización en marcha: se bloquea todo lo que modifica la lista o los archivos (actualizar otra
    /// tarjeta, añadir o quitar juegos, cambiar de repo, gestionar repos y recargar). "Check for updates" sigue disponible.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddGameCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveGameCommand))]
    [NotifyCanExecuteChangedFor(nameof(ManageRepositoriesCommand))]
    [NotifyCanExecuteChangedFor(nameof(ChangeRepoCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReloadCommand))]
    [NotifyCanExecuteChangedFor(nameof(UpdateModsCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelUpdateCommand))]
    [NotifyCanExecuteChangedFor(nameof(DiagnoseCommand))]
    private bool _isBusy;

    partial void OnIsBusyChanged(bool value)
    {
        foreach (var card in Games)
            card.IsBusy = value;
    }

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
    [NotifyCanExecuteChangedFor(nameof(UpdateModsCommand))]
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

    /// <summary>Versión junto al título: "v0.3.0", o "dev" si se ejecuta desde el código fuente.</summary>
    public string VersionText => currentVersion is null ? Strings.DevVersionLabel : $"v{currentVersion}";

    public string AddGameText => Strings.AddGameButton;

    public string EmptyStateText => Strings.EmptyState;

    public string ManageRepositoriesText => Strings.ManageRepositoriesButton;

    public string CheckForUpdatesText => Strings.CheckForUpdatesButton;

    /// <summary>Cuadrícula y botón de cabecera: ni con la lista vacía ni con la carga fallida.</summary>
    public bool ShowGames => !IsEmpty && !IsLoadFailed;

    public string LoadFailedText => Strings.LoadFailedMessage;

    public string ReloadText => Strings.ReloadButton;

    /// <summary>Versión más nueva del programa, si la hay: muestra el aviso de abajo a la derecha.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowUpdateNotice))]
    [NotifyPropertyChangedFor(nameof(UpdateNoticeTitle))]
    [NotifyPropertyChangedFor(nameof(UpdateNoticeMessage))]
    private AppUpdate? _availableUpdate;

    public bool ShowUpdateNotice => AvailableUpdate is not null;

    public string UpdateNoticeTitle =>
        AvailableUpdate is null ? string.Empty : string.Format(Strings.UpdateNoticeTitle, AvailableUpdate.Latest);

    public string UpdateNoticeMessage =>
        AvailableUpdate is null ? string.Empty : string.Format(Strings.UpdateNoticeMessage, AvailableUpdate.Current);

    public string UpdateNoticeLinkText => Strings.UpdateNoticeLink;

    /// <summary>La ✕ del aviso. No se guarda: si sigue habiendo versión nueva, vuelve a salir al abrir.</summary>
    [RelayCommand]
    private void DismissUpdateNotice() => AvailableUpdate = null;

    [RelayCommand]
    private async Task OpenUpdatePage()
    {
        if (AvailableUpdate is null)
            return;

        try
        {
            await dialogs.OpenInBrowserAsync(AvailableUpdate.ReleaseUrl);
        }
        catch (Exception)
        {
            // Sin navegador (o sin xdg-open en Linux): el aviso sigue a la vista; no se cierra la app.
        }
    }

    /// <summary>
    /// Carga la lista y, si la carga no falló, comprueba todos los repos. La versión del programa se consulta a la
    /// vez, desde el principio, para no retrasar nada y para avisar aunque la lista no cargue.
    /// </summary>
    public async Task InitializeAsync()
    {
        var appUpdate = CheckAppUpdateAsync();
        await LoadAsync();
        if (!IsLoadFailed)
        {
            await RecoverAsync();
            await CheckAsync();
        }

        await appUpdate;
    }

    private async Task CheckAppUpdateAsync() =>
        AvailableUpdate = await appUpdates.CheckAsync(currentVersion, CancellationToken.None);

    /// <summary>
    /// Deals with updates interrupted by a crash or a closed app (see <see cref="ModUpdater.RecoverAll"/>)
    /// and tells the user in a single message, one line per game.
    /// </summary>
    private async Task RecoverAsync()
    {
        var results = updater.RecoverAll();
        if (results.Count == 0)
            return;

        Refresh();
        var lines = results.Select(r => string.Format(r.Outcome.Kind switch
        {
            RecoveryKind.RolledBack => Strings.RecoveryRolledBackMessage,
            RecoveryKind.Completed => Strings.RecoveryCompletedMessage,
            _ => Strings.RecoveryFailedMessage
        }, r.Game.Name));
        await dialogs.ShowMessageAsync(Strings.InfoTitle, string.Join(Environment.NewLine, lines));
    }

    private bool CanReload() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanReload))]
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

    private bool CanModify() => !IsLoadFailed && !IsBusy;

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

    private bool CanUpdateMods(GameCardViewModel? card) => CanModify() && card is { CanUpdate: true };

    /// <summary>
    /// "Install mods" / "Update mods" de la tarjeta, sin confirmación (salvo que el Revisor vea problemas). Al terminar: aviso de éxito, mensaje del error
    /// o nada si se canceló; siempre se rehacen las tarjetas.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanUpdateMods))]
    private async Task UpdateModsAsync(GameCardViewModel card)
    {
        _updateCts = new CancellationTokenSource();
        _updatingCard = card;
        card.StartUpdate();
        IsBusy = true;
        reviewer.Progressed += card.ReportReview;

        UpdateResult result;
        try
        {
            // Progress<T> devuelve cada aviso al hilo de la interfaz.
            var progress = new Progress<UpdateProgress>(card.ReportProgress);
            result = await updater.UpdateAsync(card.Id, progress, _updateCts.Token);
        }
        finally
        {
            reviewer.Progressed -= card.ReportReview;
            _updatingCard = null;
            _updateCts.Dispose();
            _updateCts = null;
            IsBusy = false;
            Refresh();
        }

        if (result.IsSuccess)
            await dialogs.ShowMessageAsync(
                Strings.UpdateDoneTitle, string.Format(Strings.UpdateDoneMessage, card.Name, result.Installed!.Tag));
        else if (result.Error != UpdateError.Cancelled)
            await dialogs.ShowMessageAsync(Strings.ErrorTitle, UpdateErrorMessages.For(result));
    }

    private bool CanCancelUpdate() => IsBusy;

    /// <summary>Cancela la descarga o la revisión. Si ya se está instalando, no tiene efecto: la instalación nunca se corta a medias.</summary>
    [RelayCommand(CanExecute = nameof(CanCancelUpdate))]
    private void CancelUpdate() => _updateCts?.Cancel();

    /// <summary>"Skip review": installs now, without waiting for the AI.</summary>
    [RelayCommand]
    private void SkipReview() => reviewer.Skip();

    /// <summary>Also without the .exe: the log and the mods may still be there. Not while mods are being changed.</summary>
    private bool CanDiagnose() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanDiagnose))]
    private Task DiagnoseAsync(GameCardViewModel card) => diagnosis.RunAsync(card.Game);

    private void Refresh()
    {
        Games.Clear();
        foreach (var item in library.GetGames())
        {
            // La tarjeta que se está actualizando se mantiene (con su progreso), aunque su estado quede sin rehacer.
            if (_updatingCard is not null && item.Game.Id == _updatingCard.Id)
            {
                Games.Add(_updatingCard);
                continue;
            }

            Games.Add(new GameCardViewModel(item, Evaluate(item), IsChecking)
            {
                ChangeRepoCommand = ChangeRepoCommand,
                RemoveCommand = RemoveGameCommand,
                DiagnoseCommand = DiagnoseCommand,
                UpdateCommand = UpdateModsCommand,
                CancelUpdateCommand = CancelUpdateCommand,
                SkipReviewCommand = SkipReviewCommand,
                IsBusy = IsBusy
            });
        }
        IsEmpty = Games.Count == 0 && !IsLoadFailed;
        // Los repos con paquete y el estado de cada juego pueden haber cambiado (carga, comprobación, ventana de repos).
        ChangeRepoCommand.NotifyCanExecuteChanged();
        UpdateModsCommand.NotifyCanExecuteChanged();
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
