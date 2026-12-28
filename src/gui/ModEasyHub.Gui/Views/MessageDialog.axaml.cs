using Avalonia.Controls;
using ModEasyHub.Gui.Resources;

namespace ModEasyHub.Gui.Views;

/// <summary>
/// Diálogo modal. Como aviso tiene un único botón OK; como confirmación, un botón de confirmar
/// y otro de cancelar. Cerrar la ventana equivale a cancelar (resultado <c>false</c>).
/// </summary>
public partial class MessageDialog : Window
{
    public MessageDialog()
    {
        InitializeComponent();
        OkButton.Content = Strings.OkButton;
        OkButton.Click += (_, _) => Close(true);
        CancelButton.Content = Strings.CancelButton;
        CancelButton.Click += (_, _) => Close(false);
    }

    public MessageDialog(string title, string message) : this()
    {
        Title = title;
        MessageText.Text = message;
    }

    public static MessageDialog CreateConfirm(string title, string message, string confirmText, string? cancelText = null)
    {
        var dialog = new MessageDialog(title, message);
        dialog.OkButton.Content = confirmText;
        if (cancelText is not null)
            dialog.CancelButton.Content = cancelText;
        // Acción destructiva: Enter y Esc cancelan; confirmar exige pulsar el botón.
        dialog.OkButton.IsDefault = false;
        dialog.OkButton.IsCancel = false;
        dialog.CancelButton.IsVisible = true;
        dialog.CancelButton.IsDefault = true;
        dialog.CancelButton.IsCancel = true;
        return dialog;
    }
}
