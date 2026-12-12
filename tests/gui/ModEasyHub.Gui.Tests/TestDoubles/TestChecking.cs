using ModEasyHub.Core.Games;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Services;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests.TestDoubles;

/// <summary>
/// What <see cref="MainViewModel"/> needs to check repos, without network: a <see cref="FakeReleaseSource"/>,
/// a registry and a cache file in a temporary folder that is deleted on <see cref="Dispose"/>.
/// </summary>
public sealed class TestChecking : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "modeasy-gui-tests-" + Guid.NewGuid().ToString("N"));

    public FakeReleaseSource Source { get; } = new();

    public RepoRegistry Registry { get; } = new();

    public string CacheFile => Path.Combine(_dir, "repos-cache.json");

    public MainViewModel CreateViewModel(GameLibrary library, IDialogService dialogs) =>
        new(library, dialogs, new ReleaseChecker(Source, Registry, new JsonRepoCacheStore(CacheFile)), Registry);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }
}
