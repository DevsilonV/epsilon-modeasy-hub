using ModEasyHub.Agent;
using ModEasyHub.Core.Games;

namespace ModEasyHub.Gui.Tests.TestDoubles;

public sealed class FakeReviewer : IReviewer
{
    public AgentResult Result { get; set; } = FakeDoctor.Report();

    /// <summary>Runs in the middle of the review, with its progress.</summary>
    public Func<IProgress<AgentProgress>?, Task>? During { get; set; }

    /// <summary>If set, it does not finish until it is cancelled.</summary>
    public bool WaitsForever { get; set; }

    public int Calls { get; private set; }

    public async Task<AgentResult> ReviewAsync(
        Game game, string zipPath, IProgress<AgentProgress>? progress, CancellationToken ct)
    {
        Calls++;
        if (During is not null)
            await During(progress);
        if (!WaitsForever)
            return Result;
        try
        {
            await Task.Delay(Timeout.Infinite, ct);
        }
        catch (OperationCanceledException)
        {
        }
        return FakeDoctor.Failure(AgentError.Cancelled);
    }
}
