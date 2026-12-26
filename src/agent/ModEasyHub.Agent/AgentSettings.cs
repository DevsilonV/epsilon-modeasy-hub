using System.Diagnostics.CodeAnalysis;

namespace ModEasyHub.Agent;

/// <summary>Which model the agents use. There is no default provider and the app includes no key.</summary>
public sealed record AgentSettings(string Key, Uri Endpoint, string Model)
{
    public const string KeyVariable = "MODEASY_AI_KEY";
    public const string EndpointVariable = "MODEASY_AI_ENDPOINT";
    public const string ModelVariable = "MODEASY_AI_MODEL";

    /// <param name="read">Reads a variable; by default, from the environment.</param>
    public static AgentSettingsResult FromEnvironment(Func<string, string?>? read = null)
    {
        read ??= Environment.GetEnvironmentVariable;
        var key = read(KeyVariable)?.Trim();
        var model = read(ModelVariable)?.Trim();
        var hasEndpoint = TryReadEndpoint(read(EndpointVariable), out var endpoint);

        var missing = new List<string>();
        if (string.IsNullOrEmpty(key))
            missing.Add(KeyVariable);
        if (!hasEndpoint)
            missing.Add(EndpointVariable);
        if (string.IsNullOrEmpty(model))
            missing.Add(ModelVariable);
        return new AgentSettingsResult(missing.Count == 0 ? new AgentSettings(key!, endpoint!, model!) : null, missing);
    }

    /// <summary>The key travels in every request: without https, only to this computer.</summary>
    private static bool TryReadEndpoint(string? text, [NotNullWhen(true)] out Uri? endpoint) =>
        Uri.TryCreate(text?.Trim(), UriKind.Absolute, out endpoint)
        && (endpoint.Scheme == Uri.UriSchemeHttps || (endpoint.Scheme == Uri.UriSchemeHttp && endpoint.IsLoopback));

    /// <summary>Without the key, so that it never ends up in a log or an error.</summary>
    public override string ToString() => $"{Model} at {Endpoint}";
}

/// <param name="Settings">Null if any variable is missing.</param>
/// <param name="MissingVariables">The ones that are not set, or an endpoint that is not a valid address.</param>
public sealed record AgentSettingsResult(AgentSettings? Settings, IReadOnlyList<string> MissingVariables);
