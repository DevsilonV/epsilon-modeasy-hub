using Microsoft.Extensions.AI;
using ModEasyHub.Agent.Eval;
using ModEasyHub.Agent.Tests.TestDoubles;

namespace ModEasyHub.Agent.Tests.Eval;

public sealed class EvalRunnerTests
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(7);

    private readonly List<TimeSpan> _waits = [];

    private Task<CaseResult> Run(FakeModel model, int number, int runs = 1, CancellationToken ct = default) =>
        new EvalRunner(model, runs, Pause, (time, _) =>
        {
            _waits.Add(time);
            return Task.CompletedTask;
        }).RunAsync(EvalCases.All.Single(c => c.Number == number), ct);

    private static Func<CancellationToken, Task<ChatResponse>> Finds(string title, string quote) => FakeModel.Reports(new
    {
        title, severity = "Likely", reason = "R", evidence = new[] { new { resultId = "r1", quote } }
    });

    private static Func<CancellationToken, Task<ChatResponse>> Fails => _ => throw new HttpRequestException("secret");

    [Fact]
    public async Task Reviewer_IsMeasured()
    {
        var result = await Run(new FakeModel(FakeModel.Calls("list_mods"), Finds("SkinPack needs CoreLib", "SkinPack")), 1);

        var run = Assert.Single(result.Runs);
        Assert.Equal(new Grade(true, 0), run.Grade);
        Assert.Equal(1, run.Steps);
        Assert.Equal(220, run.Tokens);
        Assert.Null(run.Error);
    }

    [Fact]
    public async Task Doctor_ReadsTheLogOfTheCase()
    {
        var result = await Run(new FakeModel(
            FakeModel.Calls("log_summary"), Finds("REPOLib is broken", "Undefined target method")), 5);

        Assert.Equal(new Grade(true, 0), Assert.Single(result.Runs).Grade);
    }

    [Fact]
    public async Task FindingsWithoutEvidence_DoNotSolveTheCase()
    {
        var run = Assert.Single((await Run(new FakeModel(FakeModel.Calls("list_mods"), Finds("CoreLib", "invented quote")), 1)).Runs);

        Assert.Equal(new Grade(false, 0), run.Grade);
        Assert.Equal(1, run.Discarded);
    }

    [Fact]
    public async Task RepeatsTheCase_WithAPauseAfterEachRun()
    {
        var result = await Run(new FakeModel(FakeModel.Reports()), 4, runs: 3);

        Assert.Equal(3, result.Runs.Count);
        Assert.All(result.Runs, r => Assert.True(r.Grade!.Solved));
        Assert.Equal([Pause, Pause, Pause], _waits);
    }

    /// <summary>A failure of the agent, not of the provider: it counts as not solved, also in the clean cases.</summary>
    [Fact]
    public async Task NoReport_IsNotSolved()
    {
        var run = Assert.Single((await Run(new FakeModel(FakeModel.Says("All good!")), 4)).Runs);

        Assert.Equal(AgentError.NoReport, run.Error);
        Assert.Equal(new Grade(false, 0), run.Grade);
    }

    [Fact]
    public async Task ProviderFails_IsTriedAgainLater()
    {
        var run = Assert.Single((await Run(new FakeModel(Fails, FakeModel.Reports()), 4)).Runs);

        Assert.True(run.Grade!.Solved);
        Assert.Equal([EvalRunner.ProviderWait, Pause], _waits);
    }

    [Fact]
    public async Task ProviderAlwaysFails_IsNotGraded()
    {
        var model = new FakeModel(Fails);

        var run = Assert.Single((await Run(model, 4)).Runs);

        Assert.Null(run.Grade);
        Assert.Equal(AgentError.Network, run.Error);
        Assert.Equal(EvalRunner.MaxAttempts, model.Requests.Count);
    }

    [Fact]
    public async Task Cancelled_Stops()
    {
        using var cancel = new CancellationTokenSource();
        var model = new FakeModel(_ =>
        {
            cancel.Cancel();
            throw new OperationCanceledException();
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(model, 4, runs: 3, cancel.Token));

        Assert.Single(model.Requests);
    }
}
