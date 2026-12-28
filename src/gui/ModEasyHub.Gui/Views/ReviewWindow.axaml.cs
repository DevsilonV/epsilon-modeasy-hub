using Avalonia.Controls;

namespace ModEasyHub.Gui.Views;

/// <summary>The warning of the Reviewer. Its result is true only for "Install anyway"; closing it (✕, Esc) is false.</summary>
public partial class ReviewWindow : Window
{
    public ReviewWindow()
    {
        InitializeComponent();
        InstallButton.Click += (_, _) => Close(true);
        CancelButton.Click += (_, _) => Close(false);
    }
}
