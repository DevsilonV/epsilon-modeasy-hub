using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Resources;

namespace ModEasyHub.Gui.ViewModels;

/// <param name="isChecking">Hay una comprobación de repos en marcha: la tarjeta dice "Checking…" en vez del estado.</param>
public sealed partial class GameCardViewModel(GameItem item, ModStatusInfo status, bool isChecking) : ObservableObject
{
    public ModStatusInfo Status => status;

    /// <summary>Estado de los mods. Vacío si el .exe no se encuentra (ya lo dice <see cref="NotFoundText"/>).</summary>
    public string StatusText =>
        status.State == ModState.ExeNotFound ? string.Empty
        : isChecking ? Strings.CheckingText
        : ModStatusTexts.For(status);

    public bool HasStatusText => StatusText.Length > 0;

    /// <summary>La línea de estado; mientras se actualiza, su sitio lo ocupa el progreso.</summary>
    public bool ShowStatus => HasStatusText && !IsUpdating;

    /// <summary>Estados que indican un problema: se muestran resaltados.</summary>
    public bool IsStatusWarning =>
        !isChecking && status.State is ModState.CheckFailed or ModState.AmbiguousPackage;

    // --- Instalar / actualizar ---

    /// <summary>Hay una actualización en marcha en la app (en esta tarjeta o en otra): ninguna tarjeta puede empezar otra.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanUpdate))]
    private bool _isBusy;

    /// <summary>Esta tarjeta se está actualizando: se ve el progreso en vez del estado y del botón.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowStatus))]
    [NotifyPropertyChangedFor(nameof(ShowUpdateButton))]
    private bool _isUpdating;

    /// <summary>En la fase de descarga (barra con porcentaje y botón Cancel); si no, revisando o instalando (barra indeterminada).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCancel))]
    private bool _isDownloading;

    /// <summary>An AI is looking at the package: "Skip review" and "Cancel".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCancel))]
    private bool _isReviewing;

    /// <summary>Until it starts installing: an install is never cut half-way.</summary>
    public bool CanCancel => IsDownloading || IsReviewing;

    /// <summary>Porcentaje descargado, de 0 a 100.</summary>
    [ObservableProperty]
    private double _progressValue;

    [ObservableProperty]
    private string _progressText = string.Empty;

    /// <summary>"Install mods" si nunca se instaló nada; "Update mods" en el resto.</summary>
    public string UpdateButtonText =>
        status.State == ModState.NotInstalled ? Strings.InstallModsButton : Strings.UpdateModsButton;

    /// <summary>El botón se ve si hay paquete para el juego (aunque ya esté al día) y no se está actualizando.</summary>
    public bool ShowUpdateButton =>
        !IsUpdating && status.State is ModState.NotInstalled or ModState.UpdateAvailable or ModState.UpToDate;

    /// <summary>Solo se puede instalar o actualizar si hay algo nuevo y no hay otra actualización en marcha.</summary>
    public bool CanUpdate =>
        !IsBusy && status.State is ModState.NotInstalled or ModState.UpdateAvailable;

    /// <summary>Empieza a mostrar el progreso de una actualización de esta tarjeta.</summary>
    public void StartUpdate()
    {
        IsUpdating = true;
        ReportProgress(new UpdateProgress(UpdatePhase.Downloading, 0, 0));
    }

    public void ReportProgress(UpdateProgress progress)
    {
        IsDownloading = progress.Phase == UpdatePhase.Downloading;
        IsReviewing = progress.Phase == UpdatePhase.Reviewing;
        if (IsDownloading)
        {
            ProgressValue = progress.TotalBytes > 0
                ? Math.Clamp(100.0 * progress.Bytes / progress.TotalBytes, 0, 100)
                : 0;
            ProgressText = string.Format(Strings.DownloadingText, (int)ProgressValue);
        }
        else
        {
            ProgressValue = 100;
            ProgressText = IsReviewing ? Strings.ReviewingText : Strings.InstallingText;
        }
    }

    /// <summary>What the Reviewer is doing. Ignored outside of the review: it may arrive late.</summary>
    public void ReportReview(string text)
    {
        if (IsReviewing)
            ProgressText = text;
    }

    public string CancelText => Strings.CancelButton;

    public string SkipReviewText => Strings.SkipReviewButton;

    // --- Datos del juego ---

    public Game Game => item.Game;

    public Guid Id => item.Game.Id;

    public string Name => item.Game.Name;

    /// <summary>Repo asignado al juego, o null.</summary>
    public RepoRef? Repo => item.Game.Repo;

    /// <summary>
    /// Comandos de MainViewModel para el menú "⋮" y el botón de actualizar (reciben la tarjeta como parámetro). Van en la
    /// tarjeta porque el menú se abre en un popup aparte, donde una vinculación a la ventana (<c>$parent[Window]</c>) puede no resolverse.
    /// </summary>
    public ICommand? ChangeRepoCommand { get; init; }

    public ICommand? DiagnoseCommand { get; init; }

    public ICommand? RemoveCommand { get; init; }

    public ICommand? UpdateCommand { get; init; }

    public ICommand? CancelUpdateCommand { get; init; }

    public ICommand? SkipReviewCommand { get; init; }

    public string ChangeRepoText => Strings.ChangeRepoMenuItem;

    public string DiagnoseText => Strings.DiagnoseMenuItem;

    public string MoreOptionsTooltip => Strings.MoreOptionsTooltip;

    /// <summary>Ruta completa del .exe; se muestra como tooltip.</summary>
    public string ExePath => item.Game.ExePath;

    public string RemoveText => Strings.RemoveButton;

    public bool IsNotFound => item.Status == GameStatus.NotFound;

    /// <summary>Ruta del icono guardado del juego, o null. Se conserva aunque el .exe se haya perdido.</summary>
    public string? IconPath => item.IconPath;

    public bool HasIcon => IconPath is not null;

    public string NotFoundText => Strings.NotFoundLabel;
}
