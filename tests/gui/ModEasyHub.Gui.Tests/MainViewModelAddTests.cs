using ModEasyHub.Core.Games;
using ModEasyHub.Core.IO;
using ModEasyHub.Core.Storage;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class MainViewModelAddTests : IDisposable
{
    private readonly TestChecking _checking = new();
    private readonly InMemoryGamesStore _store = new();
    private readonly FakeFileSystem _fs = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly MainViewModel _vm;

    public MainViewModelAddTests()
    {
        _vm = _checking.CreateViewModel(new GameLibrary(_store, _fs), _dialogs);
    }

    public void Dispose() => _checking.Dispose();

    [Fact]
    public async Task AddGame_ValidExe_AppearsInGamesAndIsNotEmpty()
    {
        var exe = TestPaths.Exe("Alpha");
        _dialogs.PathToPick = exe;
        _fs.Add(exe);
        await _vm.InitializeAsync();

        await _vm.AddGameCommand.ExecuteAsync(null);

        Assert.Equal("Alpha", Assert.Single(_vm.Games).Name);
        Assert.False(_vm.IsEmpty);
    }

    [Fact]
    public async Task AddGame_Persists_AcrossNewViewModelOnSameFile()
    {
        var dir = Directory.CreateTempSubdirectory("modeasy-gui-tests-");
        try
        {
            var exe = Path.Combine(dir.FullName, "Alpha.exe");
            File.WriteAllBytes(exe, []);
            var gamesFile = Path.Combine(dir.FullName, "games.json");

            MainViewModel NewVm(FakeDialogService dialogs) =>
                _checking.CreateViewModel(new GameLibrary(new JsonGamesStore(gamesFile), new PhysicalFileSystem()), dialogs);

            var vm1 = NewVm(new FakeDialogService { PathToPick = exe });
            await vm1.InitializeAsync();
            await vm1.AddGameCommand.ExecuteAsync(null);

            var vm2 = NewVm(new FakeDialogService());
            await vm2.InitializeAsync();

            Assert.Equal("Alpha", Assert.Single(vm2.Games).Name);
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task AddGame_PickerCancelled_DoesNothing()
    {
        _dialogs.PathToPick = null;
        await _vm.InitializeAsync();

        await _vm.AddGameCommand.ExecuteAsync(null);

        Assert.Empty(_vm.Games);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Fact]
    public async Task AddGame_WhilePickerOpen_CannotExecuteAgain()
    {
        var gate = new TaskCompletionSource<string?>();
        _dialogs.PickGate = gate;
        await _vm.InitializeAsync();

        var running = _vm.AddGameCommand.ExecuteAsync(null);

        Assert.False(_vm.AddGameCommand.CanExecute(null));
        gate.SetResult(null);
        await running;
        Assert.True(_vm.AddGameCommand.CanExecute(null));
        Assert.Equal(1, _dialogs.PickCalls);
    }

    [Fact]
    public async Task AddGame_Duplicate_ShowsAlreadyAddedMessage_AndKeepsOneCard()
    {
        var exe = TestPaths.Exe("Alpha");
        _dialogs.PathToPick = exe;
        _fs.Add(exe);
        await _vm.InitializeAsync();

        await _vm.AddGameCommand.ExecuteAsync(null);
        await _vm.AddGameCommand.ExecuteAsync(null);

        var (title, message) = Assert.Single(_dialogs.Messages);
        Assert.Equal("Something went wrong", title);
        Assert.Equal("This game is already added.", message);
        Assert.Single(_vm.Games);
    }

    [Fact]
    public async Task AddGame_NotAnExe_ShowsNotExeMessage()
    {
        _dialogs.PathToPick = TestPaths.Exe("Alpha").Replace(".exe", ".txt");
        await _vm.InitializeAsync();

        await _vm.AddGameCommand.ExecuteAsync(null);

        var (_, message) = Assert.Single(_dialogs.Messages);
        Assert.Equal("Please select an .exe file.", message);
        Assert.Empty(_vm.Games);
    }

    [Fact]
    public async Task AddGame_Success_ShowsNoMessage()
    {
        var exe = TestPaths.Exe("Alpha");
        _dialogs.PathToPick = exe;
        _fs.Add(exe);
        await _vm.InitializeAsync();

        await _vm.AddGameCommand.ExecuteAsync(null);

        Assert.Empty(_dialogs.Messages);
    }

    [Fact]
    public async Task AddGame_SaveFails_ShowsMessage_AndCardStillShown()
    {
        var exe = TestPaths.Exe("Alpha");
        _dialogs.PathToPick = exe;
        _fs.Add(exe);
        _store.ThrowOnSave = true;
        await _vm.InitializeAsync();

        await _vm.AddGameCommand.ExecuteAsync(null);

        var (_, message) = Assert.Single(_dialogs.Messages);
        Assert.Equal("The games list could not be saved. Your changes may be lost if the app closes.", message);
        Assert.Single(_vm.Games);
    }
}
