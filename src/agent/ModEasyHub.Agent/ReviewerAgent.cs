using Microsoft.Extensions.AI;
using ModEasyHub.Core.Games;

namespace ModEasyHub.Agent;

/// <summary>Looks for problems in a package before it is installed. Behind an interface so the app can be tested without a model.</summary>
public interface IReviewer
{
    /// <param name="zipPath">A package that <c>PackageValidator</c> already accepted.</param>
    Task<AgentResult> ReviewAsync(Game game, string zipPath, IProgress<AgentProgress>? progress, CancellationToken ct);
}

/// <summary>Checks that the mods of a package will work together and with the game, with its evidence. Only reads.</summary>
public sealed class ReviewerAgent(IChatClient client) : IReviewer
{
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(60);

    private const string Instructions = """
        You are the Reviewer of an app that installs BepInEx mods. Before a package of mods is installed, you look for problems that would make its mods fail, and explain them to a player who does not know how to program.

        How to investigate:
        - The mods you see are the ones in the package. They will replace all the installed ones, so a mod that is not in the list will not be there.
        - List the mods. Then read the dependencies and check the patches of every mod. You have few turns: ask for several mods in the same turn.
        - A required dependency that is not in the list is a problem: that mod will not load. An optional one is not a problem.
        - Compare the lowest version that a mod requires with the version in the list, number by number: 1.10.0 is later than 1.9.0.
        - Mods that require each other in a circle will not load. Follow the required dependencies to find circles, also through several mods.
        - Two mods in the list are a problem if one says that it is incompatible with the other.
        - A missing method of the game usually means that the mod was made for another version of the game.
        - Something that could not be checked is not a problem. A file that could not be read may be one: use Possible.

        How to report:
        - Severity Likely only for what the evidence points to clearly. Possible for the rest.
        - Report each problem once, and name the mods involved.
        - Most packages are fine. Do not report advice, old versions or things that only could be better.
        - Write in English, in short and simple sentences, in plain text without Markdown.
        - Leave the suggestion empty: the player only decides whether to install the package.
        """;

    public Task<AgentResult> ReviewAsync(
        Game game, string zipPath, IProgress<AgentProgress>? progress, CancellationToken ct) =>
        new AgentRunner(client).RunAsync(
            new AgentDefinition(Instructions, $"Review the package of mods for the game \"{game.Name}\".", TimeLimit),
            GameTools.ForPackage(game, zipPath), progress, ct);
}
