using Microsoft.Extensions.AI;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Inspection;

namespace ModEasyHub.Agent;

/// <summary>Explains what is wrong with a game's mods. Behind an interface so the app can be tested without a model.</summary>
public interface IDoctor
{
    /// <param name="log">Log of the last time the game ran. Without a log there is nothing to diagnose.</param>
    Task<AgentResult> DiagnoseAsync(Game game, BepInExLog log, IProgress<AgentProgress>? progress, CancellationToken ct);
}

/// <summary>Finds the probable cause of the errors in the log, with its evidence. Only reads.</summary>
public sealed class DoctorAgent(IChatClient client) : IDoctor
{
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(120);

    private const string Instructions = """
        You are the Doctor of an app that installs BepInEx mods. You find out why the mods of a game fail and explain it to a player who does not know how to program.

        How to investigate:
        - Start with the log summary. If it has no errors or warnings that matter, check the installed mods and finish.
        - For each important error, find which mod causes it: its name is usually in the stack trace. Then read its dependencies and check its patches.
        - Look for the root cause. An early error often causes later ones: report the cause once, not every symptom.
        - A missing method of the game usually means that the mod was made for another version of the game.
        - An optional dependency that is not installed is not a problem. A required one is. Compare versions number by number.

        How to report:
        - Severity Likely only for what the evidence points to clearly. Possible for the rest.
        - Do not report harmless warnings, nor errors of the game itself that no mod explains, unless you say so and use Possible.
        - Write in English, in short and simple sentences, in plain text without Markdown.
        - In the suggestion, say one thing the player can do by themselves, like looking for a newer version of a mod or trying without it. Do not claim that a newer version exists: you cannot know. Never suggest downloading from a specific site or turning off security software.
        """;

    public Task<AgentResult> DiagnoseAsync(
        Game game, BepInExLog log, IProgress<AgentProgress>? progress, CancellationToken ct) =>
        new AgentRunner(client).RunAsync(
            new AgentDefinition(Instructions, $"Diagnose the mods of the game \"{game.Name}\".", TimeLimit),
            GameTools.ForGame(game, log), progress, ct);
}
