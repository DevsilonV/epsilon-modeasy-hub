using ModEasyHub.Agent;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Mods;
using ModEasyHub.Gui.Resources;
using ModEasyHub.Gui.Services;

namespace ModEasyHub.Gui.ViewModels;

/// <summary>
/// Reviews a package with the AI before it is installed, and asks the user only if it finds problems. Without
/// settings or permission, or if the AI fails, the package is installed as if there were no review.
/// </summary>
/// <remarks>Used from the interface thread, like <see cref="ModUpdater.UpdateAsync"/>. One review at a time.</remarks>
public sealed class PackageReviewer(
    IDialogService dialogs, ConsentStore consent, Func<AgentSettingsResult> readSettings,
    Func<AgentSettings, IReviewer> createReviewer) : IPackageReviewer
{
    /// <summary>Set only while the AI works: before and after, there is nothing to skip.</summary>
    private CancellationTokenSource? _skip;

    /// <summary>What the AI is doing now, ready to be shown.</summary>
    public event Action<string>? Progressed;

    public async Task<ReviewDecision> ReviewAsync(Game game, string zipPath, CancellationToken ct)
    {
        if (readSettings().Settings is not { } settings || !await HasConsentAsync(settings))
            return ReviewDecision.Install;

        var result = await AskAsync(createReviewer(settings), game, zipPath, ct);
        if (result?.Report is not { Findings.Count: > 0 } report)
            return ReviewDecision.Install;

        return await dialogs.ShowReviewAsync(new ReviewViewModel(game, report, result.Steps))
            ? ReviewDecision.Install
            : ReviewDecision.Cancel;
    }

    /// <summary>Installs without waiting for the AI. Does nothing if it is not working.</summary>
    public void Skip() => _skip?.Cancel();

    /// <summary>Null if the user skipped the review or cancelled, even if the result was already there.</summary>
    private async Task<AgentResult?> AskAsync(IReviewer reviewer, Game game, string zipPath, CancellationToken ct)
    {
        using var skip = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _skip = skip;
        try
        {
            // Progress<T> brings each step to the interface thread; the work, reading the zip included, goes in another.
            var progress = new Progress<AgentProgress>(p => Progressed?.Invoke(AgentTexts.Reviewing(p)));
            var result = await Task.Run(() => reviewer.ReviewAsync(game, zipPath, progress, skip.Token), CancellationToken.None);
            return skip.IsCancellationRequested ? null : result;
        }
        finally
        {
            _skip = null;
        }
    }

    /// <summary>Asked only once: unlike in the diagnosis, the user came to install mods, not to use the AI.</summary>
    private async Task<bool> HasConsentAsync(AgentSettings settings)
    {
        if (consent.Read(settings.Endpoint) is { } answer)
            return answer;

        var accepted = await dialogs.ConfirmAsync(
            Strings.AiConsentTitle, string.Format(Strings.AiReviewConsentMessage, settings.Endpoint.Host),
            Strings.AiConsentButton, Strings.InstallWithoutReviewButton);
        consent.Save(settings.Endpoint, accepted);
        return accepted;
    }
}
