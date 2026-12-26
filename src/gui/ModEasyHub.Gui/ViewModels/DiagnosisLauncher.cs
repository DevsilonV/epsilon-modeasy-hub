using ModEasyHub.Agent;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Inspection;
using ModEasyHub.Gui.Resources;
using ModEasyHub.Gui.Services;

namespace ModEasyHub.Gui.ViewModels;

/// <summary>
/// "Diagnose problems…": checks that everything needed is there (settings, log and permission to send it) and opens
/// the diagnosis. If something is missing it says so, and nothing is sent.
/// </summary>
public sealed class DiagnosisLauncher(
    IDialogService dialogs, ConsentStore consent, Func<AgentSettingsResult> readSettings, Func<AgentSettings, IDoctor> createDoctor)
{
    /// <summary>Some mods write in plugins/ when the game closes, just after the last line of the log.</summary>
    private static readonly TimeSpan StaleMargin = TimeSpan.FromMinutes(1);

    public async Task RunAsync(Game game)
    {
        var (settings, missing) = readSettings();
        if (settings is null)
        {
            await dialogs.ShowMessageAsync(
                Strings.AiSetupTitle, string.Format(Strings.AiSetupMessage, string.Join("\n", missing.Select(m => "• " + m))));
            return;
        }

        BepInExLog? log;
        LogSummary? summary;
        bool isStale;
        try
        {
            // In another thread: the log can be big.
            (log, summary, isStale) = await Task.Run(() => ReadLog(game));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            await dialogs.ShowMessageAsync(Strings.ErrorTitle, string.Format(Strings.DiagnosisLogUnreadableMessage, game.Name));
            return;
        }
        if (log is null || summary is null)
        {
            await dialogs.ShowMessageAsync(Strings.InfoTitle, string.Format(Strings.DiagnosisNoLogMessage, game.Name));
            return;
        }

        if (!await HasConsentAsync(settings))
            return;

        await dialogs.ShowDiagnosisAsync(
            new DiagnosisViewModel(game, log, summary, isStale, createDoctor(settings), dialogs));
    }

    private static (BepInExLog?, LogSummary?, bool IsStale) ReadLog(Game game)
    {
        var log = BepInExLog.TryRead(game.FolderPath);
        var modsChanged = ModScanner.LastChange(Path.Combine(game.FolderPath, "BepInEx", "plugins"));
        return (log, log?.Summary(), log is not null && modsChanged > log.WrittenAt + StaleMargin);
    }

    /// <summary>A refusal does not count here: pressing the menu again means that the user wants to use it.</summary>
    private async Task<bool> HasConsentAsync(AgentSettings settings)
    {
        if (consent.Read(settings.Endpoint) == true)
            return true;

        var accepted = await dialogs.ConfirmAsync(
            Strings.AiConsentTitle, string.Format(Strings.AiConsentMessage, settings.Endpoint.Host), Strings.AiConsentButton);
        consent.Save(settings.Endpoint, accepted);
        return accepted;
    }
}
