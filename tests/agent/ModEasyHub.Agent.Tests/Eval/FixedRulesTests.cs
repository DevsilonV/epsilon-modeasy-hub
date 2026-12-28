using ModEasyHub.Agent.Eval;
using ModEasyHub.Core.Inspection;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Agent.Tests.Eval;

public sealed class FixedRulesTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private static InspectedMod Mod(string id, string version = "1.0.0", params ModDependency[] dependencies) =>
        new(id, id, version, id + ".dll", dependencies, [], [], []);

    private static ModDependency Needs(string id, string? version = null) => new(id, version, Required: true);

    private IReadOnlyList<Finding> Check(params InspectedMod[] mods) => FixedRules.Check(_dir.Path, new ModScan(mods, []), null);

    private static void AssertNames(Finding finding, params string[] names) =>
        Assert.All(names, name => Assert.Contains(name, finding.Title + finding.Reason));

    [Fact]
    public void MissingDependency() => AssertNames(Assert.Single(Check(Mod("A", "1.0.0", Needs("B")))), "A", "B");

    [Fact]
    public void OptionalDependency_IsFine() => Assert.Empty(Check(Mod("A", "1.0.0", new ModDependency("B", null, false))));

    [Theory]
    [InlineData("2.9.0", "2.10.0", 1)]
    [InlineData("1.10.0", "1.9.0", 0)]
    [InlineData("1.0", "1.0.0", 0)]
    [InlineData("beta", "1.0.0", 0)] // Cannot be compared: says nothing.
    public void Versions_AreComparedByNumber(string has, string needs, int problems) =>
        Assert.Equal(problems, Check(Mod("A", "1.0.0", Needs("B", needs)), Mod("B", has)).Count);

    [Fact]
    public void Circle_IsReportedOnce_WithoutTheModsThatOnlyUseIt()
    {
        var finding = Assert.Single(Check(
            Mod("A", "1.0.0", Needs("B")), Mod("B", "1.0.0", Needs("C")), Mod("C", "1.0.0", Needs("A")),
            Mod("Outside", "1.0.0", Needs("A"))));

        AssertNames(finding, "A", "B", "C");
        Assert.DoesNotContain("Outside", finding.Title + finding.Reason);
    }

    [Fact]
    public void IncompatibleMods()
    {
        AssertNames(Assert.Single(Check(Mod("A") with { Incompatibilities = ["B"] }, Mod("B"))), "A", "B");
        Assert.Empty(Check(Mod("A") with { Incompatibilities = ["B"] }));
    }

    [Fact]
    public void UnreadableFile() =>
        AssertNames(Assert.Single(FixedRules.Check(_dir.Path, new ModScan([], ["Bad.dll"]), null)), "Bad.dll");

    [Fact]
    public void LogErrors_AreBlamedOnTheModTheyName_OncePerMod()
    {
        LogIssue Issue(LogLevel level, string source, string message, params string[] details) => new(level, source, message, details, 1, [1]);
        var log = new LogSummary(null, null,
        [
            Issue(LogLevel.Error, "Unity Log", "NullReferenceException", "Culprit.Patch.Postfix ()"),
            Issue(LogLevel.Error, "Culprit", "Again"),
            Issue(LogLevel.Error, "Unity Log", "Nobody knows"),
            Issue(LogLevel.Warning, "Innocent", "Careful")
        ], 0);

        var finding = Assert.Single(FixedRules.Check(_dir.Path, new ModScan([Mod("Culprit"), Mod("Innocent")], []), log));

        AssertNames(finding, "Culprit");
    }

    /// <summary>
    /// Proves that each case has the problem it says and no other. The rules see the same data as the agents.
    /// </summary>
    [Theory]
    [MemberData(nameof(CaseNumbers))]
    public async Task EveryCase_CanBeSolvedWithTheData(int number)
    {
        var result = await new EvalRunner(null, 0, TimeSpan.Zero, (_, _) => Task.CompletedTask)
            .RunAsync(EvalCases.All.Single(c => c.Number == number), default);

        Assert.Equal(new Grade(true, 0), result.Rules);
    }

    public static TheoryData<int> CaseNumbers => new(EvalCases.All.Select(c => c.Number));

    [Theory]
    [InlineData("REPO.txt")]
    [InlineData("DinoPark.txt")]
    public void RealLogs_HaveNoPersonalData(string name)
    {
        var log = EvalCases.ReadLog(name);

        Assert.Contains("BepInEx", log);
        Assert.Equal(log, Redactor.Clean(log));
    }
}
