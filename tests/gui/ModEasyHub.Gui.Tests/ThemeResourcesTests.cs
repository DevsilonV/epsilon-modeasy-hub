using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ModEasyHub.Gui.Tests;

/// <summary>
/// Avalonia no avisa si una vista pide un color que no existe: simplemente no lo pinta (así se perdió el borde de
/// las tarjetas, que pedía un color del Fluent clásico que Fluent2 no tiene). Estos tests lo impiden.
/// </summary>
public sealed partial class ThemeResourcesTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string GuiSourceDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "epsilon-modeasy-hub.sln")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "src", "gui", "ModEasyHub.Gui");
    }

    private static string ThemeFile => Path.Combine(GuiSourceDir(), "Resources", "Theme.axaml");

    /// <summary>Claves definidas en cada variante (Dark, Light) del diccionario de temas de Theme.axaml.</summary>
    private static Dictionary<string, HashSet<string>> ThemeKeys()
    {
        var doc = XDocument.Load(ThemeFile);
        return doc.Descendants()
            .Where(e => e.Name.LocalName == "ResourceDictionary" && e.Attribute(X + "Key") is not null)
            .ToDictionary(
                e => e.Attribute(X + "Key")!.Value,
                e => e.Elements().Select(c => c.Attribute(X + "Key")?.Value).OfType<string>().ToHashSet());
    }

    [GeneratedRegex(@"\{DynamicResource\s+([A-Za-z0-9_]+)\s*\}")]
    private static partial Regex DynamicResource();

    [Fact]
    public void Theme_HasDarkAndLightWithSameKeys()
    {
        var keys = ThemeKeys();

        Assert.True(keys.ContainsKey("Dark"), "Theme.axaml has no Dark dictionary");
        Assert.True(keys.ContainsKey("Light"), "Theme.axaml has no Light dictionary");
        Assert.Equal(keys["Dark"].Order(), keys["Light"].Order());
    }

    [Fact]
    public void EveryDynamicResourceInViews_IsDefinedInTheme()
    {
        var defined = ThemeKeys()["Dark"];
        var files = Directory.GetFiles(GuiSourceDir(), "*.axaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

        foreach (var file in files)
            foreach (Match m in DynamicResource().Matches(File.ReadAllText(file)))
                Assert.True(defined.Contains(m.Groups[1].Value),
                    $"{Path.GetFileName(file)} uses {m.Groups[1].Value}, which Theme.axaml does not define");
    }

    [Fact]
    public void EveryOverriddenThemeKey_ExistsInFluent2()
    {
        // Las claves que no empiezan por "App" sustituyen colores del tema: deben existir en Fluent2,
        // o el cambio no tendría efecto.
        var fluent2 = File.ReadAllBytes(typeof(Avalonia.Themes.Fluent2.Fluent2Theme).Assembly.Location);
        bool InFluent2(string key) =>
            fluent2.AsSpan().IndexOf(Encoding.UTF8.GetBytes(key)) >= 0
            || fluent2.AsSpan().IndexOf(Encoding.Unicode.GetBytes(key)) >= 0;

        var overridden = ThemeKeys()["Dark"].Where(k => !k.StartsWith("App", StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(overridden);
        foreach (var key in overridden)
            Assert.True(InFluent2(key), $"Theme.axaml overrides {key}, which Fluent2 does not use");
    }
}
