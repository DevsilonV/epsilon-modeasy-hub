using ModEasyHub.Core.Games;
using ModEasyHub.Core.Mods;

namespace ModEasyHub.Core.Tests.TestDoubles;

/// <summary>Runs <paramref name="review"/> and counts the calls.</summary>
public sealed class FakePackageReviewer(Func<Game, string, CancellationToken, Task<ReviewDecision>> review)
    : IPackageReviewer
{
    public FakePackageReviewer(ReviewDecision decision) : this((_, _, _) => Task.FromResult(decision)) { }

    public int Calls { get; private set; }

    public Task<ReviewDecision> ReviewAsync(Game game, string zipPath, CancellationToken ct)
    {
        Calls++;
        return review(game, zipPath, ct);
    }
}
