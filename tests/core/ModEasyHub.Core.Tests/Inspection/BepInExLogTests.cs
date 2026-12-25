using System.Text;
using ModEasyHub.Core.Inspection;
using ModEasyHub.Core.Tests.TestDoubles;

namespace ModEasyHub.Core.Tests.Inspection;

public sealed class BepInExLogTests : IDisposable
{
    private const string Header =
        "[Message:   BepInEx] BepInEx 5.4.23.5 - REPO (12/12/2026 7:58:09 PM)\r\n" +
        "[Info   :   BepInEx] Running under Unity v6000.3.28.4218392\r\n";

    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private string LogPath => _dir.File("BepInEx/LogOutput.log");

    private BepInExLog Read(string text)
    {
        Directory.CreateDirectory(_dir.File("BepInEx"));
        File.WriteAllText(LogPath, text);
        var log = BepInExLog.TryRead(_dir.Path);
        Assert.NotNull(log);
        return log;
    }

    [Fact]
    public void TryRead_NoLog_ReturnsNull()
    {
        Assert.Null(BepInExLog.TryRead(_dir.Path));
        Assert.Null(BepInExLog.TryRead(_dir.File("no-game")));
    }

    [Fact]
    public void TryRead_WrittenAtIsTheDateOfTheFile_NotTheOneInTheHeader()
    {
        Read(Header);
        var date = new DateTime(2026, 12, 15, 9, 50, 0, DateTimeKind.Local);
        File.SetLastWriteTime(LogPath, date);

        Assert.Equal(date, BepInExLog.TryRead(_dir.Path)!.WrittenAt);
    }

    /// <summary>BepInEx keeps the log open for writing while the game runs, letting others only read.</summary>
    [Fact]
    public void TryRead_GameIsRunning_ReadsItAnyway()
    {
        Directory.CreateDirectory(_dir.File("BepInEx"));
        using var game = new FileStream(LogPath, FileMode.Create, FileAccess.Write, FileShare.Read);
        game.Write(Encoding.UTF8.GetBytes(Header));
        game.Flush();

        var log = BepInExLog.TryRead(_dir.Path);

        Assert.Equal(2, log!.LineCount);
    }

    // --- Summary ---

    [Fact]
    public void Summary_CleanLog_HasVersionsAndNoIssues()
    {
        var summary = Read(Header + "[Info   :   BepInEx] Loading [A Mod 1.0.0]\r\n").Summary();

        Assert.Equal("5.4.23.5", summary.BepInExVersion);
        Assert.Equal("6000.3.28.4218392", summary.UnityVersion);
        Assert.Empty(summary.Issues);
        Assert.Equal(0, summary.OmittedIssues);
    }

    [Fact]
    public void Summary_EmptyLog_HasNothing()
    {
        var log = Read("");

        Assert.Equal(new LogSummary(null, null, [], 0), log.Summary() with { Issues = [] });
        Assert.Empty(log.Summary().Issues);
        Assert.Equal(0, log.LineCount);
        Assert.Empty(log.Lines(1, 10));
    }

    [Fact]
    public void Summary_RepeatedErrors_AreOneIssueWithItsLines()
    {
        var issue = Assert.Single(Read(
            "[Error  : Unity Log] Failed to load X\r\n" +
            "[Info   :   REPOLib] Adding enemies.\r\n" +
            "[Error  : Unity Log] Failed to load X\r\n").Summary().Issues);

        Assert.Equal((LogLevel.Error, "Unity Log", "Failed to load X", 2), (issue.Level, issue.Source, issue.Message, issue.Count));
        Assert.Equal([1, 3], issue.Lines);
    }

    [Fact]
    public void Summary_SameTextFromOtherSourceOrLevel_IsAnotherIssue()
    {
        var issues = Read(
            "[Error  : Mod A] Oops\n" +
            "[Error  : Mod B] Oops\n" +
            "[Warning: Mod A] Oops\n").Summary().Issues;

        Assert.Equal(3, issues.Count);
    }

    [Fact]
    public void Summary_ErrorOfSeveralLines_KeepsThemAsDetails()
    {
        var issue = Assert.Single(Read(
            "[Error  : Unity Log] ArgumentException: Undefined target method\r\n" +
            "Stack trace:\n" +
            "REPOLib.Plugin.Awake () (at ./Plugin.cs:35)\n" +
            "\r\n" +
            "[Info   :   BepInEx] Loading [Other 1.0.0]\r\n").Summary().Issues);

        Assert.Equal("ArgumentException: Undefined target method", issue.Message);
        Assert.Equal(["Stack trace:", "REPOLib.Plugin.Awake () (at ./Plugin.cs:35)"], issue.Details);
    }

    [Fact]
    public void Summary_ErrorsGoBeforeWarnings_EachInOrder()
    {
        var issues = Read(
            "[Warning:  HarmonyX] W1\n[Error  : A] E1\n[Warning: A] W2\n[Fatal  : A] F1\n").Summary().Issues;

        Assert.Equal(["E1", "F1", "W1", "W2"], issues.Select(i => i.Message));
    }

    [Fact]
    public void Summary_MessageWithBrackets_SplitsSourceWell()
    {
        var issue = Assert.Single(Read("[Error  : Unity Log] [MyMod] list[0]: [x] failed\n").Summary().Issues);

        Assert.Equal(("Unity Log", "[MyMod] list[0]: [x] failed"), (issue.Source, issue.Message));
    }

    [Fact]
    public void Summary_TooManyDifferentIssues_SaysHowManyItOmits()
    {
        var text = new StringBuilder();
        for (var i = 0; i < BepInExLog.MaxIssues + 5; i++)
            text.Append($"[Warning: A] number {i}\n");
        text.Append("[Error  : A] the important one\n");

        var summary = Read(text.ToString()).Summary();

        Assert.Equal(BepInExLog.MaxIssues, summary.Issues.Count);
        Assert.Equal("the important one", summary.Issues[0].Message);
        Assert.Equal(6, summary.OmittedIssues);
    }

    [Fact]
    public void Summary_ErrorRepeatedThousandsOfTimes_ListsOnlyTheFirstLines()
    {
        var text = string.Concat(Enumerable.Repeat("[Error  : A] NullReferenceException\n", 5000));

        var issue = Assert.Single(Read(text).Summary().Issues);

        Assert.Equal(5000, issue.Count);
        Assert.Equal(Enumerable.Range(1, BepInExLog.MaxLinesPerIssue), issue.Lines);
    }

    // --- Lines ---

    [Fact]
    public void Lines_ReturnsTheLiteralTextWithItsNumber()
    {
        var log = Read("one\r\ntwo\nthree\r\n");

        Assert.Equal([new LogLine(2, "two"), new LogLine(3, "three")], log.Lines(2, 3));
    }

    [Theory]
    [InlineData(-5, 2, new[] { 1, 2 })]
    [InlineData(2, 99, new[] { 2, 3 })]
    [InlineData(50, 60, new int[0])]
    [InlineData(3, 1, new int[0])]
    [InlineData(int.MinValue, int.MaxValue, new[] { 1, 2, 3 })]
    public void Lines_OutOfRange_GivesWhatThereIs(int from, int to, int[] expected)
    {
        Assert.Equal(expected, Read("one\ntwo\nthree\n").Lines(from, to).Select(l => l.Number));
    }

    [Fact]
    public void Lines_AtMost200()
    {
        var lines = Read(string.Concat(Enumerable.Repeat("x\n", 500))).Lines(101, 500);

        Assert.Equal((200, 101, 300), (lines.Count, lines[0].Number, lines[^1].Number));
    }

    // --- Size ---

    [Fact]
    public void TryRead_VeryLongLine_IsCut()
    {
        var line = Assert.Single(Read(new string('x', 100_000)).Lines(1, 1));

        Assert.Equal(BepInExLog.MaxLineLength + 1, line.Text.Length);
        Assert.EndsWith("…", line.Text);
    }

    [Fact]
    public void TryRead_HugeLog_KeepsTheBeginningAndSaysSo()
    {
        Directory.CreateDirectory(_dir.File("BepInEx"));
        File.WriteAllText(LogPath, "first\nsecond\nthird\n");

        var log = BepInExLog.TryRead(_dir.Path, maxBytes: 8)!;

        Assert.True(log.IsTruncated);
        Assert.Equal([new LogLine(1, "first")], log.Lines(1, 10));
        Assert.False(BepInExLog.TryRead(_dir.Path)!.IsTruncated);
    }
}
