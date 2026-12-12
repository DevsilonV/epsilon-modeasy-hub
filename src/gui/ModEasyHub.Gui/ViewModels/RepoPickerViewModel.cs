using CommunityToolkit.Mvvm.ComponentModel;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Resources;

namespace ModEasyHub.Gui.ViewModels;

/// <summary>
/// Selector "Choose a repository for {game}": only the repos with a package for that game.
/// Starts on the current repo if it is among the options; otherwise nothing is selected and OK is disabled.
/// </summary>
public sealed partial class RepoPickerViewModel(string gameName, IReadOnlyList<RepoRef> options, RepoRef? current)
    : ObservableObject
{
    public string Title => string.Format(Strings.PickRepoTitle, gameName);

    public IReadOnlyList<RepoRef> Options => options;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm))]
    private RepoRef? _selected = current is not null && options.Contains(current) ? current : null;

    public bool CanConfirm => Selected is not null;

    public string OkText => Strings.OkButton;

    public string CancelText => Strings.CancelButton;
}
