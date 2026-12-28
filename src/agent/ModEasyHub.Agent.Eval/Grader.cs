namespace ModEasyHub.Agent.Eval;

/// <param name="FalseAlarms">Findings about something that is not wrong.</param>
public sealed record Grade(bool Solved, int FalseAlarms);

/// <summary>
/// Grades the agents and the fixed rules in the same way: by what the user reads. It only looks for names, so it cannot
/// tell whether the explanation is right: that is why the report lists the findings.
/// </summary>
public static class Grader
{
    public static Grade Grade(EvalCase evalCase, IReadOnlyList<Finding> findings)
    {
        if (evalCase.MustName.Count == 0)
            return new Grade(findings.Count == 0, findings.Count);

        var solved = findings.Any(f =>
            evalCase.MustName.All(name => Names(f, name)) && (!evalCase.MustBeLikely || f.Severity == Severity.Likely));
        var falseAlarms = findings.Count(f => !evalCase.MustName.Concat(evalCase.AlsoReal).Any(name => Names(f, name)));
        return new Grade(solved, falseAlarms);
    }

    /// <summary>Not in the evidence: quoting a line is not the same as saying what is wrong.</summary>
    private static bool Names(Finding finding, string name) =>
        finding.Title.Contains(name, StringComparison.OrdinalIgnoreCase)
        || finding.Reason.Contains(name, StringComparison.OrdinalIgnoreCase);
}
