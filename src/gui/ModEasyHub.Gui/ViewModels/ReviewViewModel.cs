using ModEasyHub.Agent;
using ModEasyHub.Core.Games;
using ModEasyHub.Gui.Resources;

namespace ModEasyHub.Gui.ViewModels;

/// <summary>The warning of the Reviewer: the problems of a package that is about to be installed.</summary>
public sealed class ReviewViewModel(Game game, AgentReport report, IReadOnlyList<AgentStep> steps)
{
    public string Title => string.Format(Strings.ReviewTitle, game.Name);

    public string IntroText => Strings.ReviewIntro;

    public IReadOnlyList<FindingViewModel> Findings { get; } = report.Findings
        .Select(f => FindingViewModel.From(f, Strings.ReviewLikelyLabel, Strings.ReviewPossibleLabel))
        .ToList();

    public IReadOnlyList<string> Steps { get; } = steps.Select(AgentTexts.For).ToList();

    public bool HasSteps => Steps.Count > 0;

    public string StepsTitle => string.Format(Strings.DiagnosisStepsTitle, Steps.Count);

    public string DisclaimerText => Strings.DiagnosisDisclaimer;

    public string InstallAnywayText => Strings.InstallAnywayButton;

    public string CancelText => Strings.CancelButton;
}
