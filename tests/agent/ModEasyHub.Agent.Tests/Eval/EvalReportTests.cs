using ModEasyHub.Agent.Eval;

namespace ModEasyHub.Agent.Tests.Eval;

public sealed class EvalReportTests
{
    private static readonly DateOnly Date = new(2026, 12, 28);

    private static AgentRun Run(Grade? grade, int seconds = 10, AgentError? error = null, params Finding[] findings) =>
        new(grade, findings, 0, error, 4, TimeSpan.FromSeconds(seconds), 3000);

    private static CaseResult Result(params AgentRun[] runs) => new(EvalCases.All[0], new Grade(true, 0), runs);

    [Fact]
    public void Row_HasTheAveragesOfTheAgent()
    {
        var text = EvalReport.Render([Result(Run(new Grade(true, 1), 10), Run(new Grade(false, 0), 20))], "flash", Date);

        Assert.Contains("flash", text);
        Assert.Contains("2026-12-28", text);
        Assert.Contains("| 1 | Falta una dependencia obligatoria | Revisor | sí | 0 | 1/2 | 1 | 4 | 15 s | 3000 |", text);
        Assert.Contains("| | **Total** | | **1/1** | **0** | **1/2** | **1** | **4** | **15 s** | **3000** |", text);
    }

    /// <summary>They would make the agent look worse, or faster, than it is.</summary>
    [Fact]
    public void ProviderFailures_AreLeftOutOfTheNumbers_ButSaid()
    {
        var text = EvalReport.Render(
            [Result(Run(new Grade(true, 0), 10), Run(null, 1, AgentError.RateLimited))], "flash", Date);

        Assert.Contains("| 1/1 | 0 | 4 | 10 s | 3000 |", text);
        Assert.Contains("RateLimited", text);
    }

    [Fact]
    public void OnlyFailures_HasNoAverages() =>
        Assert.Contains("| 0/0 | 0 | - | - | - |", EvalReport.Render([Result(Run(null, 1, AgentError.Network))], "flash", Date));

    [Fact]
    public void Findings_AreListed_AndCannotBreakTheDocument()
    {
        var finding = new Finding("A | B\n# <b>title</b>", Severity.Likely, "R", []);

        var text = EvalReport.Render([Result(Run(new Grade(false, 1), 10, null, finding))], "flash", Date);

        Assert.Contains("`A | B # <b>title</b>`", text);
    }

    [Fact]
    public void WithoutAModel_OnlyHasTheRules()
    {
        var text = EvalReport.Render([Result()], null, Date);

        Assert.Contains("| 1 | Falta una dependencia obligatoria | Revisor | sí | 0 | - | - | - | - | - |", text);
    }
}
