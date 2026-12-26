namespace ModEasyHub.Agent.Tests;

public sealed class EvidenceCheckerTests
{
    private static readonly Dictionary<string, string> Results = new()
    {
        ["r1"] = "12: [Error] Undefined target method\n13:   at REPOLib.Patch ()",
        ["r2"] = "Mods: 2"
    };

    private static AgentReport Check(params Evidence[] evidence) =>
        EvidenceChecker.Check([new Finding("T", Severity.Likely, "R", evidence, "S")], Results);

    [Fact]
    public void RealQuote_IsKept()
    {
        var report = Check(new Evidence("r1", "Undefined target method"));

        Assert.Equal("Undefined target method", Assert.Single(Assert.Single(report.Findings).Evidence).Quote);
        Assert.Equal(0, report.DiscardedFindings);
    }

    [Theory]
    [InlineData("r1", "Something it made up")]
    [InlineData("r2", "Undefined target method")] // Real, but from another result.
    [InlineData("r9", "Undefined target method")]
    [InlineData("r1", "")]
    [InlineData("r1", "  ")]
    [InlineData("r1", "at")] // It would be in any text.
    public void FindingWithoutARealQuote_IsDiscarded(string result, string quote)
    {
        var report = Check(new Evidence(result, quote));

        Assert.Empty(report.Findings);
        Assert.Equal(1, report.DiscardedFindings);
    }

    [Fact]
    public void OnlyTheFalseQuotesAreRemoved()
    {
        var report = Check(new Evidence("r1", "made up text"), new Evidence("r2", "Mods: 2"));

        Assert.Equal([new Evidence("r2", "Mods: 2")], Assert.Single(report.Findings).Evidence);
        Assert.Equal(0, report.DiscardedFindings);
    }

    /// <summary>Models often change the line breaks and indentation when they copy.</summary>
    [Fact]
    public void WhitespaceDoesNotMatter() =>
        Assert.Single(Check(new Evidence("r1", " method\r\n13: at REPOLib.Patch ()")).Findings);
}
