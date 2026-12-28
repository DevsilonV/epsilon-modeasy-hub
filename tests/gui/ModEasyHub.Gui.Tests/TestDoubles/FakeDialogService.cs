using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Services;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests.TestDoubles;

public sealed class FakeDialogService : IDialogService
{
    public string? PathToPick { get; set; }

    public int PickCalls { get; private set; }

    /// <summary>Si se asigna, PickExeAsync espera a que se complete (para probar la reentrada).</summary>
    public TaskCompletionSource<string?>? PickGate { get; set; }

    public List<(string Title, string Message)> Messages { get; } = [];

    public Task ShowMessageAsync(string title, string message)
    {
        Messages.Add((title, message));
        return Task.CompletedTask;
    }

    public bool ConfirmResult { get; set; }

    public int ConfirmCalls { get; private set; }

    public string? LastConfirmMessage { get; private set; }

    public string? LastConfirmCancelText { get; private set; }

    public Task<bool> ConfirmAsync(string title, string message, string confirmText, string? cancelText = null)
    {
        ConfirmCalls++;
        LastConfirmMessage = message;
        LastConfirmCancelText = cancelText;
        return Task.FromResult(ConfirmResult);
    }

    public Task<string?> PickExeAsync()
    {
        PickCalls++;
        return PickGate?.Task ?? Task.FromResult(PathToPick);
    }

    public List<RepositoriesViewModel> RepositoriesShown { get; } = [];

    /// <summary>Si se asigna, se ejecuta mientras la ventana de repos está "abierta".</summary>
    public Func<RepositoriesViewModel, Task>? WhileRepositoriesOpen { get; set; }

    public async Task ShowRepositoriesAsync(RepositoriesViewModel vm)
    {
        RepositoriesShown.Add(vm);
        if (WhileRepositoriesOpen is not null)
            await WhileRepositoriesOpen(vm);
    }

    /// <summary>Repo que "elige" el usuario en el selector; null = cancelar.</summary>
    public RepoRef? RepoToPick { get; set; }

    public List<(string GameName, IReadOnlyList<RepoRef> Options, RepoRef? Current)> RepoPicks { get; } = [];

    public Task<RepoRef?> PickRepoAsync(string gameName, IReadOnlyList<RepoRef> options, RepoRef? current)
    {
        RepoPicks.Add((gameName, options, current));
        return Task.FromResult(RepoToPick);
    }

    public List<string> OpenedUrls { get; } = [];

    /// <summary>Si es verdadero, abrir el navegador falla (sistema sin navegador ni xdg-open).</summary>
    public bool ThrowOnOpenInBrowser { get; set; }

    public Task OpenInBrowserAsync(string url)
    {
        if (ThrowOnOpenInBrowser)
            throw new InvalidOperationException("No browser (test double).");
        OpenedUrls.Add(url);
        return Task.CompletedTask;
    }

    public List<DiagnosisViewModel> DiagnosesShown { get; } = [];

    /// <summary>Like the real window: starts the diagnosis when it opens.</summary>
    public async Task ShowDiagnosisAsync(DiagnosisViewModel vm)
    {
        DiagnosesShown.Add(vm);
        await vm.RunAsync();
    }

    /// <summary>What the user answers to the warning of the Reviewer: true, "Install anyway".</summary>
    public bool InstallAnyway { get; set; }

    public List<ReviewViewModel> ReviewsShown { get; } = [];

    /// <summary>Runs while the warning is "open".</summary>
    public Action? WhileReviewOpen { get; set; }

    public Task<bool> ShowReviewAsync(ReviewViewModel vm)
    {
        ReviewsShown.Add(vm);
        WhileReviewOpen?.Invoke();
        return Task.FromResult(InstallAnyway);
    }

    public List<string> Copied { get; } = [];

    public Task CopyTextAsync(string text)
    {
        Copied.Add(text);
        return Task.CompletedTask;
    }
}
