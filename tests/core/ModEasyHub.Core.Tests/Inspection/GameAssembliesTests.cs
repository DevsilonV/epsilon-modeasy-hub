using ModEasyHub.Core.Inspection;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Inspection;

public sealed class GameAssembliesTests : IDisposable
{
    private readonly TempDir _dir = new();

    public GameAssembliesTests()
    {
        var game = new TestAssembly("Assembly-CSharp");
        game.AddClass("SteamManager", "Start");
        game.AddSubclass("Child", game.AddClass("Parent", "Start"));
        game.AddClassWithGenericBase("PrefabRef", "get_Prefab");
        game.Save(_dir.File("REPO_Data/Managed/Assembly-CSharp.dll"));
    }

    public void Dispose() => _dir.Dispose();

    private static InspectedMod Mod(PatchTarget[] targets, params string[] undeclared) =>
        new("a.mod", "A", "1.0.0", "A.dll", [], [], targets, undeclared);

    [Fact]
    public void Check_MethodExists_NothingToReport()
    {
        var check = GameAssemblies.Check(_dir.Path, Mod([new("Assembly-CSharp", "SteamManager", "Start")]));

        Assert.Empty(check.Missing);
        Assert.Empty(check.Unverifiable);
    }

    [Theory]
    [InlineData("SteamManager", "Awake")]
    [InlineData("RemovedClass", "Start")]
    public void Check_MethodOrClassIsGone_IsMissing(string type, string method)
    {
        var target = new PatchTarget("Assembly-CSharp", type, method);

        var check = GameAssemblies.Check(_dir.Path, Mod([target]));

        Assert.Equal([target], check.Missing);
        Assert.Empty(check.Unverifiable);
    }

    /// <summary>Harmony may not find it there, but the game does have it: saying "missing" could be a false alarm.</summary>
    [Theory]
    [InlineData("Child", "Start", "Child.Start (inherited from Parent)")]
    [InlineData("PrefabRef", "get_Prefab", "PrefabRef.get_Prefab (inherited from PrefabRef`1)")]
    public void Check_MethodIsInABaseClass_IsUnverifiableNotMissing(string type, string method, string expected)
    {
        var check = GameAssemblies.Check(_dir.Path, Mod([new("Assembly-CSharp", type, method)]));

        Assert.Empty(check.Missing);
        Assert.Equal([expected], check.Unverifiable);
    }

    [Fact]
    public void Check_AssemblyNameIsAPath_IsUnverifiable()
    {
        var check = GameAssemblies.Check(_dir.Path, Mod([new("../Managed/Assembly-CSharp", "SteamManager", "Awake")]));

        Assert.Empty(check.Missing);
        Assert.Single(check.Unverifiable);
    }

    [Fact]
    public void Check_AssemblyIsNotFromTheGame_IsUnverifiable()
    {
        var check = GameAssemblies.Check(_dir.Path, Mod([new("REPOLib", "REPOLib.Plugin", "Awake")]));

        Assert.Empty(check.Missing);
        Assert.Equal(["REPOLib.Plugin.Awake"], check.Unverifiable);
    }

    [Fact]
    public void Check_PatchesWithTargetChosenInCode_AreUnverifiable()
    {
        var check = GameAssemblies.Check(_dir.Path, Mod([], "DynamicPatch"));

        Assert.Equal(["DynamicPatch"], check.Unverifiable);
    }

    [Fact]
    public void Check_NoManagedFolder_IsUnverifiableNotMissing()
    {
        using var other = new TempDir();

        var check = GameAssemblies.Check(other.Path, Mod([new("Assembly-CSharp", "SteamManager", "Awake")]));

        Assert.Empty(check.Missing);
        Assert.Equal(["SteamManager.Awake"], check.Unverifiable);
    }

    [Fact]
    public void Check_BrokenGameDll_IsUnverifiableNotMissing()
    {
        File.WriteAllText(_dir.File("REPO_Data/Managed/Assembly-CSharp.dll"), "x");

        var check = GameAssemblies.Check(_dir.Path, Mod([new("Assembly-CSharp", "SteamManager", "Awake")]));

        Assert.Empty(check.Missing);
        Assert.Single(check.Unverifiable);
    }
}
