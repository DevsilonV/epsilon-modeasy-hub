using System.Globalization;
using System.Text.RegularExpressions;

namespace ModEasyHub.Agent.Eval;

/// <summary>The results in Markdown, in Spanish like the rest of docs/.</summary>
public static class EvalReport
{
    /// <param name="model">Null if only the fixed rules were run.</param>
    public static string Render(IReadOnlyList<CaseResult> results, string? model, DateOnly date)
    {
        var lines = new List<string>
        {
            "# Evaluación de los agentes",
            "",
            $"Fecha: {date:yyyy-MM-dd}. Modelo: {(model is null ? "ninguno (solo las reglas)" : Code(model))}.",
            "",
            "Generado por `ModEasyHub.Agent.Eval`. Las reglas fijas y los agentes usan los mismos datos y el mismo corrector.",
            "",
            "| # | Caso | Agente | Reglas: resuelto | Reglas: falsas alarmas | IA: resueltos | IA: falsas alarmas | Pasos | Tiempo | Tokens |",
            "|---|---|---|---|---|---|---|---|---|---|"
        };
        foreach (var result in results)
        {
            lines.Add($"| {result.Case.Number} | {result.Case.Name} | {(result.Case.Agent == AgentKind.Reviewer ? "Revisor" : "Doctor")} | "
                + $"{(result.Rules.Solved ? "sí" : "no")} | {result.Rules.FalseAlarms} | {string.Join(" | ", AgentCells(result.Runs))} |");
        }
        string[] totals =
        [
            $"{results.Count(r => r.Rules.Solved)}/{results.Count}", Number(results.Sum(r => r.Rules.FalseAlarms)),
            .. AgentCells(results.SelectMany(r => r.Runs).ToList())
        ];
        lines.Add($"| | **Total** | | {string.Join(" | ", totals.Select(t => $"**{t}**"))} |");
        lines.AddRange(
        [
            "",
            "- **Falsas alarmas:** problemas señalados que no lo son, sumando todas las ejecuciones.",
            "- **Pasos, tiempo y tokens:** media por ejecución. El tiempo incluye las esperas que pide el proveedor.",
            "- Las ejecuciones en las que falló el proveedor no cuentan en ninguna cifra; se indican abajo.",
            "- El corrector solo busca nombres en el título y el motivo: si la explicación es correcta hay que leerlo abajo."
        ]);

        if (results.Any(r => r.Runs.Count > 0))
            lines.AddRange(["", "## Qué dijo la IA"]);
        foreach (var result in results.Where(r => r.Runs.Count > 0))
        {
            lines.AddRange(["", $"### {result.Case.Number}. {result.Case.Name}", ""]);
            lines.AddRange(result.Runs.SelectMany((run, i) => Describe(run, i + 1)));
        }
        return string.Join('\n', lines) + "\n";
    }

    private static IEnumerable<string> AgentCells(IReadOnlyList<AgentRun> runs)
    {
        if (runs.Count == 0)
            return ["-", "-", "-", "-", "-"];

        var graded = runs.Where(r => r.Grade is not null).ToList();
        string Average(Func<AgentRun, double> value, string format, string unit = "") =>
            graded.Count == 0 ? "-" : graded.Average(value).ToString(format, CultureInfo.InvariantCulture) + unit;
        return
        [
            $"{graded.Count(r => r.Grade!.Solved)}/{graded.Count}",
            Number(graded.Sum(r => r.Grade!.FalseAlarms)),
            Average(r => r.Steps, "0.#"),
            Average(r => r.Time.TotalSeconds, "0", " s"),
            Average(r => r.Tokens, "0")
        ];
    }

    private static IEnumerable<string> Describe(AgentRun run, int number)
    {
        var outcome = run.Grade is null ? $"no cuenta, falló el proveedor ({run.Error})"
            : (run.Grade.Solved ? "resuelto" : "no resuelto") + (run.Error is null ? "" : $" ({run.Error})");
        if (run.Discarded > 0)
            outcome += $"; descartados por falta de pruebas: {run.Discarded}";
        yield return $"- Ejecución {number}: {outcome}";
        foreach (var finding in run.Findings)
            yield return $"  - {finding.Severity}: {Code(finding.Title)} {Code(finding.Reason)}";
        if (run is { Findings.Count: 0, Error: null })
            yield return "  - Sin problemas.";
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>The model writes these texts: as code and in one line, they are never read as Markdown or HTML.</summary>
    private static string Code(string text) => $"`{Regex.Replace(text, @"\s+", " ").Replace('`', '\'').Trim()}`";
}
