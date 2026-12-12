using Avalonia.Controls;
using ModEasyHub.Gui.ViewModels;

namespace ModEasyHub.Gui.Views;

/// <summary>Selector de repo. Se cierra con el repo elegido, o con <c>null</c> si se cancela o se cierra la ventana.</summary>
public partial class RepoPickerWindow : Window
{
    public RepoPickerWindow()
    {
        InitializeComponent();
        OkButton.Click += (_, _) => Confirm();
        CancelButton.Click += (_, _) => Close(null);
        RepoList.DoubleTapped += (_, _) => Confirm();
    }

    private void Confirm()
    {
        if (DataContext is RepoPickerViewModel { Selected: { } repo })
            Close(repo);
    }
}
