using ModEasyHub.Core.Games;
using ModEasyHub.Gui.Tests.TestDoubles;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests;

public sealed class MainViewModelRepositoriesTests : IDisposable
{
    private readonly TestChecking _checking = new();
    private readonly InMemoryGamesStore _store = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly MainViewModel _vm;

    public MainViewModelRepositoriesTests()
    {
        _vm = _checking.CreateViewModel(new GameLibrary(_store, new FakeFileSystem()), _dialogs);
    }

    public void Dispose() => _checking.Dispose();

    [Fact]
    public async Task ManageRepositories_OpensWindowWithLibraryRepos()
    {
        await _vm.InitializeAsync();

        await _vm.ManageRepositoriesCommand.ExecuteAsync(null);

        Assert.Single(_dialogs.RepositoriesShown);
    }

    [Fact]
    public async Task ManageRepositories_WhileLoadFailed_CannotExecute()
    {
        _store.ThrowOnLoad = true;
        await _vm.InitializeAsync();

        Assert.True(_vm.IsLoadFailed);
        Assert.False(_vm.ManageRepositoriesCommand.CanExecute(null));
    }
}
