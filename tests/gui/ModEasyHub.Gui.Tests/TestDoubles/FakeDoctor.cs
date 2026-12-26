using ModEasyHub.Agent;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Inspection;

namespace ModEasyHub.Gui.Tests.TestDoubles;

public sealed class FakeDoctor : IDoctor
{
    public AgentResult Result { get; set; } = Report();

    /// <summary>Progress reported while it works.</summary>
    public List<AgentProgress> Live { get; } = [];

    /// <summary>If set, it does not finish until it is cancelled.</summary>
    public bool WaitsForever { get; set; }

    public int Calls { get; private set; }

    public static AgentResult Report(params Finding[] findings) => new(new AgentReport(findings, 0), [], null, new AgentUsage(1, 1, 1));

    public static AgentResult Failure(AgentError error) => new(null, [], error, new AgentUsage(1, 1, 1));

    public async Task<AgentResult> DiagnoseAsync(Game game, BepInExLog log, IProgress<AgentProgress>? progress, CancellationToken ct)
    {
        Calls++;
        foreach (var report in Live)
            progress?.Report(report);
        if (!WaitsForever)
            return Result;
        try
        {
            await Task.Delay(Timeout.Infinite, ct);
        }
        catch (OperationCanceledException)
        {
        }
        return Failure(AgentError.Cancelled);
    }
}
