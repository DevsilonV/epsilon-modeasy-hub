using ModEasyHub.Core.Games;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class MainViewModelRemoveTests : IDisposable
{
    private readonly TestChecking _checking = new();
    private readonly Game _alpha = Game.FromExePath(TestPaths.Exe("Alpha"));
    private readonly InMemoryGamesStore _store;
    private readonly FakeFileSystem _fs;
    private readonly FakeDialogService _dialogs = new();
    private readonly MainViewModel _vm;

    public MainViewModelRemoveTests()
    {
        _store = new InMemoryGamesStore(_alpha);
        _fs = new FakeFileSystem(_alpha.ExePath);
        _vm = _checking.CreateViewModel(new GameLibrary(_store, _fs), _dialogs);
    }

    public void Dispose() => _checking.Dispose();

    [Fact]
    public async Task Remove_Confirmed_RemovesCard_AndShowsEmptyStateWhenLast()
    {
        _dialogs.ConfirmResult = true;
        await _vm.InitializeAsync();

        await _vm.RemoveGameCommand.ExecuteAsync(_vm.Games[0]);

        Assert.Empty(_vm.Games);
        Assert.True(_vm.IsEmpty);
        Assert.Empty(_store.Games);
    }

    [Fact]
    public async Task Remove_AsksConfirmation_WithListOnlyMessage()
    {
        await _vm.InitializeAsync();

        await _vm.RemoveGameCommand.ExecuteAsync(_vm.Games[0]);

        Assert.Equal(1, _dialogs.ConfirmCalls);
        Assert.Equal("Remove this game from the list? Your game files will not be deleted.", _dialogs.LastConfirmMessage);
    }

    [Fact]
    public async Task Remove_Declined_ChangesNothing()
    {
        _dialogs.ConfirmResult = false;
        await _vm.InitializeAsync();

        await _vm.RemoveGameCommand.ExecuteAsync(_vm.Games[0]);

        Assert.Single(_vm.Games);
        Assert.Equal(0, _store.SaveCalls);
    }

    [Fact]
    public async Task Remove_NotFoundGame_CanBeRemoved()
    {
        _fs.Remove(_alpha.ExePath);
        _dialogs.ConfirmResult = true;
        await _vm.InitializeAsync();

        await _vm.RemoveGameCommand.ExecuteAsync(_vm.Games[0]);

        Assert.Empty(_vm.Games);
    }

    [Fact]
    public async Task Remove_SaveFails_ShowsMessage_AndCardIsGone()
    {
        _dialogs.ConfirmResult = true;
        await _vm.InitializeAsync();
        _store.ThrowOnSave = true;

        await _vm.RemoveGameCommand.ExecuteAsync(_vm.Games[0]);

        var (_, message) = Assert.Single(_dialogs.Messages);
        Assert.Equal("The games list could not be saved. Your changes may be lost if the app closes.", message);
        Assert.Empty(_vm.Games);
    }

    [Fact]
    public async Task Remove_WhileLoadFailed_CannotExecute()
    {
        _store.ThrowOnLoad = true;
        await _vm.InitializeAsync();

        Assert.True(_vm.IsLoadFailed);
        Assert.False(_vm.RemoveGameCommand.CanExecute(null));
    }
}
