using HarmonyLib;
using ModEasyHub.Core.Inspection;
using ModEasyHub.Core.Tests.TestDoubles;
using static ModEasyHub.Core.Tests.TestDoubles.TestAssembly;

namespace ModEasyHub.Core.Tests.Inspection;

public sealed class ModScannerTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private InspectedMod ScanOne(TestAssembly mod)
    {
        mod.Save(_dir.File("Mod.dll"));
        var scan = ModScanner.ScanFolder(_dir.Path);
        Assert.Empty(scan.UnreadableFiles);
        return Assert.Single(scan.Mods);
    }

    private static TestAssembly Mod() => new TestAssembly("Mod").AddPlugin("a.mod", "A Mod", "1.2.0");

    // --- Plugins ---

    [Fact]
    public void ScanFolder_ReadsIdNameVersionAndRelativeFile()
    {
        Mod().Save(_dir.File("Sub/Mod.dll"));

        var mod = Assert.Single(ModScanner.ScanFolder(_dir.Path).Mods);

        Assert.Equal(("a.mod", "A Mod", "1.2.0", "Sub/Mod.dll"), (mod.Id, mod.Name, mod.Version, mod.File));
        Assert.Empty(mod.Dependencies);
        Assert.Empty(mod.Incompatibilities);
        Assert.Empty(mod.PatchTargets);
    }

    [Fact]
    public void ScanFolder_TellsRequiredFromOptionalDependencies()
    {
        var mod = ScanOne(new TestAssembly("Mod").AddPlugin("a.mod", "A", "1.0.0",
            Requires("lib.hard"), Requires("lib.version", "2.1.0"), Uses("lib.soft"), IncompatibleWith("bad.mod")));

        Assert.Equal(
            [
                new ModDependency("lib.hard", null, Required: true),
                new ModDependency("lib.soft", null, Required: false),
                new ModDependency("lib.version", "2.1.0", Required: true)
            ],
            mod.Dependencies.OrderBy(d => d.Id, StringComparer.Ordinal));
        Assert.Equal(["bad.mod"], mod.Incompatibilities);
    }

    [Fact]
    public void ScanFolder_SeveralPluginsInOneDll_ReturnsAll()
    {
        Mod().AddPlugin("b.mod", "B Mod", "3.0.0").Save(_dir.File("Mod.dll"));

        var ids = ModScanner.ScanFolder(_dir.Path).Mods.Select(m => m.Id).Order();

        Assert.Equal(["a.mod", "b.mod"], ids);
    }

    [Fact]
    public void ScanFolder_DllWithoutPlugin_IsIgnored()
    {
        new TestAssembly("Library").Save(_dir.File("Library.dll"));

        var scan = ModScanner.ScanFolder(_dir.Path);

        Assert.Empty(scan.Mods);
        Assert.Empty(scan.UnreadableFiles);
    }

    [Fact]
    public void ScanFolder_BrokenDlls_AreReportedAndTheRestIsRead()
    {
        Mod().Save(_dir.File("Good.dll"));
        File.WriteAllText(_dir.File("Text.dll"), "not a dll");
        File.WriteAllBytes(_dir.File("Empty.dll"), []);
        var bytes = Mod().ToBytes();
        File.WriteAllBytes(_dir.File("Cut.dll"), bytes[..(bytes.Length / 2)]);

        var scan = ModScanner.ScanFolder(_dir.Path);

        Assert.Equal("Good.dll", Assert.Single(scan.Mods).File);
        Assert.Equal(["Cut.dll", "Empty.dll", "Text.dll"], scan.UnreadableFiles);
    }

    [Fact]
    public void ScanFolder_MissingFolder_IsEmpty()
    {
        var scan = ModScanner.ScanFolder(_dir.File("nope"));

        Assert.Empty(scan.Mods);
        Assert.Empty(scan.UnreadableFiles);
    }

    [Fact]
    public void ScanFolder_DoesNotKeepFilesOpen()
    {
        Mod().Save(_dir.File("Mod.dll"));

        ModScanner.ScanFolder(_dir.Path);

        using var exclusive = new FileStream(_dir.File("Mod.dll"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
    }

    // --- Zip ---

    [Fact]
    public void ScanZip_GivesTheSameAsTheFolder()
    {
        var mod = Mod().ToBytes();
        Directory.CreateDirectory(_dir.File("plugins/Sub"));
        File.WriteAllBytes(_dir.File("plugins/Sub/Mod.dll"), mod);
        File.WriteAllText(_dir.File("plugins/Bad.dll"), "x");
        var zip = new ZipBuilder()
            .Add("BepInEx/plugins/Sub/Mod.dll", mod)
            .Add("BepInEx/plugins/Bad.dll", "x")
            .Save(_dir.File("package.zip"));

        var fromZip = ModScanner.ScanZip(zip);
        var fromFolder = ModScanner.ScanFolder(_dir.File("plugins"));

        Assert.Equivalent(fromFolder, fromZip, strict: true);
        Assert.Equal("Sub/Mod.dll", Assert.Single(fromZip.Mods).File);
    }

    [Fact]
    public void ScanZip_OnlyLooksInPlugins_AndAcceptsBackslashes()
    {
        var zip = new ZipBuilder()
            .Add("BepInEx/core/Core.dll", Mod().ToBytes())
            .Add(@"BepInEx\plugins\Mod.dll", Mod().ToBytes())
            .Save(_dir.File("package.zip"));

        Assert.Equal("Mod.dll", Assert.Single(ModScanner.ScanZip(zip).Mods).File);
    }

    // --- Harmony patches ---

    [Fact]
    public void Patches_TypeAndMethodInOneAttribute()
    {
        var target = new TestAssembly("Assembly-CSharp").AddClass("SteamManager", "Awake");

        var mod = ScanOne(Mod().AddPatch("P", [Patch(target, "Awake")]));

        Assert.Equal([new PatchTarget("Assembly-CSharp", "SteamManager", "Awake")], mod.PatchTargets);
        Assert.Empty(mod.UndeclaredPatches);
    }

    [Fact]
    public void Patches_TypeOnClassAndMethodOnMethod()
    {
        var target = new TestAssembly("Assembly-CSharp").AddClass("Game.SteamManager", "Awake");

        var mod = ScanOne(Mod().AddPatch("P", [Patch(target)], Patch("Awake")));

        Assert.Equal([new PatchTarget("Assembly-CSharp", "Game.SteamManager", "Awake")], mod.PatchTargets);
        Assert.Empty(mod.UndeclaredPatches);
    }

    [Theory]
    [InlineData(MethodType.Normal, "Health")]
    [InlineData(MethodType.Getter, "get_Health")]
    [InlineData(MethodType.Setter, "set_Health")]
    [InlineData(MethodType.Enumerator, "Health")]
    public void Patches_MethodTypeGivesTheRealMethodName(MethodType type, string expected)
    {
        var target = new TestAssembly("Assembly-CSharp").AddClass("Player", "Health");

        var mod = ScanOne(Mod().AddPatch("P", [Patch(target)], Patch("Health", type)));

        Assert.Equal(expected, Assert.Single(mod.PatchTargets).Method);
    }

    [Fact]
    public void Patches_Constructor_NeedsNoName()
    {
        var target = new TestAssembly("Assembly-CSharp").AddClass("Player");

        var mod = ScanOne(Mod().AddPatch("P", [Patch(target, MethodType.Constructor)]));

        Assert.Equal(".ctor", Assert.Single(mod.PatchTargets).Method);
    }

    [Fact]
    public void Patches_TargetChosenInCode_IsUndeclared()
    {
        var mod = ScanOne(Mod().AddPatch("DynamicPatch", [Patch()]));

        Assert.Empty(mod.PatchTargets);
        Assert.Equal(["DynamicPatch"], mod.UndeclaredPatches);
    }

    // --- Last change ---

    private static readonly DateTime Old = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Local);
    private static readonly DateTime Recent = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Local);

    [Fact]
    public void LastChange_NoFolder_ReturnsNull() => Assert.Null(ModScanner.LastChange(_dir.File("none")));

    [Fact]
    public void LastChange_DllReplaced_IsTheDateOfTheDll()
    {
        Mod().Save(_dir.File("plugins/Sub/Mod.dll"));
        File.SetLastWriteTime(_dir.File("plugins/Sub/Mod.dll"), Recent);
        Directory.SetLastWriteTime(_dir.File("plugins/Sub"), Old);
        Directory.SetLastWriteTime(_dir.File("plugins"), Old);

        Assert.Equal(Recent, ModScanner.LastChange(_dir.File("plugins")));
    }

    /// <summary>A .dll from a zip keeps its old date, and a removed one leaves nothing: only the folder changes.</summary>
    [Fact]
    public void LastChange_ModAddedOrRemoved_IsTheDateOfTheFolder()
    {
        Mod().Save(_dir.File("plugins/Sub/Mod.dll"));
        File.SetLastWriteTime(_dir.File("plugins/Sub/Mod.dll"), Old);
        Directory.SetLastWriteTime(_dir.File("plugins/Sub"), Recent);
        Directory.SetLastWriteTime(_dir.File("plugins"), Old);

        Assert.Equal(Recent, ModScanner.LastChange(_dir.File("plugins")));
    }
}
