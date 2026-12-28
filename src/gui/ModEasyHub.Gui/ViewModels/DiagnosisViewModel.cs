using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModEasyHub.Agent;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Inspection;
using ModEasyHub.Gui.Resources;
using ModEasyHub.Gui.Services;

namespace ModEasyHub.Gui.ViewModels;

/// <param name="IsLikely">Probable cause; if not, only possibly related.</param>
public sealed record FindingViewModel(string Label, bool IsLikely, string Title, string Reason, IReadOnlyList<string> Evidence)
{
    public static FindingViewModel From(Finding finding, string likelyLabel, string possibleLabel) => new(
        finding.Severity == Severity.Likely ? likelyLabel : possibleLabel,
        finding.Severity == Severity.Likely, finding.Title, finding.Reason,
        finding.Evidence.Select(e => string.Format(Strings.DiagnosisEvidence, e.Quote.Trim())).ToList());
}

/// <summary>The diagnosis window: first the steps of the Doctor as it works, then its report or the error.</summary>
/// <param name="isStale">The mods changed after the log was written.</param>
public sealed partial class DiagnosisViewModel(
    Game game, BepInExLog log, LogSummary summary, bool isStale, IDoctor doctor, IDialogService dialogs) : ObservableObject
{
    private readonly CancellationTokenSource _cancel = new();

    /// <summary>The window must close: the user cancelled or pressed "Close".</summary>
    public event Action? CloseRequested;

    /// <summary>While it runs, the steps so far; then, all of them and whether they failed.</summary>
    public ObservableCollection<string> Steps { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFinished))]
    [NotifyPropertyChangedFor(nameof(HasReport))]
    [NotifyPropertyChangedFor(nameof(HasSteps))]
    [NotifyPropertyChangedFor(nameof(StepsTitle))]
    private bool _isRunning = true;

    public bool IsFinished => !IsRunning;

    /// <summary>Instead of findings: no problems, or the error.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string _message = string.Empty;

    public bool HasMessage => Message.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReport))]
    private bool _isError;

    /// <summary>The AI gave an answer, with or without problems.</summary>
    public bool HasReport => IsFinished && !IsError;

    [ObservableProperty]
    private IReadOnlyList<FindingViewModel> _findings = [];

    /// <summary>Numbered.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSuggestions))]
    private IReadOnlyList<string> _suggestions = [];

    public bool HasSuggestions => Suggestions.Count > 0;

    public bool HasSteps => IsFinished && Steps.Count > 0;

    public string Title => string.Format(Strings.DiagnosisTitle, game.Name);

    /// <summary>Date of the log and number of errors and warnings; without them if there are too many to count.</summary>
    public string LogInfo { get; } = DescribeLog(log, summary);

    /// <summary>Reasons to distrust the log. Empty if there are none.</summary>
    public string Notice { get; } = string.Join("\n", new[]
    {
        isStale ? Strings.DiagnosisStaleLog : null,
        log.IsTruncated ? Strings.DiagnosisLogTruncated : null
    }.OfType<string>());

    public bool HasNotice => Notice.Length > 0;

    /// <summary>"Investigating…", or how long the provider asks to wait.</summary>
    [ObservableProperty]
    private string _runningText = Strings.DiagnosisRunningText;

    public string SuggestionsTitle => Strings.DiagnosisSuggestionsTitle;

    public string StepsTitle => string.Format(Strings.DiagnosisStepsTitle, Steps.Count);

    public string DisclaimerText => Strings.DiagnosisDisclaimer;

    public string CancelText => Strings.CancelButton;

    public string CopyText => Strings.CopyButton;

    public string CloseText => Strings.CloseButton;

    /// <summary>The window calls it when it opens.</summary>
    public async Task RunAsync()
    {
        // Progress<T> brings each step to the interface thread. One that arrives late is already in the result.
        var progress = new Progress<AgentProgress>(p =>
        {
            if (!IsRunning)
                return;
            RunningText = AgentTexts.Running(p);
            if (p.Step is not null)
                Steps.Add(AgentTexts.For(p.Step));
        });
        var result = await doctor.DiagnoseAsync(game, log, progress, _cancel.Token);
        if (result.Error == AgentError.Cancelled)
        {
            CloseRequested?.Invoke();
            return;
        }

        IsError = result.Report is null;
        if (result.Report is { } report)
            ShowReport(report);
        else
            Message = AgentTexts.For(result.Error ?? AgentError.NoReport);
        ShowSteps(result.Steps);
    }

    private void ShowReport(AgentReport report)
    {
        Findings = report.Findings
            .Select(f => FindingViewModel.From(f, Strings.DiagnosisLikelyLabel, Strings.DiagnosisPossibleLabel))
            .ToList();
        Suggestions = report.Findings
            .Select(f => f.Suggestion?.Trim())
            .Where(s => !string.IsNullOrEmpty(s))
            .Distinct()
            .Select((s, i) => $"{i + 1}. {s}")
            .ToList();
        if (report.Findings.Count == 0)
            Message = report.DiscardedFindings == 0 ? Strings.DiagnosisNoProblems : Strings.DiagnosisUnproven;
    }

    private void ShowSteps(IReadOnlyList<AgentStep> steps)
    {
        IsRunning = false;
        Steps.Clear();
        foreach (var step in steps)
            Steps.Add(AgentTexts.For(step));
        OnPropertyChanged(nameof(HasSteps));
        OnPropertyChanged(nameof(StepsTitle));
    }

    /// <summary>"Cancel", or the window was closed. Once finished it does nothing.</summary>
    [RelayCommand]
    public void Cancel() => _cancel.Cancel();

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke();

    [RelayCommand]
    private async Task CopyAsync()
    {
        try
        {
            await dialogs.CopyTextAsync(ReportText());
        }
        catch (Exception)
        {
            // The clipboard belongs to the system and may be busy: the report is still in the window.
        }
    }

    private string ReportText()
    {
        var lines = new List<string> { Title, LogInfo };
        if (HasNotice)
            lines.Add(Notice);
        if (HasMessage)
            lines.AddRange(["", Message]);
        foreach (var finding in Findings)
            lines.AddRange(["", $"[{finding.Label}] {finding.Title}", finding.Reason, .. finding.Evidence]);
        if (HasSuggestions)
            lines.AddRange(["", SuggestionsTitle, .. Suggestions]);
        if (HasSteps)
            lines.AddRange(["", StepsTitle, .. Steps.Select(s => "- " + s)]);
        lines.AddRange(["", DisclaimerText]);
        return string.Join(Environment.NewLine, lines);
    }

    private static string DescribeLog(BepInExLog log, LogSummary summary)
    {
        var date = log.WrittenAt.ToString("MMM d, yyyy HH:mm", CultureInfo.InvariantCulture);
        if (summary.OmittedIssues > 0)
            return string.Format(Strings.DiagnosisLogDate, date);
        var warnings = summary.Issues.Where(i => i.Level == LogLevel.Warning).Sum(i => i.Count);
        return string.Format(Strings.DiagnosisLogInfo, date, summary.Issues.Sum(i => i.Count) - warnings, warnings);
    }
}
