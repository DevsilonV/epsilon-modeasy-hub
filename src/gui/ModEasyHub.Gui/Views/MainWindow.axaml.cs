using Avalonia.Controls;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        // La cuadrícula de juegos se adapta al ancho de la ventana (ver GridLayout).
        SizeChanged += (_, e) => (DataContext as MainViewModel)?.UpdateLayout(e.NewSize.Width);
    }
}