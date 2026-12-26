using System.Reflection;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ModEasyHub.Agent;
using ModEasyHub.Core.AppUpdates;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Icons;
using ModEasyHub.Core.IO;
using ModEasyHub.Core.Mods;
using ModEasyHub.Core.Repos;
using ModEasyHub.Core.Storage;
using ModEasyHub.Gui.Services;
using ModEasyHub.Gui.ViewModels;
using ModEasyHub.Gui.Views;

namespace ModEasyHub.Gui;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var library = new GameLibrary(
                new JsonGamesStore(AppDataPaths.GetGamesFilePath()),
                new PhysicalFileSystem(),
                new FileIconStore(AppDataPaths.GetIconsDirectory()));
            var cache = new JsonRepoCacheStore(AppDataPaths.GetRepoCacheFilePath());
            var registry = cache.Load();
            var source = new GitHubReleaseSource(new HttpClient { Timeout = TimeSpan.FromSeconds(30) });
            var checker = new ReleaseChecker(source, registry, cache);
            var updater = new ModUpdater(
                library, registry, source, new PackageInstaller(), AppDataPaths.GetDownloadsDirectory());
            // Sin -p:Version (compilado desde el código fuente) es 0.0.0-dev, es decir, null: "dev".
            var currentVersion = AppVersion.FromInformationalVersion(
                typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
            var window = new MainWindow();
            var dialogs = new AvaloniaDialogService(window);
            var diagnosis = new DiagnosisLauncher(
                dialogs, new ConsentStore(Path.Combine(AppDataPaths.GetDataDirectory(), "ai-consent.json")),
                () => AgentSettings.FromEnvironment(), settings => new DoctorAgent(ModelClient.Create(settings)));
            var viewModel = new MainViewModel(
                library, dialogs, checker, registry, updater, new AppUpdateChecker(source), currentVersion, diagnosis);
            window.DataContext = viewModel;
            window.Opened += async (_, _) => await viewModel.InitializeAsync();
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}