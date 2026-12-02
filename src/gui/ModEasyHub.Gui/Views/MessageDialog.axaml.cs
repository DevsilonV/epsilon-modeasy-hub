using Avalonia.Controls;
using ModEasyHub.Gui.Resources;

namespace ModEasyHub.Gui.Views;

/// <summary>Aviso modal con un único botón OK.</summary>
public partial class MessageDialog : Window
{
    public MessageDialog()
    {
        InitializeComponent();
        OkButton.Content = Strings.OkButton;
        OkButton.Click += (_, _) => Close();
    }

    public MessageDialog(string title, string message) : this()
    {
        Title = title;
        MessageText.Text = message;
    }
}
