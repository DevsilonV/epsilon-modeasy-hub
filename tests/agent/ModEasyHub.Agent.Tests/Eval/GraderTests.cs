using ModEasyHub.Agent.Eval;

namespace ModEasyHub.Agent.Tests.Eval;

public sealed class GraderTests
{
    private static EvalCase Case(string[] mustName, string[]? alsoReal = null, bool likely = false) =>
        new(1, "Case", AgentKind.Doctor, "Game", mustName, alsoReal ?? [], likely, _ => { });

    private static Finding Finding(string title, string reason = "R", Severity severity = Severity.Likely, string quote = "Q") =>
        new(title, severity, reason, [new Evidence("r1", quote)]);

    [Fact]
    public void NamesEverything_IsSolved_InTitleOrReason_AnyCase() =>
        Assert.Equal(new Grade(true, 0), Grader.Grade(Case(["ModA", "ModB"]), [Finding("moda fails", "It needs a newer ModB.")]));

    [Fact]
    public void NamesSplitInTwoFindings_IsNotSolved() =>
        Assert.Equal(new Grade(false, 0), Grader.Grade(Case(["ModA", "ModB"]), [Finding("ModA fails"), Finding("ModB fails")]));

    [Fact]
    public void NameOnlyInTheQuote_DoesNotCount() =>
        Assert.Equal(new Grade(false, 1), Grader.Grade(Case(["ModA"]), [Finding("ModB fails", quote: "ModA")]));

    [Fact]
    public void NoFindings_IsNotSolved_IfThereIsAProblem() =>
        Assert.Equal(new Grade(false, 0), Grader.Grade(Case(["ModA"]), []));

    [Fact]
    public void SomethingElse_IsAFalseAlarm_EvenIfSolved() =>
        Assert.Equal(new Grade(true, 1), Grader.Grade(Case(["ModA"]), [Finding("ModA fails"), Finding("ModC is old")]));

    [Fact]
    public void AnotherRealProblem_IsNotAFalseAlarm_NorSolvesTheCase() =>
        Assert.Equal(new Grade(false, 0), Grader.Grade(Case(["ModA"], ["Prefab"]), [Finding("A prefab is missing")]));

    [Theory]
    [InlineData(Severity.Likely, true)]
    [InlineData(Severity.Possible, false)]
    public void SeverityCounts_WhenTheCaseAsksForIt(Severity severity, bool solved) =>
        Assert.Equal(solved, Grader.Grade(Case(["ModA"], likely: true), [Finding("ModA fails", severity: severity)]).Solved);

    [Fact]
    public void NothingWrong_IsSolvedOnlyWithoutFindings()
    {
        Assert.Equal(new Grade(true, 0), Grader.Grade(Case([]), []));
        Assert.Equal(new Grade(false, 2), Grader.Grade(Case([]), [Finding("A"), Finding("B")]));
    }
}
