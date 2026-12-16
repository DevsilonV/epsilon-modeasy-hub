using System.Text.RegularExpressions;
using ModEasyHub.Gui.Resources;

namespace ModEasyHub.Gui.Tests;

/// <summary>
/// El ejecutable se llama ModEasyHub (ModEasyHub.exe en Windows). Las URIs avares:// llevan el nombre del
/// ensamblado y Avalonia no avisa al compilar si no coincide: la app fallaría al abrir. Estos tests lo impiden.
/// </summary>
public sealed partial class AssemblyNameTests
{
    private static readonly string AssemblyName = typeof(App).Assembly.GetName().Name!;

    private static string GuiSourceDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "epsilon-modeasy-hub.sln")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "src", "gui", "ModEasyHub.Gui");
    }

    [GeneratedRegex(@"avares://([^/""]+)/")]
    private static partial Regex AvaresAssembly();

    [Fact]
    public void Executable_IsNamedModEasyHub() => Assert.Equal("ModEasyHub", AssemblyName);

    [Fact]
    public void AvaresUris_UseTheAssemblyName()
    {
        var uses = Directory.EnumerateFiles(GuiSourceDir(), "*.axaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .SelectMany(f => AvaresAssembly().Matches(File.ReadAllText(f)).Select(m => (File: Path.GetFileName(f), Name: m.Groups[1].Value)))
            .ToList();

        Assert.NotEmpty(uses);
        Assert.All(uses, u => Assert.True(u.Name == AssemblyName, $"{u.File}: avares://{u.Name}/"));
    }

    [Fact]
    public void Strings_StillLoadAfterRename() => Assert.Equal("My games", Strings.MyGamesTitle);
}
