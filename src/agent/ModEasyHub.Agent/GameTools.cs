using System.ComponentModel;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Inspection;

namespace ModEasyHub.Agent;

/// <summary>
/// The tools of the agents, all of them read-only. The model chooses mods by id and never gives a path, so it
/// cannot ask for other files.
/// </summary>
public static class GameTools
{
    /// <summary>For the Doctor: the installed mods and the log.</summary>
    public static ToolSet ForGame(Game game, BepInExLog log)
    {
        var mods = new ModTools(game, () => ModScanner.ScanFolder(Path.Combine(game.FolderPath, "BepInEx", "plugins")), () => log);
        return new ToolSet([.. mods.All, .. new LogTools(log).All]);
    }

    /// <summary>For the Reviewer: the mods of a package that <c>PackageValidator</c> already accepted.</summary>
    public static ToolSet ForPackage(Game game, string zipPath) =>
        new(new ModTools(game, () => ModScanner.ScanZip(zipPath), () => TryReadLog(game)).All);

    private static BepInExLog? TryReadLog(Game game)
    {
        try
        {
            return BepInExLog.TryRead(game.FolderPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null; // It is only for the versions, which are optional.
        }
    }

    private sealed class ModTools(Game game, Func<ModScan> scan, Func<BepInExLog?> log)
    {
        private readonly Lazy<ModScan> _scan = new(scan);

        public IEnumerable<AIFunction> All =>
        [
            AIFunctionFactory.Create(ListMods, "list_mods"),
            AIFunctionFactory.Create(ReadDependencies, "read_dependencies"),
            AIFunctionFactory.Create(CheckPatches, "check_patches"),
            AIFunctionFactory.Create(GameInfo, "game_info")
        ];

        [Description("Lists the mods (id, name, version and file) and the files that could not be read.")]
        private string ListMods()
        {
            var lines = _scan.Value.Mods
                .Select(m => $"id: {m.Id} | name: {m.Name} | version: {m.Version} | file: {m.File}")
                .Concat(_scan.Value.UnreadableFiles.Select(f => $"Could not be read: {f}"))
                .ToList();
            return lines.Count == 0 ? "No mods." : Join(lines);
        }

        [Description("What a mod needs: required and optional dependencies, with their lowest version, and incompatible mods.")]
        private string ReadDependencies([Description("Id of the mod, from list_mods.")] string mod) => ForEach(mod, m =>
        {
            var lines = m.Dependencies
                .Select(d => $"{(d.Required ? "requires" : "optional:")} {d.Id}, "
                    + (d.MinVersion is null ? "any version" : $"version {d.MinVersion} or later"))
                .Concat(m.Incompatibilities.Select(i => $"incompatible with {i}"))
                .ToList();
            return lines.Count == 0 ? ["no dependencies or incompatibilities"] : lines;
        });

        [Description("Methods of the game that a mod changes and this version of the game does not have. "
            + "It also says which ones could not be checked: that is not proof of a problem.")]
        private string CheckPatches([Description("Id of the mod, from list_mods.")] string mod) => ForEach(mod, m =>
        {
            var check = GameAssemblies.Check(game.FolderPath, m);
            var lines = check.Missing.Select(t => $"missing in the game: {t.Type}.{t.Method}")
                .Concat(check.Unverifiable.Select(u => $"could not be checked: {u}"))
                .ToList();
            return lines.Count == 0 ? ["no missing methods found"] : lines;
        });

        [Description("Name of the game and versions of Unity and BepInEx, if known.")]
        private string GameInfo()
        {
            var summary = log()?.Summary();
            return Join([
                $"Game: {game.Name}",
                $"Unity: {summary?.UnityVersion ?? "unknown"}",
                $"BepInEx: {summary?.BepInExVersion ?? "unknown"}"
            ]);
        }

        /// <summary>The same mod can be installed twice: answers for each file.</summary>
        private string ForEach(string id, Func<InspectedMod, IReadOnlyList<string>> describe)
        {
            var mods = _scan.Value.Mods.Where(m => m.Id == id).ToList();
            if (mods.Count == 0)
                throw new ToolException("there is no mod with that id. Use list_mods to see them.");
            return Join(mods.SelectMany(m => describe(m).Select(line => $"{m.Id} ({m.File}): {line}")));
        }
    }

    private sealed class LogTools(BepInExLog log)
    {
        public IEnumerable<AIFunction> All =>
        [
            AIFunctionFactory.Create(LogSummary, "log_summary"),
            AIFunctionFactory.Create(ReadLogLines, "read_log_lines")
        ];

        [Description("Summary of the log of the last time the game ran: date, versions, and errors and warnings with their line numbers.")]
        private string LogSummary()
        {
            var summary = log.Summary();
            var lines = new List<string>
            {
                $"Log written at {log.WrittenAt:yyyy-MM-dd HH:mm}, {log.LineCount} lines",
                $"Unity: {summary.UnityVersion ?? "unknown"}",
                $"BepInEx: {summary.BepInExVersion ?? "unknown"}"
            };
            if (log.IsTruncated)
                lines.Add("The log is too big: only its beginning was read.");
            if (summary.Issues.Count == 0)
                lines.Add("No errors or warnings.");
            foreach (var issue in summary.Issues)
            {
                var times = issue.Count == 1 ? "1 time, line" : $"{issue.Count} times, lines";
                var more = issue.Count > issue.Lines.Count ? "…" : "";
                lines.Add($"{issue.Level} from {issue.Source}, {times} {string.Join(", ", issue.Lines)}{more}: {issue.Message}");
                lines.AddRange(issue.Details.Select(d => "  " + d.TrimStart()));
            }
            if (summary.OmittedIssues > 0)
                lines.Add($"{summary.OmittedIssues} more issues are not shown.");
            return Join(lines);
        }

        [Description("Literal lines of the log, with their numbers. 200 at most.")]
        private string ReadLogLines(
            [Description("First line, starting at 1.")] int from, [Description("Last line, included.")] int to)
        {
            var lines = log.Lines(from, to);
            return lines.Count == 0
                ? $"No lines in that range: the log has {log.LineCount} lines."
                : Join(lines.Select(l => $"{l.Number}: {l.Text}"));
        }
    }

    /// <summary>One line per item: a line break in the name of a mod must not look like another line.</summary>
    private static string Join(IEnumerable<string> lines) =>
        string.Join('\n', lines.Select(l => Regex.Replace(l, @"[\p{Cc}\u2028\u2029]+", " ")));
}
