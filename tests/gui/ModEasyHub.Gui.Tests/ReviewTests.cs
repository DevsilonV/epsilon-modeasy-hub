using ModEasyHub.Agent;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.IO;
using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Resources;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

/// <summary>The review of a package, from "Install mods" to the installed game (or the untouched one).</summary>
public sealed class ReviewTests : IDisposable
{
    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");
    private const string ZipUrl = "https://example.test/v12/REPO.zip";

    private readonly TempDir _temp = new();
    private readonly TestChecking _checking = new();
    private readonly FakeDialogService _dialogs = new() { ConfirmResult = true };
    private readonly FakeReviewer _ai = new();
    private readonly Dictionary<string, string?> _environment = new()
    {
        ["MODEASY_AI_KEY"] = "secret", ["MODEASY_AI_ENDPOINT"] = "https://ai.example/v1/", ["MODEASY_AI_MODEL"] = "flash"
    };
    private readonly ConsentStore _consent;
    private readonly MainViewModel _vm;

    public ReviewTests()
    {
        Directory.CreateDirectory(_temp.File("REPO"));
        File.WriteAllText(_temp.File("REPO/REPO.exe"), "game exe");
        var store = new InMemoryGamesStore(Game.FromExePath(_temp.File("REPO/REPO.exe")) with { Repo = Modpacks });
        store.Repos.Add(Modpacks);

        var zipPath = _temp.File("package.zip");
        new ZipBuilder().Add("BepInEx/core/BepInEx.dll", new byte[100]).Save(zipPath);
        var zip = File.ReadAllBytes(zipPath);
        _checking.Source.Downloads[ZipUrl] = zip;
        _checking.Source.Results[Modpacks] = new ReleaseFetchResult(FetchStatus.Fetched,
            new ReleaseInfo(12, "v12", [new ReleaseAsset("REPO.zip", zip.Length, ZipUrl, "sha256:v12")]), "\"etag\"");

        _consent = new ConsentStore(_temp.File("consent.json"));
        _vm = _checking.CreateViewModel(
            new GameLibrary(store, new PhysicalFileSystem()), _dialogs, reviewer: new PackageReviewer(
                _dialogs, _consent, () => AgentSettings.FromEnvironment(_environment.GetValueOrDefault), _ => _ai));
    }

    public void Dispose()
    {
        _checking.Dispose();
        _temp.Dispose();
    }

    private static AgentResult Problem => FakeDoctor.Report(
        new Finding("A needs B", Severity.Likely, "B is not in the package.", [new Evidence("r2", "requires B")]),
        new Finding("C may fail", Severity.Possible, "It is old.", [new Evidence("r3", "missing in the game")]));

    private GameCardViewModel Card => Assert.Single(_vm.Games);

    private bool IsInstalled => Directory.Exists(_temp.File("REPO/BepInEx"));

    private async Task Install()
    {
        await _vm.InitializeAsync();
        await _vm.UpdateModsCommand.ExecuteAsync(Card).WaitAsync(TimeSpan.FromSeconds(10));
    }

    private static async Task Until(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("Condition not met in 5 s.");
            await Task.Delay(5);
        }
    }

    private void AssertInstalledWithoutWarning()
    {
        Assert.Empty(_dialogs.ReviewsShown);
        Assert.True(IsInstalled);
        Assert.Equal(Strings.UpdateDoneTitle, Assert.Single(_dialogs.Messages).Title);
    }

    // --- Without a warning ---

    [Fact]
    public async Task NoProblems_Installs()
    {
        await Install();

        Assert.Equal(1, _ai.Calls);
        AssertInstalledWithoutWarning();
    }

    [Fact]
    public async Task NotSetUp_InstallsWithoutAskingAnything()
    {
        _environment["MODEASY_AI_KEY"] = null;

        await Install();

        Assert.Equal(0, _ai.Calls + _dialogs.ConfirmCalls);
        AssertInstalledWithoutWarning();
    }

    [Theory]
    [InlineData(AgentError.KeyRejected)]
    [InlineData(AgentError.Network)]
    [InlineData(AgentError.TimedOut)]
    public async Task AiFails_Installs(AgentError error)
    {
        _ai.Result = FakeDoctor.Failure(error);

        await Install();

        Assert.Equal(1, _ai.Calls);
        AssertInstalledWithoutWarning();
    }

    /// <summary>Problems without evidence are not shown, so there is nothing to ask.</summary>
    [Fact]
    public async Task EverythingDiscarded_Installs()
    {
        _ai.Result = FakeDoctor.Report() with { Report = new AgentReport([], 2) };

        await Install();

        Assert.Equal(1, _ai.Calls);
        AssertInstalledWithoutWarning();
    }

    // --- Permission ---

    [Fact]
    public async Task Consent_NamesTheProvider_AndIsRemembered()
    {
        await Install();

        Assert.Equal(1, _dialogs.ConfirmCalls);
        Assert.Contains("ai.example", _dialogs.LastConfirmMessage);
        Assert.Equal(Strings.InstallWithoutReviewButton, _dialogs.LastConfirmCancelText);
        Assert.True(_consent.Read(new Uri("https://ai.example/v1/")));
    }

    [Fact]
    public async Task ConsentRefused_InstallsWithoutTheAi_AndIsRemembered()
    {
        _dialogs.ConfirmResult = false;

        await Install();

        Assert.Equal(1, _dialogs.ConfirmCalls);
        Assert.Equal(0, _ai.Calls);
        Assert.False(_consent.Read(new Uri("https://ai.example/v1/")));
        AssertInstalledWithoutWarning();
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task ConsentAlreadyAnswered_IsNotAskedAgain(bool accepted, int reviews)
    {
        _consent.Save(new Uri("https://ai.example/v1/"), accepted);

        await Install();

        Assert.Equal(0, _dialogs.ConfirmCalls);
        Assert.Equal(reviews, _ai.Calls);
        AssertInstalledWithoutWarning();
    }

    // --- Warning ---

    [Fact]
    public async Task Problems_ShowsThem()
    {
        _ai.Result = Problem with { Steps = [new AgentStep("list_mods", new Dictionary<string, string>())] };

        await Install();

        var vm = Assert.Single(_dialogs.ReviewsShown);
        Assert.Contains("REPO", vm.Title);
        Assert.Equal([Strings.ReviewLikelyLabel, Strings.ReviewPossibleLabel], vm.Findings.Select(f => f.Label));
        Assert.Equal("A needs B", vm.Findings[0].Title);
        Assert.Equal("B is not in the package.", vm.Findings[0].Reason);
        Assert.Equal(["Evidence: \"requires B\""], vm.Findings[0].Evidence);
        Assert.Equal([Strings.StepListMods], vm.Steps);
    }

    /// <summary>Closing the window gives the same answer as "Cancel".</summary>
    [Fact]
    public async Task Problems_Cancel_LeavesTheGameAlone()
    {
        _ai.Result = Problem;
        var installedDuringWarning = true;
        _dialogs.WhileReviewOpen = () => installedDuringWarning = IsInstalled;

        await Install();

        Assert.Single(_dialogs.ReviewsShown);
        Assert.False(installedDuringWarning);
        Assert.False(IsInstalled);
        Assert.Empty(_dialogs.Messages);
        Assert.True(Card.CanUpdate);
    }

    [Fact]
    public async Task Problems_InstallAnyway_Installs()
    {
        _ai.Result = Problem;
        _dialogs.InstallAnyway = true;

        await Install();

        Assert.Single(_dialogs.ReviewsShown);
        Assert.True(IsInstalled);
    }

    // --- Skip and cancel ---

    [Fact]
    public async Task Skip_InstallsNow()
    {
        _ai.WaitsForever = true;
        _ai.During = _ =>
        {
            _vm.SkipReviewCommand.Execute(null);
            return Task.CompletedTask;
        };

        await Install();

        Assert.Equal(1, _ai.Calls);
        AssertInstalledWithoutWarning();
    }

    [Fact]
    public async Task Skip_JustAsTheProblemsArrive_InstallsOnceWithoutWarning()
    {
        _ai.Result = Problem;
        _ai.During = _ =>
        {
            _vm.SkipReviewCommand.Execute(null);
            return Task.CompletedTask;
        };

        await Install();

        Assert.Equal(1, _ai.Calls);
        AssertInstalledWithoutWarning();
    }

    [Fact]
    public async Task Skip_OnceTheWarningIsOpen_DoesNotDecideForTheUser()
    {
        _ai.Result = Problem;
        _dialogs.WhileReviewOpen = () => _vm.SkipReviewCommand.Execute(null);

        await Install();

        Assert.Single(_dialogs.ReviewsShown);
        Assert.False(IsInstalled);
    }

    [Fact]
    public async Task Skip_WithoutAReview_DoesNotAffectTheNextOne()
    {
        _ai.Result = Problem;
        _vm.SkipReviewCommand.Execute(null);

        await Install();

        Assert.Single(_dialogs.ReviewsShown);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // just as the problems arrive
    public async Task Cancel_DuringTheReview_LeavesTheGameAlone(bool waits)
    {
        _ai.Result = Problem;
        _ai.WaitsForever = waits;
        _ai.During = _ =>
        {
            _vm.CancelUpdateCommand.Execute(null);
            return Task.CompletedTask;
        };

        await Install();

        Assert.Equal(1, _ai.Calls);
        Assert.Empty(_dialogs.ReviewsShown);
        Assert.Empty(_dialogs.Messages);
        Assert.False(IsInstalled);
    }

    // --- Card ---

    [Fact]
    public async Task Card_ShowsTheCurrentStep()
    {
        await _vm.InitializeAsync();
        var card = Card;
        _ai.During = async progress =>
        {
            await Until(() => card.IsReviewing);
            Assert.True(card.CanCancel);
            Assert.False(card.IsDownloading);
            Assert.Equal(Strings.ReviewingText, card.ProgressText);

            progress!.Report(new AgentProgress(
                new AgentStep("check_patches", new Dictionary<string, string> { ["mod"] = "REPOLib" })));
            await Until(() => card.ProgressText == "Checking what REPOLib changes in the game");

            progress.Report(new AgentProgress(Wait: TimeSpan.FromSeconds(3)));
            await Until(() => card.ProgressText == string.Format(Strings.DiagnosisWaitingText, 3));

            progress.Report(new AgentProgress());
            await Until(() => card.ProgressText == Strings.ReviewingText);
        };
        // If the checks above fail, the package is still installed, but without this result.
        _ai.Result = Problem;

        await _vm.UpdateModsCommand.ExecuteAsync(card).WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Single(_dialogs.ReviewsShown);
    }

    [Fact]
    public void Card_LateStep_IsIgnoredOnceInstalling()
    {
        var card = new GameCardViewModel(
            new GameItem(Game.FromExePath(_temp.File("REPO/REPO.exe")), GameStatus.Found),
            new ModStatusInfo(ModState.NotInstalled, null, "v12"), isChecking: false);
        card.StartUpdate();
        card.ReportProgress(new UpdateProgress(UpdatePhase.Reviewing, 10, 10));
        Assert.True(card.IsReviewing);
        card.ReportProgress(new UpdateProgress(UpdatePhase.Installing, 10, 10));

        card.ReportReview("Listing the mods");

        Assert.Equal(Strings.InstallingText, card.ProgressText);
        Assert.False(card.IsReviewing);
        Assert.False(card.CanCancel);
    }
}
