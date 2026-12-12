using System.Globalization;
using Avalonia;
using Avalonia.Media;
using ModEasyHub.Gui.Converters;

namespace ModEasyHub.Gui.Tests;

public sealed class ScaleConverterTests
{
    private readonly ScaleConverter _converter = new();

    [Fact]
    public void ToTransform_IsScaleTransform()
    {
        var result = Assert.IsType<ScaleTransform>(_converter.Convert(1.5, typeof(ITransform), null, CultureInfo.InvariantCulture));

        Assert.Equal(1.5, result.ScaleX);
        Assert.Equal(1.5, result.ScaleY);
    }

    [Fact]
    public void ToThickness_ScalesParameter()
    {
        var result = _converter.Convert(1.5, typeof(Thickness), "0,16,0,0", CultureInfo.InvariantCulture);

        Assert.Equal(new Thickness(0, 24, 0, 0), result);
    }

    [Fact]
    public void ToDouble_ScalesParameter()
    {
        Assert.Equal(18.0, _converter.Convert(1.5, typeof(double), "12", new CultureInfo("es-ES")));
    }
}
