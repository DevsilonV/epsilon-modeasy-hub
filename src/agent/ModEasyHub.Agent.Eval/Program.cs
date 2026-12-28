using ModEasyHub.Agent;
using ModEasyHub.Agent.Eval;

const string Usage = """
    Evaluates the agents with a real model and compares them with fixed rules.

    dotnet run --project src/agent/ModEasyHub.Agent.Eval -- [options]
      --out <file>     Where to write the results, in Markdown. By default, evaluation.md. It is overwritten.
      --runs <n>       Times each case is run. By default, 3.
      --pause <s>      Seconds between runs, for the usage limits of the provider. By default, 20.
      --case <n>       Only this case.
      --rules          Only the fixed rules: no AI, no variables needed.

    It needs the same variables as the app: MODEASY_AI_KEY, MODEASY_AI_ENDPOINT and MODEASY_AI_MODEL.
    """;

var output = "evaluation.md";
var runs = 3;
var pause = 20;
int? onlyCase = null;
var onlyRules = false;
for (var i = 0; i < args.Length; i++)
{
    var value = i + 1 < args.Length ? args[i + 1] : "";
    switch (args[i])
    {
        case "--rules":
            onlyRules = true;
            continue;
        case "--out" when value.Length > 0:
            output = value;
            break;
        case "--runs" when int.TryParse(value, out runs) && runs > 0:
        case "--pause" when int.TryParse(value, out pause) && pause >= 0:
            break;
        case "--case" when int.TryParse(value, out var number) && EvalCases.All.Any(c => c.Number == number):
            onlyCase = number;
            break;
        default:
            Console.Error.WriteLine(Usage);
            return 2;
    }
    i++;
}

var (settings, missing) = AgentSettings.FromEnvironment();
if (!onlyRules && settings is null)
{
    Console.Error.WriteLine($"These variables are missing or not valid: {string.Join(", ", missing)}");
    return 2;
}

using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancel.Cancel();
};

using var client = onlyRules ? null : ModelClient.Create(settings!);
var runner = new EvalRunner(client, runs, TimeSpan.FromSeconds(pause), Task.Delay);
var results = new List<CaseResult>();
try
{
    foreach (var evalCase in EvalCases.All.Where(c => onlyCase is null || c.Number == onlyCase))
    {
        Console.WriteLine($"{evalCase.Number}. {evalCase.Name}…");
        var result = await runner.RunAsync(evalCase, cancel.Token);
        if (result.Runs.Any(r => r.Error == AgentError.KeyRejected))
        {
            Console.Error.WriteLine("The provider rejected the key. Check MODEASY_AI_KEY.");
            return 1;
        }
        results.Add(result);
        Console.WriteLine($"   rules: {(result.Rules.Solved ? "solved" : "not solved")}"
            + (result.Runs.Count == 0 ? "" : $", AI: {result.Runs.Count(r => r.Grade?.Solved == true)}/{result.Runs.Count}"));
        // After each case: if it is interrupted, what was already done is not lost.
        File.WriteAllText(output, EvalReport.Render(results, onlyRules ? null : settings!.Model, DateOnly.FromDateTime(DateTime.Now)));
    }
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Cancelled.");
    return 1;
}
Console.WriteLine($"Results: {Path.GetFullPath(output)}");
return 0;
