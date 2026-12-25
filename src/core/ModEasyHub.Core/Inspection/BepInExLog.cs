using System.Text;
using System.Text.RegularExpressions;

namespace ModEasyHub.Core.Inspection;

/// <summary>BepInEx's log levels, most serious first.</summary>
public enum LogLevel { Fatal, Error, Warning, Message, Info, Debug }

public sealed record LogLine(int Number, string Text);

/// <summary>An error or warning of the log; the ones with the same text are a single issue.</summary>
/// <param name="Source">Who wrote it: a mod, "Unity Log", "BepInEx"…</param>
/// <param name="Details">The lines after the first one (usually the stack trace), from the first time it happened.</param>
/// <param name="Count">Times it appears.</param>
/// <param name="Lines">Number of the line of the first times (<see cref="BepInExLog.MaxLinesPerIssue"/> at most).</param>
public sealed record LogIssue(
    LogLevel Level, string Source, string Message, IReadOnlyList<string> Details, int Count, IReadOnlyList<int> Lines);

/// <param name="BepInExVersion">Null if the log does not say.</param>
/// <param name="UnityVersion">Null if the log does not say.</param>
/// <param name="Issues">Errors first, then warnings; each group in order of appearance.</param>
/// <param name="OmittedIssues">Issues left out because there were more than <see cref="BepInExLog.MaxIssues"/>.</param>
public sealed record LogSummary(
    string? BepInExVersion, string? UnityVersion, IReadOnlyList<LogIssue> Issues, int OmittedIssues);

/// <summary>
/// A game's BepInEx/LogOutput.log, as it was when it was read: BepInEx writes it again from scratch every time
/// the game starts.
/// </summary>
public sealed partial class BepInExLog
{
    public const int MaxIssues = 100;
    public const int MaxLinesPerIssue = 5;
    public const int MaxDetailsPerIssue = 15;
    public const int MaxLinesPerRequest = 200;
    public const int MaxLineLength = 1000;

    /// <summary>A mod that fails on every frame can write hundreds of MB. The cause is usually at the beginning.</summary>
    private const long MaxBytes = 20 * 1024 * 1024;

    private readonly IReadOnlyList<string> _lines;

    private BepInExLog(IReadOnlyList<string> lines, DateTime writtenAt, bool isTruncated)
    {
        _lines = lines;
        WrittenAt = writtenAt;
        IsTruncated = isTruncated;
    }

    /// <summary>
    /// When the game last wrote to it (local time). The date in the log's first line is another thing: the one of
    /// the game's .exe.
    /// </summary>
    public DateTime WrittenAt { get; }

    /// <summary>The log was too big and only its beginning was read.</summary>
    public bool IsTruncated { get; }

    public int LineCount => _lines.Count;

    /// <summary>Reads the log, also while the game is running. Null if there is none: the game has not run with BepInEx.</summary>
    /// <exception cref="IOException">There is a log but it cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">There is a log but there is no permission to read it.</exception>
    public static BepInExLog? TryRead(string gameFolder) => TryRead(gameFolder, MaxBytes);

    /// <summary>Same as <see cref="TryRead(string)"/> with a custom limit, so tests need not write a huge log.</summary>
    internal static BepInExLog? TryRead(string gameFolder, long maxBytes)
    {
        var path = Path.Combine(gameFolder, "BepInEx", "LogOutput.log");
        try
        {
            // ReadWrite: the game may have it open for writing.
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var writtenAt = File.GetLastWriteTime(path);
            var isTruncated = file.Length > maxBytes;
            var bytes = new byte[Math.Min(file.Length, maxBytes)];
            var read = file.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);

            var lines = new List<string>();
            using var reader = new StreamReader(new MemoryStream(bytes, 0, read), Encoding.UTF8);
            while (reader.ReadLine() is { } line)
                lines.Add(line.Length > MaxLineLength ? line[..MaxLineLength] + "…" : line);
            // The cut can fall in the middle of a line.
            if (isTruncated && lines.Count > 1)
                lines.RemoveAt(lines.Count - 1);
            return new BepInExLog(lines, writtenAt, isTruncated);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// The literal lines from <paramref name="from"/> to <paramref name="to"/>, both included and starting at 1.
    /// Out of range, the ones there are; <see cref="MaxLinesPerRequest"/> at most.
    /// </summary>
    public IReadOnlyList<LogLine> Lines(int from, int to)
    {
        from = Math.Max(from, 1);
        to = Math.Min(to, _lines.Count);
        if (from > to)
            return [];
        return Enumerable.Range(from, Math.Min(to - from + 1, MaxLinesPerRequest))
            .Select(number => new LogLine(number, _lines[number - 1]))
            .ToList();
    }

    public LogSummary Summary()
    {
        string? bepInEx = null;
        string? unity = null;
        var issues = new Dictionary<(LogLevel, string, string), IssueBuilder>();
        for (var i = 0; i < _lines.Count; i++)
        {
            if (EntryStart().Match(_lines[i]) is not { Success: true } entry)
                continue;

            var level = Enum.Parse<LogLevel>(entry.Groups["level"].ValueSpan);
            var source = entry.Groups["source"].Value;
            var message = entry.Groups["message"].Value;
            if (source == "BepInEx")
            {
                bepInEx ??= Version(BepInExVersion(), message);
                unity ??= Version(UnityVersion(), message);
            }
            if (level > LogLevel.Warning)
                continue;

            if (!issues.TryGetValue((level, source, message), out var issue))
                issues.Add((level, source, message), issue = new IssueBuilder(level, source, message, ReadDetails(i + 1)));
            issue.Count++;
            if (issue.Lines.Count < MaxLinesPerIssue)
                issue.Lines.Add(i + 1);
        }

        var shown = issues.Values
            .OrderBy(i => i.Level == LogLevel.Warning)
            .ThenBy(i => i.Lines[0])
            .Take(MaxIssues)
            .Select(i => new LogIssue(i.Level, i.Source, i.Message, i.Details, i.Count, i.Lines))
            .ToList();
        return new LogSummary(bepInEx, unity, shown, issues.Count - shown.Count);
    }

    private sealed record IssueBuilder(LogLevel Level, string Source, string Message, IReadOnlyList<string> Details)
    {
        public int Count { get; set; }
        public List<int> Lines { get; } = [];
    }

    /// <summary>The lines that belong to an entry: those until the next one, without the blank ones.</summary>
    private List<string> ReadDetails(int index) => _lines
        .Skip(index)
        .TakeWhile(line => !EntryStart().IsMatch(line))
        .Where(line => !string.IsNullOrWhiteSpace(line))
        .Take(MaxDetailsPerIssue)
        .ToList();

    private static string? Version(Regex regex, string message) =>
        regex.Match(message) is { Success: true } match ? match.Groups[1].Value : null;

    /// <summary>"[Error  : Unity Log] message".</summary>
    [GeneratedRegex(@"^\[(?<level>Fatal|Error|Warning|Message|Info|Debug)\s*:\s*(?<source>[^\]]*)\] ?(?<message>.*)$")]
    private static partial Regex EntryStart();

    [GeneratedRegex(@"^BepInEx (\d[\w.\-+]*) - ")]
    private static partial Regex BepInExVersion();

    [GeneratedRegex(@"^Running under Unity v(\S+)")]
    private static partial Regex UnityVersion();
}
