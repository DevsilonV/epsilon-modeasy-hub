using Avalonia.Controls;
using Avalonia.Input;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Views;

/// <summary>Starts the diagnosis when it opens. Closing it in any way (✕, Esc) cancels it.</summary>
public partial class DiagnosisWindow : Window
{
    public DiagnosisWindow()
    {
        InitializeComponent();
        Opened += async (_, _) =>
        {
            if (DataContext is not DiagnosisViewModel vm)
                return;
            vm.CloseRequested += Close;
            await vm.RunAsync();
        };
        Closed += (_, _) => (DataContext as DiagnosisViewModel)?.Cancel();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                Close();
        };
    }
}
