using ModEasyHub.Agent.Tests.TestDoubles;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Inspection;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Agent.Tests;

public sealed class DoctorAgentTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    [Fact]
    public async Task Diagnose_InvestigatesTheGameAndItsLog()
    {
        Directory.CreateDirectory(_dir.File("BepInEx"));
        File.WriteAllText(_dir.File("BepInEx/LogOutput.log"), "[Error  : Unity Log] It broke\n");
        var model = new FakeModel(FakeModel.Calls("log_summary"), FakeModel.Reports(new
        {
            title = "Broken", severity = "Likely", reason = "R", suggestion = "Update it",
            evidence = new[] { new { resultId = "r1", quote = "It broke" } }
        }));

        var result = await new DoctorAgent(model).DiagnoseAsync(
            Game.FromExePath(_dir.File("REPO.exe")), BepInExLog.TryRead(_dir.Path)!, null, default);

        Assert.Equal("Update it", Assert.Single(result.Report!.Findings).Suggestion);
        Assert.Contains("REPO", model.Requests[0].Messages[0].Text);
        Assert.Contains(model.Requests[0].Options.Tools!, t => t.Name == "read_log_lines");
    }
}
