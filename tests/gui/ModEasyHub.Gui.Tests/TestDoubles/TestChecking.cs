using ModEasyHub.Agent;
using ModEasyHub.Core.AppUpdates;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Repos;
using ModEasyHub.Gui.Services;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Tests.TestDoubles;

/// <summary>
/// What <see cref="MainViewModel"/> needs to check repos and update mods, without network: a
/// <see cref="FakeReleaseSource"/>, a registry, and a cache file and downloads folder in a temporary folder
/// that is deleted on <see cref="Dispose"/>.
/// </summary>
public sealed class TestChecking : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "modeasy-gui-tests-" + Guid.NewGuid().ToString("N"));

    public FakeReleaseSource Source { get; } = new();

    public RepoRegistry Registry { get; } = new();

    public string CacheFile => Path.Combine(_dir, "repos-cache.json");

    /// <summary>Where the view model's <see cref="ModUpdater"/> downloads packages.</summary>
    public string DownloadsDirectory => Path.Combine(_dir, "downloads");

    /// <param name="currentVersion">Versión del programa; por defecto <c>null</c> ("dev"), que no consulta GitHub, así
    /// <see cref="FakeReleaseSource.TotalCalls"/> solo cuenta los repos de mods.</param>
    public MainViewModel CreateViewModel(GameLibrary library, IDialogService dialogs, AppVersion? currentVersion = null,
        DiagnosisLauncher? diagnosis = null, PackageReviewer? reviewer = null)
    {
        reviewer ??= new PackageReviewer(
            dialogs, new ConsentStore(Path.Combine(_dir, "consent.json")),
            () => AgentSettings.FromEnvironment(_ => null), _ => throw new InvalidOperationException("No AI in this test."));
        return new(library, dialogs,
            new ReleaseChecker(Source, Registry, new JsonRepoCacheStore(CacheFile)), Registry,
            new ModUpdater(library, Registry, Source, new PackageInstaller(), DownloadsDirectory, reviewer: reviewer),
            new AppUpdateChecker(Source), currentVersion,
            diagnosis ?? new DiagnosisLauncher(
                dialogs, new ConsentStore(Path.Combine(_dir, "consent.json")),
                () => AgentSettings.FromEnvironment(_ => null), _ => throw new InvalidOperationException("No AI in this test.")),
            reviewer);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }
}
