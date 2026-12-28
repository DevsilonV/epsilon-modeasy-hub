using ModEasyHub.Agent;
using ModEasyHub.Gui.Resources;

namespace ModEasyHub.Gui.ViewModels;

/// <summary>Texts for what the agents do and for their errors.</summary>
public static class AgentTexts
{
    private const int MaxArgumentLength = 80;

    public static string For(AgentError error) => error switch
    {
        AgentError.KeyRejected => Strings.AiErrorKeyRejected,
        AgentError.RateLimited => Strings.AiErrorRateLimited,
        AgentError.Network => Strings.AiErrorNetwork,
        AgentError.TimedOut => Strings.AiErrorTimedOut,
        AgentError.NoReport => Strings.AiErrorNoReport,
        _ => Strings.AiErrorProvider
    };

    /// <summary>The line next to the progress bar.</summary>
    public static string Running(AgentProgress progress) => progress.Wait is { } wait
        ? string.Format(Strings.DiagnosisWaitingText, Math.Ceiling(wait.TotalSeconds))
        : Strings.DiagnosisRunningText;

    /// <summary>The line of the card: the current step, because there is no room for a list.</summary>
    public static string Reviewing(AgentProgress progress) =>
        progress.Step is { } step ? For(step)
        : progress.Wait is not null ? Running(progress)
        : Strings.ReviewingText;

    public static string For(AgentStep step)
    {
        var text = step.Tool switch
        {
            "list_mods" => Strings.StepListMods,
            "read_dependencies" => string.Format(Strings.StepReadDependencies, Argument(step, "mod")),
            "check_patches" => string.Format(Strings.StepCheckPatches, Argument(step, "mod")),
            "game_info" => Strings.StepGameInfo,
            "log_summary" => Strings.StepLogSummary,
            "read_log_lines" => string.Format(Strings.StepReadLogLines, Argument(step, "from"), Argument(step, "to")),
            AgentRunner.ReportTool => Strings.StepReport,
            _ => string.Format(Strings.StepUnknown, Shorten(step.Tool))
        };
        return step.Failed ? string.Format(Strings.StepFailed, text) : text;
    }

    private static string Argument(AgentStep step, string name) =>
        step.Arguments.TryGetValue(name, out var value) ? Shorten(value) : "?";

    /// <summary>The model writes these: they could be long or have several lines.</summary>
    private static string Shorten(string text)
    {
        text = text.ReplaceLineEndings(" ");
        return text.Length > MaxArgumentLength ? text[..MaxArgumentLength] + "…" : text;
    }
}
