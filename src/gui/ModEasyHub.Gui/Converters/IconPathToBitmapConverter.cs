using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;

namespace ModEasyHub.Gui.Converters;

/// <summary>
/// Convierte la ruta de un icono guardado en un Bitmap. Así el view model no depende de Avalonia.
/// Si la ruta es nula o el archivo no se puede leer o decodificar, devuelve null (la tarjeta queda sin imagen).
/// </summary>
public sealed class IconPathToBitmapConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string path)
            return null;

        try
        {
            return new Bitmap(path);
        }
        catch (Exception)
        {
            // Icono borrado entre listado y pintado, o archivo dañado: es decorativo, no se avisa.
            return null;
        }
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
