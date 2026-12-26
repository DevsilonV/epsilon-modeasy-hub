namespace ModEasyHub.Agent;

public enum AgentError
{
    KeyRejected,
    RateLimited,
    Network,
    TimedOut,
    /// <summary>The model used all its calls without giving a valid report.</summary>
    NoReport,
    Cancelled,
    /// <summary>The provider answered with another error: wrong model or endpoint, or its server is failing.</summary>
    ProviderError
}

/// <summary>A tool that the model asked for.</summary>
/// <param name="Tool">As the model wrote it: it may not exist.</param>
/// <param name="Failed">Unknown tool, invalid arguments or an error. Always false while it is in progress.</param>
public sealed record AgentStep(string Tool, IReadOnlyDictionary<string, string> Arguments, bool Failed = false);

/// <summary>What the agent is doing now: a tool that starts, or a wait. Without either, it goes on after a wait.</summary>
/// <param name="Wait">The provider asked to wait this long because of its usage limit.</param>
public sealed record AgentProgress(AgentStep? Step = null, TimeSpan? Wait = null);

/// <param name="ModelCalls">Answers received from the model.</param>
public sealed record AgentUsage(int ModelCalls, long InputTokens, long OutputTokens);

/// <summary>Has either a report or an error. It never carries messages from the provider: they could contain the key.</summary>
public sealed record AgentResult(AgentReport? Report, IReadOnlyList<AgentStep> Steps, AgentError? Error, AgentUsage Usage);
