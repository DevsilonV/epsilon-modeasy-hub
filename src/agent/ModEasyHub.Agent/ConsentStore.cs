using System.Text.Json;

namespace ModEasyHub.Agent;

/// <summary>
/// Remembers whether the user agreed to send logs and mod lists to an AI provider. The answer is for that provider
/// only: with another one, it has to be asked again.
/// </summary>
/// <param name="path">File where the answer is kept.</param>
public sealed class ConsentStore(string path)
{
    private sealed record Answer(string? Provider, bool? Accepted);

    /// <summary>Null if there is no answer for the provider of <paramref name="endpoint"/>, or it cannot be read.</summary>
    public bool? Read(Uri endpoint)
    {
        try
        {
            var answer = JsonSerializer.Deserialize<Answer>(File.ReadAllText(path));
            return answer?.Provider == endpoint.Host ? answer.Accepted : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>If it cannot be saved, the user will be asked again.</summary>
    public void Save(Uri endpoint, bool accepted)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(new Answer(endpoint.Host, accepted)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
