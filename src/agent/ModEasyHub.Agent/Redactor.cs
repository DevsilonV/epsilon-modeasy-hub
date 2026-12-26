using System.Text.RegularExpressions;

namespace ModEasyHub.Agent;

/// <summary>Hides personal data from what is sent to the AI provider.</summary>
public static partial class Redactor
{
    public static string Clean(string text)
    {
        text = UserFolder().Replace(text, "<user>");
        text = PlayerId().Replace(text, "<player-id>");
        text = InstallationId().Replace(text, "<installation-id>");
        return SteamId().Replace(text, "<steam-id>");
    }

    /// <summary>
    /// The name after /home/, \Users\ or /run/media/, with any kind of slash. It can only contain spaces if another
    /// folder follows; otherwise there is no telling where it ends.
    /// </summary>
    [GeneratedRegex(
        """(?<=[\\/](?:home|users|media)[\\/]+)(?:[^\\/:*?"<>|\r\n]+(?=[\\/])|[^\\/:*?"<>|\s]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex UserFolder();

    [GeneratedRegex("""(?<=\bPlayer ?ID["']?\s*[:=]\s*["']?)[\w-]+""", RegexOptions.IgnoreCase)]
    private static partial Regex PlayerId();

    [GeneratedRegex("""(?<=\bInstallation ?ID["']?\s*[:=]\s*["']?)[\w-]+""", RegexOptions.IgnoreCase)]
    private static partial Regex InstallationId();

    [GeneratedRegex(@"(?<!\d)\d{17}(?!\d)")]
    private static partial Regex SteamId();
}
