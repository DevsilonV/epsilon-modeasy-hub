using System.Text.RegularExpressions;

namespace ModEasyHub.Agent;

/// <summary>
/// Removes the quotes that the model made up. It proves that a quote is real, not that the conclusion is right.
/// </summary>
public static partial class EvidenceChecker
{
    /// <summary>A shorter quote would be in almost any text and proves nothing.</summary>
    private const int MinQuoteLength = 5;

    /// <param name="results">What each tool returned to the model, by result id.</param>
    public static AgentReport Check(IReadOnlyList<Finding> findings, IReadOnlyDictionary<string, string> results)
    {
        var proven = findings
            .Select(f => f with { Evidence = f.Evidence.Where(e => IsReal(e, results)).ToList() })
            .Where(f => f.Evidence.Count > 0)
            .ToList();
        return new AgentReport(proven, findings.Count - proven.Count);
    }

    private static bool IsReal(Evidence evidence, IReadOnlyDictionary<string, string> results)
    {
        var quote = Normalize(evidence.Quote);
        return quote.Length >= MinQuoteLength
            && results.TryGetValue(evidence.ResultId, out var result)
            && Normalize(result).Contains(quote, StringComparison.Ordinal);
    }

    /// <summary>Models often change line breaks and indentation when they copy.</summary>
    private static string Normalize(string text) => Whitespace().Replace(text, " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
