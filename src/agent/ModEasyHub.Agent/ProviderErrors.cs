using System.ClientModel;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ModEasyHub.Agent;

/// <summary>Explains why a call to the model failed. The provider's message is read here but never leaves.</summary>
internal static partial class ProviderErrors
{
    /// <summary>When the provider asks to slow down but does not say how long.</summary>
    private static readonly TimeSpan DefaultWait = TimeSpan.FromSeconds(5);

    public static AgentError Classify(Exception error) => error switch
    {
        ClientResultException { Status: 401 or 403 } => AgentError.KeyRejected,
        // Gemini answers 400 to a wrong key.
        ClientResultException { Status: 400 } e when Body(e).Contains("API key", StringComparison.OrdinalIgnoreCase) =>
            AgentError.KeyRejected,
        ClientResultException { Status: 429 } => AgentError.RateLimited,
        ClientResultException { Status: 0 } or HttpRequestException or IOException => AgentError.Network,
        _ => AgentError.ProviderError
    };

    /// <summary>How long to wait after a 429: in the Retry-After header or, in Gemini, in the body.</summary>
    public static TimeSpan RetryDelay(Exception error)
    {
        if (error is not ClientResultException e)
            return DefaultWait;
        if (e.GetRawResponse()?.Headers.TryGetValue("Retry-After", out var header) == true && header is not null)
        {
            if (TryParseSeconds(header, out var wait))
                return wait;
            if (DateTimeOffset.TryParse(header, CultureInfo.InvariantCulture, out var date))
                return date > DateTimeOffset.UtcNow ? date - DateTimeOffset.UtcNow : TimeSpan.Zero;
        }
        return RetryDelayInBody().Match(Body(e)) is { Success: true } match && TryParseSeconds(match.Groups[1].Value, out var delay)
            ? delay
            : DefaultWait;
    }

    private static bool TryParseSeconds(string text, out TimeSpan time)
    {
        var valid = double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds);
        // More than a day is the same for us, and a huge number would overflow.
        time = valid ? TimeSpan.FromSeconds(Math.Min(seconds, 86_400)) : default;
        return valid;
    }

    private static string Body(ClientResultException e)
    {
        try
        {
            return e.GetRawResponse()?.Content.ToString() ?? e.Message;
        }
        catch (InvalidOperationException)
        {
            return e.Message; // The body was not read.
        }
    }

    [GeneratedRegex("""
        "retryDelay"\s*:\s*"([\d.]+)s"
        """)]
    private static partial Regex RetryDelayInBody();
}
