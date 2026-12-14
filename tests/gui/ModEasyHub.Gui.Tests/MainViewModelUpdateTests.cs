using ModEasyHub.Core.Games;
using ModEasyHub.Core.IO;
using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class MainViewModelUpdateTests : IDisposable
{
    private static readonly RepoRef Modpacks = new("DevsilonV", "modpacks");
    private const string ZipUrl = "https://example.test/v12/Mewgenics.zip";

    private readonly TempDir _temp = new();
    private readonly TestChecking _checking = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly string _gameFolder;
    private readonly InMemoryGamesStore _store;
    private readonly MainViewModel _vm;

    public MainViewModelUpdateTests()
    {
        _gameFolder = _temp.File("Mewgenics");
        Directory.CreateDirectory(_gameFolder);
        File.WriteAllText(Path.Combine(_gameFolder, "Mewgenics.exe"), "game exe");

        var game = Game.FromExePath(Path.Combine(_gameFolder, "Mewgenics.exe")) with { Repo = Modpacks };
        _store = new InMemoryGamesStore(game);
        _store.Repos.Add(Modpacks);
        _vm = _checking.CreateViewModel(new GameLibrary(_store, new PhysicalFileSystem()), _dialogs);

        Publish(ValidZip());
    }

    public void Dispose()
    {
        _checking.Dispose();
        _temp.Dispose();
    }

    private static byte[] ZipBytes(ZipBuilder zip)
    {
        var path = Path.Combine(Path.GetTempPath(), "modeasy-zip-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            zip.Save(path);
            return File.ReadAllBytes(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static byte[] ValidZip() => ZipBytes(new ZipBuilder()
        .Add("winhttp.dll", "loader")
        .Add("BepInEx/core/BepInEx.dll", new byte[4000]));

    /// <summary>Release 12 (v12) of the repo with Mewgenics.zip serving <paramref name="zip"/>.</summary>
    private void Publish(byte[] zip)
    {
        var asset = new ReleaseAsset("Mewgenics.zip", zip.Length, ZipUrl, "sha256:v12");
        _checking.Source.Results[Modpacks] =
            new ReleaseFetchResult(FetchStatus.Fetched, new ReleaseInfo(12, "v12", [asset]), "\"etag\"");
        _checking.Source.Downloads[ZipUrl] = zip;
    }

    private GameCardViewModel Card => Assert.Single(_vm.Games);

    private static async Task Until(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("Condition not met in 5 s.");
            await Task.Delay(10);
        }
    }

    /// <summary>Starts an update held half-way through the download; returns the running command.</summary>
    private async Task<Task> StartHeldUpdate()
    {
        _checking.Source.DownloadGate = new TaskCompletionSource();
        var running = _vm.UpdateModsCommand.ExecuteAsync(Card);
        await _checking.Source.DownloadStarted.Task;
        return running;
    }

    [Fact]
    public async Task Card_NotInstalled_InstallModsButtonEnabled()
    {
        await _vm.InitializeAsync();

        Assert.Equal("Install mods", Card.UpdateButtonText);
        Assert.True(Card.ShowUpdateButton);
        Assert.True(Card.CanUpdate);
        Assert.True(_vm.UpdateModsCommand.CanExecute(Card));
    }

    [Fact]
    public async Task Update_Success_ShowsDoneAndCardUpToDate()
    {
        await _vm.InitializeAsync();

        await _vm.UpdateModsCommand.ExecuteAsync(Card);

        Assert.Equal(("Done", "Mods for Mewgenics are now at v12."), Assert.Single(_dialogs.Messages));
        Assert.Equal("Up to date (v12)", Card.StatusText);
        Assert.Equal("Update mods", Card.UpdateButtonText);
        Assert.False(Card.CanUpdate);
        Assert.False(_vm.UpdateModsCommand.CanExecute(Card));
        Assert.False(Card.IsUpdating);
        Assert.False(_vm.IsBusy);
        Assert.True(File.Exists(Path.Combine(_gameFolder, "BepInEx", "core", "BepInEx.dll")));
        Assert.Equal(new InstalledPackage(12, "v12", "sha256:v12"), Assert.Single(_store.Games).Installed);
    }

    [Fact]
    public async Task Update_WhileRunning_AllModifyingCommandsDisabled()
    {
        await _vm.InitializeAsync();
        var card = Card;

        var running = await StartHeldUpdate();

        Assert.True(_vm.IsBusy);
        Assert.False(card.CanUpdate);
        Assert.False(_vm.UpdateModsCommand.CanExecute(card));
        Assert.False(_vm.AddGameCommand.CanExecute(null));
        Assert.False(_vm.RemoveGameCommand.CanExecute(card));
        Assert.False(_vm.ChangeRepoCommand.CanExecute(card));
        Assert.False(_vm.ManageRepositoriesCommand.CanExecute(null));
        Assert.False(_vm.ReloadCommand.CanExecute(null));
        Assert.True(_vm.CancelUpdateCommand.CanExecute(null));

        _checking.Source.DownloadGate!.SetResult();
        await running;

        Assert.False(_vm.IsBusy);
        Assert.True(_vm.AddGameCommand.CanExecute(null));
        Assert.True(_vm.RemoveGameCommand.CanExecute(Card));
        Assert.True(_vm.ManageRepositoriesCommand.CanExecute(null));
        Assert.True(_vm.ReloadCommand.CanExecute(null));
        Assert.False(_vm.CancelUpdateCommand.CanExecute(null));
    }

    [Fact]
    public async Task Update_Progress_UpdatesCard()
    {
        await _vm.InitializeAsync();
        var card = Card;

        var running = await StartHeldUpdate();
        await Until(() => card.ProgressValue > 0);

        Assert.True(card.IsUpdating);
        Assert.True(card.IsDownloading);
        Assert.InRange(card.ProgressValue, 1, 100);
        Assert.StartsWith("Downloading… ", card.ProgressText);
        Assert.EndsWith("%", card.ProgressText);
        Assert.False(card.ShowUpdateButton);
        Assert.False(card.ShowStatus);

        _checking.Source.DownloadGate!.SetResult();
        await running;
    }

    [Fact]
    public void Card_InstallingProgress_ShowsInstallingText()
    {
        var card = new GameCardViewModel(
            new GameItem(Game.FromExePath(Path.Combine(_gameFolder, "Mewgenics.exe")), GameStatus.Found),
            new ModStatusInfo(ModState.NotInstalled, null, "v12"), isChecking: false);

        card.StartUpdate();
        card.ReportProgress(new UpdateProgress(UpdatePhase.Installing, 10, 10));

        Assert.True(card.IsUpdating);
        Assert.False(card.IsDownloading);
        Assert.Equal("Installing…", card.ProgressText);
    }

    [Fact]
    public async Task Update_RefreshDuringUpdate_KeepsTheSameCard()
    {
        await _vm.InitializeAsync();
        var card = Card;
        var running = await StartHeldUpdate();

        await _vm.CheckForUpdatesCommand.ExecuteAsync(null);

        Assert.Same(card, Card);
        Assert.True(Card.IsUpdating);

        _checking.Source.DownloadGate!.SetResult();
        await running;
    }

    [Fact]
    public async Task Cancel_DuringDownload_NoMessageCardBackToAvailable()
    {
        await _vm.InitializeAsync();
        var running = await StartHeldUpdate();

        _vm.CancelUpdateCommand.Execute(null);
        await running;

        Assert.Empty(_dialogs.Messages);
        Assert.Equal("Mods available", Card.StatusText);
        Assert.False(Card.IsUpdating);
        Assert.True(Card.CanUpdate);
        Assert.False(_vm.IsBusy);
        Assert.False(Directory.Exists(Path.Combine(_gameFolder, "BepInEx")));
    }

    [Fact]
    public async Task Update_DownloadFails_ShowsMappedMessage()
    {
        await _vm.InitializeAsync();
        _checking.Source.FailDownloadAfterBytes = 0;

        await _vm.UpdateModsCommand.ExecuteAsync(Card);

        var message = Assert.Single(_dialogs.Messages);
        Assert.Equal("Something went wrong", message.Title);
        Assert.Equal(UpdateErrorMessages.For(new UpdateResult(UpdateError.DownloadFailed)), message.Message);
        Assert.Equal("Mods available", Card.StatusText);
    }

    [Fact]
    public async Task Update_InvalidPackage_MessageNamesTheFile()
    {
        Publish(ZipBytes(new ZipBuilder().Add("BepInEx/core/BepInEx.dll").Add("readme.txt")));
        await _vm.InitializeAsync();

        await _vm.UpdateModsCommand.ExecuteAsync(Card);

        Assert.Equal("The package contains a file that isn't allowed: readme.txt", Assert.Single(_dialogs.Messages).Message);
    }

    [Fact]
    public async Task Update_ExeNotFoundCard_CannotUpdate()
    {
        File.Delete(Path.Combine(_gameFolder, "Mewgenics.exe"));

        await _vm.InitializeAsync();

        Assert.False(Card.CanUpdate);
        Assert.False(Card.ShowUpdateButton);
        Assert.False(_vm.UpdateModsCommand.CanExecute(Card));
    }

    [Theory]
    [InlineData(ModState.NotInstalled, true, true, "Install mods")]
    [InlineData(ModState.UpdateAvailable, true, true, "Update mods")]
    [InlineData(ModState.UpToDate, true, false, "Update mods")]
    [InlineData(ModState.NoPackage, false, false, "Update mods")]
    [InlineData(ModState.NoRepoWithPackage, false, false, "Update mods")]
    [InlineData(ModState.ChooseRepo, false, false, "Update mods")]
    [InlineData(ModState.CheckFailed, false, false, "Update mods")]
    [InlineData(ModState.AmbiguousPackage, false, false, "Update mods")]
    public void Card_ButtonByState(ModState state, bool shown, bool canUpdate, string text)
    {
        var card = new GameCardViewModel(
            new GameItem(Game.FromExePath(Path.Combine(_gameFolder, "Mewgenics.exe")), GameStatus.Found),
            new ModStatusInfo(state, "v11", "v12"), isChecking: false);

        Assert.Equal(shown, card.ShowUpdateButton);
        Assert.Equal(canUpdate, card.CanUpdate);
        Assert.Equal(text, card.UpdateButtonText);
    }

    [Fact]
    public void UpdateErrorMessages_EveryValueHasText()
    {
        var texts = Enum.GetValues<UpdateError>()
            .Select(e => UpdateErrorMessages.For(new UpdateResult(e)))
            .ToList();

        Assert.All(texts, t => Assert.False(string.IsNullOrWhiteSpace(t)));
        Assert.Equal(texts.Count, texts.Distinct().Count());
    }

    [Fact]
    public void UpdateErrorMessages_EveryPackageProblemHasText()
    {
        var texts = Enum.GetValues<PackageProblem>()
            .Select(p => UpdateErrorMessages.For(
                new UpdateResult(UpdateError.InvalidPackage, new PackageValidation(p, "x/y.dll", 10))))
            .ToList();

        Assert.All(texts, t => Assert.False(string.IsNullOrWhiteSpace(t)));
        Assert.Equal(texts.Count, texts.Distinct().Count());
        Assert.DoesNotContain("{0}", string.Concat(texts));
    }

    [Theory]
    [InlineData(PackageProblem.FileNotAllowed, "The package contains a file that isn't allowed: x/y.dll")]
    [InlineData(PackageProblem.WrappedInFolder, "The package has an extra folder around BepInEx. Zip the contents, not the folder.")]
    public void UpdateErrorMessages_PackageProblemText(PackageProblem problem, string expected)
    {
        var result = new UpdateResult(UpdateError.InvalidPackage, new PackageValidation(problem, "x/y.dll", 10));

        Assert.Equal(expected, UpdateErrorMessages.For(result));
    }

    [Fact]
    public void UpdateErrorMessages_FilesInUse_ExactText()
    {
        Assert.Equal("Some files are in use. Close the game and try again.",
            UpdateErrorMessages.For(new UpdateResult(UpdateError.FilesInUse)));
    }
}
