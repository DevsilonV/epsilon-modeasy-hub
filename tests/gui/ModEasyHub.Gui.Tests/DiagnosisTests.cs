using ModEasyHub.Agent;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.IO;
using ModEasyHub.Gui.Resources;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

/// <summary>"Diagnose problems…": from the click to the report.</summary>
public sealed class DiagnosisTests : IDisposable
{
    private static readonly DateTime LogDate = new(2026, 12, 15, 9, 50, 0, DateTimeKind.Local);

    private readonly TempDir _dir = new();
    private readonly FakeDialogService _dialogs = new() { ConfirmResult = true };
    private readonly FakeDoctor _doctor = new();
    private readonly Dictionary<string, string?> _environment = new()
    {
        ["MODEASY_AI_KEY"] = "secret", ["MODEASY_AI_ENDPOINT"] = "https://ai.example/v1/", ["MODEASY_AI_MODEL"] = "flash"
    };
    private readonly Game _game;

    public DiagnosisTests()
    {
        _game = Game.FromExePath(_dir.File("REPO.exe"));
        Directory.CreateDirectory(_dir.File("BepInEx/plugins"));
        SetModsDate(LogDate.AddDays(-1));
        WriteLog("[Error  : Unity Log] It broke\n[Error  : Unity Log] It broke\n[Warning:   BepInEx] Careful\n");
    }

    public void Dispose() => _dir.Dispose();

    private string LogPath => _dir.File("BepInEx/LogOutput.log");

    private void WriteLog(string text)
    {
        File.WriteAllText(LogPath, text);
        File.SetLastWriteTime(LogPath, LogDate);
    }

    private void SetModsDate(DateTime date) => Directory.SetLastWriteTime(_dir.File("BepInEx/plugins"), date);

    private DiagnosisLauncher Launcher => new(
        _dialogs, new ConsentStore(_dir.File("consent.json")),
        () => AgentSettings.FromEnvironment(_environment.GetValueOrDefault), _ => _doctor);

    private async Task<DiagnosisViewModel> Diagnose()
    {
        await Launcher.RunAsync(_game);
        return Assert.Single(_dialogs.DiagnosesShown);
    }

    private static Finding Broken(Severity severity = Severity.Likely, string? suggestion = "Update REPOLib") =>
        new("REPOLib is broken", severity, "The method is missing.", [new Evidence("r1", "It broke")], suggestion);

    // --- Before asking the AI ---

    [Fact]
    public async Task MissingVariables_AreNamed_AndNothingIsAsked()
    {
        _environment["MODEASY_AI_KEY"] = null;
        _environment["MODEASY_AI_MODEL"] = "";

        await Launcher.RunAsync(_game);

        var (title, message) = Assert.Single(_dialogs.Messages);
        Assert.Equal(Strings.AiSetupTitle, title);
        Assert.Contains("MODEASY_AI_KEY", message);
        Assert.Contains("MODEASY_AI_MODEL", message);
        Assert.DoesNotContain("MODEASY_AI_ENDPOINT", message);
        Assert.Equal(0, _dialogs.ConfirmCalls + _doctor.Calls);
    }

    [Fact]
    public async Task NoLog_AsksToStartTheGame_WithoutTheAi()
    {
        File.Delete(LogPath);

        await Launcher.RunAsync(_game);

        Assert.Equal(string.Format(Strings.DiagnosisNoLogMessage, "REPO"), Assert.Single(_dialogs.Messages).Message);
        Assert.Equal(0, _dialogs.ConfirmCalls + _doctor.Calls);
    }

    [Fact]
    public async Task UnreadableLog_IsExplained()
    {
        if (OperatingSystem.IsWindows())
            return; // Permissions are changed in another way there.
        File.SetUnixFileMode(LogPath, UnixFileMode.None);

        await Launcher.RunAsync(_game);

        Assert.Equal(string.Format(Strings.DiagnosisLogUnreadableMessage, "REPO"), Assert.Single(_dialogs.Messages).Message);
        Assert.Equal(0, _doctor.Calls);
    }

    [Fact]
    public async Task Consent_NamesTheProvider_AndIsAskedOnlyOnce()
    {
        await Launcher.RunAsync(_game);
        await Launcher.RunAsync(_game);

        Assert.Equal(1, _dialogs.ConfirmCalls);
        Assert.Contains("ai.example", _dialogs.LastConfirmMessage);
        Assert.Equal(2, _doctor.Calls);
    }

    [Fact]
    public async Task ConsentRefused_SendsNothing_AndAsksAgainNextTime()
    {
        _dialogs.ConfirmResult = false;

        await Launcher.RunAsync(_game);
        await Launcher.RunAsync(_game);

        Assert.Equal(2, _dialogs.ConfirmCalls);
        Assert.Equal(0, _doctor.Calls);
        Assert.Empty(_dialogs.DiagnosesShown);
    }

    // --- Report ---

    [Fact]
    public async Task Report_ShowsFindingsSuggestionsAndLog()
    {
        _doctor.Result = FakeDoctor.Report(Broken(), Broken(Severity.Possible, null)) with
        {
            Steps = [new AgentStep("read_dependencies", new Dictionary<string, string> { ["mod"] = "REPOLib" })]
        };

        var vm = await Diagnose();

        Assert.False(vm.IsRunning);
        Assert.False(vm.IsError);
        Assert.Equal("Diagnosis of REPO", vm.Title);
        Assert.Equal("Log from Dec 15, 2026 09:50 · Errors: 2 · Warnings: 1", vm.LogInfo);
        Assert.Equal([Strings.DiagnosisLikelyLabel, Strings.DiagnosisPossibleLabel], vm.Findings.Select(f => f.Label));
        Assert.Equal(["Evidence: \"It broke\""], vm.Findings[0].Evidence);
        Assert.Equal(["1. Update REPOLib"], vm.Suggestions);
        Assert.Equal(["Reading what REPOLib needs"], vm.Steps);
        Assert.Equal("", vm.Message);
        Assert.Equal("", vm.Notice);
    }

    [Fact]
    public async Task SameSuggestionTwice_IsShownOnce()
    {
        _doctor.Result = FakeDoctor.Report(Broken(), Broken());

        Assert.Single((await Diagnose()).Suggestions);
    }

    [Fact]
    public async Task CleanLog_SaysThereAreNoProblems()
    {
        var vm = await Diagnose();

        Assert.Equal(Strings.DiagnosisNoProblems, vm.Message);
        Assert.False(vm.IsError);
    }

    /// <summary>The AI did see problems: saying that all is well would be false.</summary>
    [Fact]
    public async Task EverythingDiscarded_DoesNotSayThatAllIsWell()
    {
        _doctor.Result = FakeDoctor.Report() with { Report = new AgentReport([], 2) };

        Assert.Equal(Strings.DiagnosisUnproven, (await Diagnose()).Message);
    }

    [Fact]
    public async Task ModsChangedAfterTheLog_IsWarned()
    {
        SetModsDate(LogDate.AddDays(1));

        Assert.Equal(Strings.DiagnosisStaleLog, (await Diagnose()).Notice);
    }

    /// <summary>Some mods write files in plugins/ when the game closes.</summary>
    [Fact]
    public async Task ModsFolderWrittenAsTheGameCloses_IsNotWarned()
    {
        SetModsDate(LogDate.AddSeconds(5));

        Assert.Equal("", (await Diagnose()).Notice);
    }

    [Fact]
    public async Task Copy_HasTheWholeReport()
    {
        _doctor.Result = FakeDoctor.Report(Broken());
        var vm = await Diagnose();

        await vm.CopyCommand.ExecuteAsync(null);

        var text = Assert.Single(_dialogs.Copied);
        Assert.All(
            ["Diagnosis of REPO", "REPOLib is broken", "The method is missing.", "It broke", "1. Update REPOLib", Strings.DiagnosisDisclaimer],
            part => Assert.Contains(part, text));
    }

    // --- Errors and cancelling ---

    [Theory]
    [InlineData(AgentError.KeyRejected, nameof(Strings.AiErrorKeyRejected))]
    [InlineData(AgentError.RateLimited, nameof(Strings.AiErrorRateLimited))]
    [InlineData(AgentError.Network, nameof(Strings.AiErrorNetwork))]
    [InlineData(AgentError.TimedOut, nameof(Strings.AiErrorTimedOut))]
    [InlineData(AgentError.NoReport, nameof(Strings.AiErrorNoReport))]
    [InlineData(AgentError.ProviderError, nameof(Strings.AiErrorProvider))]
    public async Task AiError_IsExplained(AgentError error, string key)
    {
        _doctor.Result = FakeDoctor.Failure(error);

        var vm = await Diagnose();

        Assert.True(vm.IsError);
        Assert.False(vm.IsRunning);
        Assert.Equal(typeof(Strings).GetProperty(key)!.GetValue(null), vm.Message);
    }

    [Fact]
    public async Task Cancel_StopsTheDoctorAndClosesTheWindow()
    {
        _doctor.WaitsForever = true;
        var running = Launcher.RunAsync(_game);
        while (_doctor.Calls == 0)
            await Task.Delay(5);
        var vm = Assert.Single(_dialogs.DiagnosesShown);
        var closed = false;
        vm.CloseRequested += () => closed = true;

        Assert.True(vm.IsRunning);
        vm.Cancel();
        await running.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(closed);
        Assert.Equal("", vm.Message);
    }

    private async Task<(DiagnosisViewModel Vm, Task Running)> StartHeld(params AgentProgress[] live)
    {
        _doctor.WaitsForever = true;
        _doctor.Live.AddRange(live);
        var running = Launcher.RunAsync(_game);
        while (_doctor.Calls == 0)
            await Task.Delay(5);
        return (Assert.Single(_dialogs.DiagnosesShown), running);
    }

    [Fact]
    public async Task UsageLimit_ShowsTheWait()
    {
        var (vm, running) = await StartHeld(new AgentProgress(Wait: TimeSpan.FromSeconds(33.2)));

        var expected = string.Format(Strings.DiagnosisWaitingText, 34);
        for (var i = 0; i < 200 && vm.RunningText != expected; i++)
            await Task.Delay(5);
        Assert.Equal(expected, vm.RunningText);

        vm.Cancel();
        await running;
    }

    [Fact]
    public void AfterTheWait_ItIsInvestigatingAgain()
    {
        Assert.Equal(Strings.DiagnosisRunningText, AgentTexts.Running(new AgentProgress()));
        Assert.Equal(
            Strings.DiagnosisRunningText,
            AgentTexts.Running(new AgentProgress(new AgentStep("list_mods", new Dictionary<string, string>()))));
    }

    /// <summary>Trying again with the same slow model would fail again.</summary>
    [Fact]
    public void TimedOut_SuggestsAnotherModel() => Assert.Contains("MODEASY_AI_MODEL", Strings.AiErrorTimedOut);

    /// <summary>Closing the window always cancels, also when it had already finished.</summary>
    [Fact]
    public async Task Cancel_AfterFinishing_DoesNothing() => (await Diagnose()).Cancel();

    // --- Texts of the steps ---

    [Theory]
    [InlineData("list_mods", "Listing the mods")]
    [InlineData("read_log_lines", "Reading lines 3 to 9 of the log")]
    [InlineData("check_patches", "Checking what A B changes in the game")]
    [InlineData("format_disk", "Unknown step: format_disk")]
    public async Task Steps_AreReadable(string tool, string expected)
    {
        _doctor.Result = FakeDoctor.Report() with
        {
            Steps =
            [
                new AgentStep(tool, new Dictionary<string, string> { ["mod"] = "A\nB", ["from"] = "3", ["to"] = "9" }),
                new AgentStep(tool, new Dictionary<string, string> { ["mod"] = "A\nB", ["from"] = "3", ["to"] = "9" }, Failed: true)
            ]
        };

        Assert.Equal([expected, $"{expected} (failed)"], (await Diagnose()).Steps);
    }

    /// <summary>The model may leave out the arguments.</summary>
    [Fact]
    public async Task StepWithoutArguments_DoesNotFail()
    {
        _doctor.Result = FakeDoctor.Report() with { Steps = [new AgentStep("read_log_lines", new Dictionary<string, string>(), true)] };

        Assert.Equal(["Reading lines ? to ? of the log (failed)"], (await Diagnose()).Steps);
    }

    // --- Menu ---

    [Fact]
    public async Task Menu_IsAvailableEvenIfTheExeIsGone_AndOffWhileUpdating()
    {
        using var checking = new TestChecking();
        var main = checking.CreateViewModel(
            new GameLibrary(new InMemoryGamesStore(_game), new PhysicalFileSystem()), _dialogs, diagnosis: Launcher);
        await main.InitializeAsync();
        var card = Assert.Single(main.Games);

        Assert.True(card.IsNotFound);
        Assert.True(card.DiagnoseCommand!.CanExecute(card));
        await main.DiagnoseCommand.ExecuteAsync(card);
        Assert.Equal(1, _doctor.Calls);

        main.IsBusy = true;
        Assert.False(card.DiagnoseCommand.CanExecute(card));
    }
}
