using ModEasyHub.Agent.Tests.TestDoubles;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Agent.Tests;

public sealed class ReviewerAgentTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    [Fact]
    public async Task Review_InvestigatesThePackage_NotTheInstalledModsOrTheLog()
    {
        var zip = _dir.File("package.zip");
        new ZipBuilder().Add("BepInEx/core/BepInEx.dll").Add("BepInEx/plugins/Broken.dll", "not a dll").Save(zip);
        Directory.CreateDirectory(_dir.File("BepInEx/plugins"));
        File.WriteAllText(_dir.File("BepInEx/plugins/Installed.dll"), "not a dll");
        var model = new FakeModel(FakeModel.Calls("list_mods"), FakeModel.Reports(new
        {
            title = "Broken file", severity = "Possible", reason = "R", evidence = new[] { new { resultId = "r1", quote = "Broken.dll" } }
        }));

        var result = await new ReviewerAgent(model).ReviewAsync(
            Game.FromExePath(_dir.File("REPO.exe")), zip, null, default);

        Assert.Equal("Broken file", Assert.Single(result.Report!.Findings).Title);
        Assert.Contains("REPO", model.Requests[0].Messages[0].Text);
        Assert.DoesNotContain("Installed.dll", model.ToolResults);
        Assert.DoesNotContain(model.Requests[0].Options.Tools!, t => t.Name.Contains("log"));
    }
}
