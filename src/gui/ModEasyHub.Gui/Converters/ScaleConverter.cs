using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace ModEasyHub.Gui.Converters;

/// <summary>
/// Aplica una escala (un double del view model) según lo que pida la propiedad de destino:
/// <list type="bullet">
/// <item><see cref="ITransform"/>: un <see cref="ScaleTransform"/> con esa escala (para <c>LayoutTransformControl</c>).</item>
/// <item><see cref="Thickness"/>: el parámetro (por ejemplo <c>"0,16,0,0"</c>) multiplicado por la escala.</item>
/// <item><see cref="double"/>: el parámetro (por ejemplo <c>"12"</c>) multiplicado por la escala.</item>
/// </list>
/// Así el view model solo expone números y no depende de Avalonia.
/// </summary>
public sealed class ScaleConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var scale = value is double d ? d : 1.0;

        if (typeof(ITransform).IsAssignableFrom(targetType))
            return new ScaleTransform(scale, scale);

        var text = parameter as string ?? "0";
        if (targetType == typeof(Thickness))
        {
            var t = Thickness.Parse(text);
            return new Thickness(t.Left * scale, t.Top * scale, t.Right * scale, t.Bottom * scale);
        }

        return double.Parse(text, CultureInfo.InvariantCulture) * scale;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
