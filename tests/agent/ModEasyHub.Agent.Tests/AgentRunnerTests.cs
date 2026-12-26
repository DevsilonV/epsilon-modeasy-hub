using Microsoft.Extensions.AI;
using ModEasyHub.Agent.Tests.TestDoubles;
using static ModEasyHub.Agent.Tests.TestDoubles.FakeModel;

namespace ModEasyHub.Agent.Tests;

public sealed class AgentRunnerTests
{
    private static readonly AgentDefinition Agent = new("Be a doctor.", "Diagnose REPO.", TimeSpan.FromSeconds(30));

    private static readonly ToolSet Tools = new(
        AIFunctionFactory.Create(() => "It broke in /home/ana/REPO", "read_log"),
        AIFunctionFactory.Create((int n) => $"Line {n}", "read_line"),
        AIFunctionFactory.Create(() => new string('x', 100_000), "read_all"));

    private static object Broke(string result = "r1", string quote = "It broke") => new
    {
        title = "Broken", severity = "Likely", reason = "It says so", evidence = new[] { new { resultId = result, quote } }
    };

    private static Task<AgentResult> Run(IChatClient model, AgentDefinition? agent = null, CancellationToken ct = default) =>
        new AgentRunner(model).RunAsync(agent ?? Agent, Tools, null, ct);

    // --- Report ---

    [Fact]
    public async Task NormalReport_HasFindingsStepsAndUsage()
    {
        var model = new FakeModel(Calls("read_log"), Reports(Broke()));

        var result = await Run(model);

        Assert.Null(result.Error);
        var finding = Assert.Single(result.Report!.Findings);
        Assert.Equal(("Broken", Severity.Likely, null), (finding.Title, finding.Severity, finding.Suggestion));
        Assert.Equal("read_log", Assert.Single(result.Steps).Tool);
        Assert.Equal(new AgentUsage(2, 200, 20), result.Usage);
    }

    [Fact]
    public async Task FirstRequest_HasInstructionsGoalAndAllTheTools()
    {
        var model = new FakeModel(Reports());

        await Run(model);

        var (messages, options) = Assert.Single(model.Requests);
        Assert.Contains("Be a doctor.", options.Instructions);
        Assert.Equal("Diagnose REPO.", Assert.Single(messages).Text);
        Assert.Equal(["read_log", "read_line", "read_all", "submit_report"], options.Tools!.Select(t => t.Name));
    }

    [Fact]
    public async Task InventedQuote_IsNotShown()
    {
        var result = await Run(new FakeModel(Calls("read_log"), Reports(Broke(quote: "It exploded"))));

        Assert.Empty(result.Report!.Findings);
        Assert.Equal(1, result.Report.DiscardedFindings);
    }

    [Fact]
    public async Task MalformedReport_IsReturnedToTheModel_WhichCanFixIt()
    {
        var model = new FakeModel(
            Calls("read_log"), Calls("submit_report", new { findings = new[] { new { title = "No more fields" } } }),
            Calls("submit_report"), Reports(Broke()));

        var result = await Run(model);

        Assert.Single(result.Report!.Findings);
        Assert.Equal(4, result.Usage.ModelCalls);
    }

    // --- Tools ---

    [Fact]
    public async Task ToolResults_AreCleanedAndHaveAnId()
    {
        var model = new FakeModel(Calls("read_log"), Reports());

        await Run(model);

        Assert.Contains("r1", model.ToolResults);
        Assert.Contains("It broke in /home/<user>/REPO", model.ToolResults);
        Assert.DoesNotContain("ana", model.ToolResults);
    }

    [Fact]
    public async Task SeveralToolsInOneAnswer_AllAreAnswered()
    {
        var model = new FakeModel(Answer(Call("read_log"), Call("read_line", new { n = 7 })), Reports(Broke("r2", "Line 7")));

        var result = await Run(model);

        Assert.Single(result.Report!.Findings);
        Assert.Equal(["read_log", "read_line"], result.Steps.Select(s => s.Tool));
        Assert.Equal("7", result.Steps[1].Arguments["n"]);
    }

    [Fact]
    public async Task LongResult_IsCut()
    {
        var model = new FakeModel(Calls("read_all"), Reports());

        await Run(model);

        Assert.InRange(model.ToolResults.Length, AgentRunner.MaxResultLength, AgentRunner.MaxResultLength + 500);
    }

    [Theory]
    [InlineData("format_disk")]
    [InlineData("read_line")] // Without its argument.
    public async Task FailedTool_IsToldToTheModel_AndTheAgentGoesOn(string tool)
    {
        var model = new FakeModel(Calls(tool), Reports());

        var result = await Run(model);

        Assert.NotNull(result.Report);
        Assert.True(Assert.Single(result.Steps).Failed);
        Assert.StartsWith("Error", model.ToolResults);
    }

    /// <summary>Otherwise the model could ask for a mod called "X is broken" and quote the error.</summary>
    [Fact]
    public async Task ErrorOfATool_IsNotEvidence()
    {
        var model = new FakeModel(Calls("It broke"), Reports(Broke()));

        Assert.Empty((await Run(model)).Report!.Findings);
    }

    [Fact]
    public async Task Progress_ReportsEachStepAsItStarts()
    {
        var steps = new List<string>();

        await new AgentRunner(new FakeModel(Calls("read_log"), Reports()))
            .RunAsync(Agent, Tools, new Immediate(p => steps.Add(p.Step!.Tool)), default);

        Assert.Equal(["read_log"], steps);
    }

    private sealed class Immediate(Action<AgentProgress> report) : IProgress<AgentProgress>
    {
        public void Report(AgentProgress value) => report(value);
    }

    // --- Limits ---

    [Fact]
    public async Task LastCall_OnlyOffersTheReport()
    {
        var model = new FakeModel(Calls("read_log"));

        var result = await Run(model);

        Assert.Equal(AgentError.NoReport, result.Error);
        Assert.Null(result.Report);
        Assert.Equal(10, model.Requests.Count);
        Assert.Equal(4, model.Requests[8].Options.Tools!.Count);
        Assert.Equal("submit_report", Assert.Single(model.Requests[9].Options.Tools!).Name);
        Assert.Equal(9, result.Steps.Count(s => !s.Failed));
    }

    [Fact]
    public async Task OnlyText_EndsInNoReport()
    {
        var model = new FakeModel(Says("All good!"));

        var result = await Run(model);

        Assert.Equal(AgentError.NoReport, result.Error);
        Assert.Equal(10, model.Requests.Count);
        Assert.Equal(ChatRole.User, model.Requests[1].Messages[^1].Role);
    }

    [Fact]
    public async Task TimeLimit_StopsTheModel()
    {
        var model = new FakeModel(Calls("read_log"), Never);

        var result = await Run(model, Agent with { TimeLimit = TimeSpan.FromMilliseconds(100) });

        Assert.Equal(AgentError.TimedOut, result.Error);
        Assert.Single(result.Steps);
    }

    [Fact]
    public async Task Cancel_StopsTheModel()
    {
        using var cancel = new CancellationTokenSource();
        var run = Run(new FakeModel(Never), ct: cancel.Token);

        cancel.Cancel();

        Assert.Equal(AgentError.Cancelled, (await run).Error);
    }

    [Fact]
    public async Task NoConnection_IsANetworkError() =>
        Assert.Equal(AgentError.Network, (await Run(new FakeModel(_ => throw new HttpRequestException("x")))).Error);

    private static async Task<ChatResponse> Never(CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new InvalidOperationException();
    }
}
