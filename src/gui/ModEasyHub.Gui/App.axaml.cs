using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Icons;
using ModEasyHub.Core.IO;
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
            var window = new MainWindow();
            var viewModel = new MainViewModel(library, new AvaloniaDialogService(window));
            window.DataContext = viewModel;
            window.Opened += async (_, _) => await viewModel.InitializeAsync();
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}