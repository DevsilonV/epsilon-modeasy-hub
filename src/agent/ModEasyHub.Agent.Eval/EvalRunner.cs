using System.Diagnostics;
using Microsoft.Extensions.AI;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Inspection;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Agent.Eval;

/// <param name="Grade">Null if the provider failed every time: it says nothing about the agent.</param>
/// <param name="Discarded">Findings without real evidence, which the user would not see.</param>
/// <param name="Tokens">Read and written by the model.</param>
public sealed record AgentRun(
    Grade? Grade, IReadOnlyList<Finding> Findings, int Discarded, AgentError? Error, int Steps, TimeSpan Time, long Tokens);

public sealed record CaseResult(EvalCase Case, Grade Rules, IReadOnlyList<AgentRun> Runs);

/// <summary>Runs a case with the fixed rules, once, and with its agent, several times: its answers vary.</summary>
/// <param name="client">Null to run only the rules.</param>
/// <param name="pause">After each run, for the usage limits of the provider.</param>
/// <param name="wait">Task.Delay, except in the tests.</param>
public sealed class EvalRunner(IChatClient? client, int runs, TimeSpan pause, Func<TimeSpan, CancellationToken, Task> wait)
{
    /// <summary>Of each run, if the provider fails.</summary>
    public const int MaxAttempts = 3;

    /// <summary>The free limits are usually per minute.</summary>
    public static readonly TimeSpan ProviderWait = TimeSpan.FromSeconds(60);

    /// <exception cref="OperationCanceledException">Cancelled: there is no result.</exception>
    public async Task<CaseResult> RunAsync(EvalCase evalCase, CancellationToken ct)
    {
        using var folder = new TempDir();
        evalCase.Create(folder.Path);
        var game = Game.FromExePath(folder.File(evalCase.GameName + ".exe"));

        var results = new List<AgentRun>();
        for (var i = 0; client is not null && i < runs; i++)
        {
            results.Add(await RunAgentAsync(client, evalCase, game, ct));
            await wait(pause, ct);
        }
        return new CaseResult(evalCase, Grader.Grade(evalCase, RunRules(evalCase, game)), results);
    }

    private static IReadOnlyList<Finding> RunRules(EvalCase evalCase, Game game) => evalCase.Agent == AgentKind.Reviewer
        ? FixedRules.Check(game.FolderPath, ModScanner.ScanZip(PackageOf(game)), null)
        : FixedRules.Check(
            game.FolderPath, ModScanner.ScanFolder(Path.Combine(game.FolderPath, "BepInEx", "plugins")), LogOf(game).Summary());

    private async Task<AgentRun> RunAgentAsync(IChatClient model, EvalCase evalCase, Game game, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            var start = Stopwatch.GetTimestamp();
            var result = evalCase.Agent == AgentKind.Reviewer
                ? await new ReviewerAgent(model).ReviewAsync(game, PackageOf(game), null, ct)
                : await new DoctorAgent(model).DiagnoseAsync(game, LogOf(game), null, ct);
            var time = Stopwatch.GetElapsedTime(start);
            ct.ThrowIfCancellationRequested();

            var isProviderFailure = result.Error is AgentError.RateLimited or AgentError.Network or AgentError.ProviderError;
            if (isProviderFailure && attempt < MaxAttempts)
            {
                await wait(ProviderWait, ct);
                continue;
            }

            var findings = result.Report?.Findings ?? [];
            var grade = isProviderFailure || result.Error == AgentError.KeyRejected ? null
                : result.Report is null ? new Grade(false, 0)
                : Grader.Grade(evalCase, findings);
            return new AgentRun(
                grade, findings, result.Report?.DiscardedFindings ?? 0, result.Error, result.Steps.Count, time,
                result.Usage.InputTokens + result.Usage.OutputTokens);
        }
    }

    private static string PackageOf(Game game) => Path.Combine(game.FolderPath, EvalCases.PackageFile);

    private static BepInExLog LogOf(Game game) => BepInExLog.TryRead(game.FolderPath)!;
}
