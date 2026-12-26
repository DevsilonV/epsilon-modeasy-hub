using ModEasyHub.Core.Games;
using ModEasyHub.Core.Inspection;
using ModEasyHub.Core.Tests.TestDoubles;
using static ModEasyHub.Core.Tests.TestDoubles.TestAssembly;

namespace ModEasyHub.Agent.Tests;

public sealed class GameToolsTests : IDisposable
{
    private const string Log =
        "[Message:   BepInEx] BepInEx 5.4.23.5 - REPO (12/12/2026 7:58:09 PM)\n" +
        "[Info   :   BepInEx] Running under Unity v6000.3.28.4218392\n" +
        "[Error  : Unity Log] It broke\n" +
        "  at A.B ()\n" +
        "[Error  : Unity Log] It broke\n";

    private readonly TempDir _dir = new();
    private readonly Game _game;

    public GameToolsTests() => _game = Game.FromExePath(_dir.File("REPO.exe"));

    public void Dispose() => _dir.Dispose();

    private ToolSet ForGame(string log = Log)
    {
        Directory.CreateDirectory(_dir.File("BepInEx"));
        File.WriteAllText(_dir.File("BepInEx/LogOutput.log"), log);
        return GameTools.ForGame(_game, BepInExLog.TryRead(_dir.Path)!);
    }

    private static TestAssembly Mod() => new TestAssembly("Mod").AddPlugin(
        "a.mod", "A Mod", "1.2.0", Requires("lib.hard", "2.1.0"), Uses("lib.soft"), IncompatibleWith("bad.mod"));

    private void InstallMod(TestAssembly mod) => mod.Save(_dir.File("BepInEx/plugins/Mod.dll"));

    private static Task<string> Call(ToolSet tools, string name, params (string, object?)[] arguments) =>
        tools.InvokeAsync(name, arguments.ToDictionary(a => a.Item1, a => a.Item2), CancellationToken.None);

    [Fact]
    public void ForGame_HasTheSixTools_AndForPackageNoLogOnes()
    {
        string[] shared = ["list_mods", "read_dependencies", "check_patches", "game_info"];

        Assert.Equal([.. shared, "log_summary", "read_log_lines"], ForGame().Tools.Select(t => t.Name));
        Assert.Equal(shared, GameTools.ForPackage(_game, "x.zip").Tools.Select(t => t.Name));
    }

    [Fact]
    public async Task ListMods_ShowsModsAndUnreadableFiles()
    {
        InstallMod(Mod());
        File.WriteAllText(_dir.File("BepInEx/plugins/Broken.dll"), "MZ no");

        var text = await Call(ForGame(), "list_mods");

        Assert.Contains("id: a.mod | name: A Mod | version: 1.2.0 | file: Mod.dll", text);
        Assert.Contains("Could not be read: Broken.dll", text);
    }

    [Fact]
    public async Task ListMods_NoMods_SaysSo() => Assert.Contains("No mods", await Call(ForGame(), "list_mods"));

    [Fact]
    public async Task ListMods_ForPackage_ReadsTheZipAndNotTheGame()
    {
        InstallMod(new TestAssembly("Old").AddPlugin("old.mod", "Old", "1.0.0"));
        var zip = new ZipBuilder().Add("BepInEx/plugins/Mod.dll", Mod().ToBytes()).Save(_dir.File("p.zip"));

        var text = await Call(GameTools.ForPackage(_game, zip), "list_mods");

        Assert.Contains("a.mod", text);
        Assert.DoesNotContain("old.mod", text);
    }

    /// <summary>A mod must not be able to write fake lines in a result.</summary>
    [Fact]
    public async Task ListMods_NameWithLineBreaks_StaysInOneLine()
    {
        InstallMod(new TestAssembly("Mod").AddPlugin("a.mod", "A\nid: fake", "1.0.0"));

        Assert.Contains("name: A id: fake |", await Call(ForGame(), "list_mods"));
    }

    [Fact]
    public async Task ReadDependencies_TellsRequiredOptionalAndIncompatible()
    {
        InstallMod(Mod());

        var text = await Call(ForGame(), "read_dependencies", ("mod", "a.mod"));

        Assert.Contains("requires lib.hard, version 2.1.0 or later", text);
        Assert.Contains("optional: lib.soft, any version", text);
        Assert.Contains("incompatible with bad.mod", text);
    }

    [Theory]
    [InlineData("read_dependencies")]
    [InlineData("check_patches")]
    public async Task UnknownMod_IsAnError(string tool)
    {
        InstallMod(Mod());

        await Assert.ThrowsAsync<ToolException>(() => Call(ForGame(), tool, ("mod", "../../etc")));
    }

    [Fact]
    public async Task CheckPatches_NamesTheMissingMethod()
    {
        var game = new TestAssembly("Assembly-CSharp");
        var type = game.AddClass("SteamManager", "Start");
        game.Save(_dir.File("REPO_Data/Managed/Assembly-CSharp.dll"));
        InstallMod(Mod().AddPatch("P", [Patch(type, "Awake")]).AddPatch("Q", [Patch(type, "Start")]));

        var text = await Call(ForGame(), "check_patches", ("mod", "a.mod"));

        Assert.Contains("missing in the game: SteamManager.Awake", text);
        Assert.DoesNotContain("SteamManager.Start", text);
    }

    [Fact]
    public async Task CheckPatches_WithoutTheGameCode_SaysItCouldNotCheck()
    {
        var type = new TestAssembly("Assembly-CSharp").AddClass("SteamManager", "Start");
        InstallMod(Mod().AddPatch("P", [Patch(type, "Start")]));

        Assert.Contains("could not be checked: SteamManager.Start", await Call(ForGame(), "check_patches", ("mod", "a.mod")));
    }

    [Fact]
    public async Task GameInfo_HasNameAndVersions_ButNoPath()
    {
        var text = await Call(ForGame(), "game_info");

        Assert.Contains("REPO", text);
        Assert.Contains("6000.3.28.4218392", text);
        Assert.Contains("5.4.23.5", text);
        Assert.DoesNotContain(_dir.Path, text);
    }

    [Fact]
    public async Task GameInfo_ForPackageWithoutLog_SaysUnknown() =>
        Assert.Contains("Unity: unknown", await Call(GameTools.ForPackage(_game, "x.zip"), "game_info"));

    [Fact]
    public async Task LogSummary_GroupsIssuesWithTheirLines()
    {
        var text = await Call(ForGame(), "log_summary");

        Assert.Contains("Error from Unity Log, 2 times, lines 3, 5: It broke", text);
        Assert.Contains("at A.B ()", text);
    }

    [Fact]
    public async Task LogSummary_CleanLog_SaysSo() =>
        Assert.Contains("No errors or warnings", await Call(ForGame("[Info   :   BepInEx] Hi\n"), "log_summary"));

    [Fact]
    public async Task ReadLogLines_ReturnsNumberedLines() =>
        Assert.Equal("3: [Error  : Unity Log] It broke\n4:   at A.B ()", await Call(ForGame(), "read_log_lines", ("from", 3), ("to", 4)));

    [Fact]
    public async Task ReadLogLines_OutOfRange_SaysHowManyThereAre() =>
        Assert.Contains("5 lines", await Call(ForGame(), "read_log_lines", ("from", 50), ("to", 60)));

    [Fact]
    public async Task UnknownTool_IsAnError() =>
        await Assert.ThrowsAsync<ToolException>(() => Call(ForGame(), "delete_mod"));

    [Fact]
    public async Task InvalidArguments_AreAnError()
    {
        await Assert.ThrowsAsync<ToolException>(() => Call(ForGame(), "read_log_lines", ("from", "abc"), ("to", 4)));
        await Assert.ThrowsAsync<ToolException>(() => Call(ForGame(), "read_log_lines"));
    }

    /// <summary>The package is gone or broken: the agent is told, without the path.</summary>
    [Fact]
    public async Task ToolThatFails_IsAnErrorWithoutDetails()
    {
        var zip = _dir.File("gone.zip");

        var error = await Assert.ThrowsAsync<ToolException>(() => Call(GameTools.ForPackage(_game, zip), "list_mods"));

        Assert.DoesNotContain(zip, error.Message);
    }
}
