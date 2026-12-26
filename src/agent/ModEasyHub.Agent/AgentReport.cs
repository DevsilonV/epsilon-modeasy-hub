using System.ComponentModel;

namespace ModEasyHub.Agent;

public enum Severity { Likely, Possible }

/// <summary>A literal text of a tool result, which proves a finding.</summary>
public sealed record Evidence(
    [property: Description("Id of the tool result, like r1.")] string ResultId,
    [property: Description("Text copied literally from that result.")] string Quote);

/// <param name="Suggestion">What the user can try. Null if the agent proposes nothing.</param>
public sealed record Finding(
    [property: Description("The problem in one short sentence. Plain text.")] string Title,
    [property: Description("Likely: the evidence points to it. Possible: it may be a problem.")] Severity Severity,
    [property: Description("Why it is a problem. Plain text.")] string Reason,
    [property: Description("At least one quote that proves it.")] IReadOnlyList<Evidence> Evidence,
    [property: Description("What the user can try, or null.")] string? Suggestion = null);

/// <param name="Findings">Problems with at least one real quote. Empty: the agent sees no problems.</param>
/// <param name="DiscardedFindings">
/// Problems left out because none of their quotes was real. If there are some and no findings, the report does not
/// mean that everything is fine.
/// </param>
public sealed record AgentReport(IReadOnlyList<Finding> Findings, int DiscardedFindings);
