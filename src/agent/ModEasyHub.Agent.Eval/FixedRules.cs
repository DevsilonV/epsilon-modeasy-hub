using ModEasyHub.Core.Inspection;

namespace ModEasyHub.Agent.Eval;

/// <summary>
/// What a normal program can say with the same data as the agents. It is what they are compared with: if it does the
/// same, the AI is not needed.
/// </summary>
public static class FixedRules
{
    /// <param name="log">Null when reviewing a package.</param>
    public static IReadOnlyList<Finding> Check(string gameFolder, ModScan scan, LogSummary? log)
    {
        // Several files can have the same mod: the first one is enough here.
        var mods = scan.Mods.DistinctBy(m => m.Id).ToDictionary(m => m.Id);
        return
        [
            .. scan.UnreadableFiles.Select(file => Problem($"{file} cannot be read", "The file is broken.")),
            .. mods.Values.SelectMany(mod => Dependencies(mod, mods)),
            .. Circles(mods),
            .. from mod in mods.Values
               from other in mod.Incompatibilities
               where mods.ContainsKey(other)
               select Problem($"{mod.Id} is incompatible with {other}", "Both are in the list of mods."),
            .. from mod in mods.Values
               from target in GameAssemblies.Check(gameFolder, mod).Missing
               select Problem($"{mod.Id} is not made for this version of the game", $"The game does not have {target.Type}.{target.Method}."),
            .. mods.Values.SelectMany(mod => LogErrors(mod, log))
        ];
    }

    private static Finding Problem(string title, string reason) => new(title, Severity.Likely, reason, []);

    private static IEnumerable<Finding> Dependencies(InspectedMod mod, Dictionary<string, InspectedMod> mods)
    {
        foreach (var dependency in mod.Dependencies.Where(d => d.Required))
        {
            if (!mods.TryGetValue(dependency.Id, out var other))
                yield return Problem($"{mod.Id} needs {dependency.Id}", "It is not in the list of mods.");
            else if (TryParse(dependency.MinVersion, out var needed) && TryParse(other.Version, out var current) && current < needed)
                yield return Problem(
                    $"{mod.Id} needs a newer {dependency.Id}", $"It needs {dependency.MinVersion} and there is {other.Version}.");
        }
    }

    /// <summary>Two mods are in the same circle if each one ends up needing the other.</summary>
    private static IEnumerable<Finding> Circles(Dictionary<string, InspectedMod> mods)
    {
        var needs = mods.Keys.ToDictionary(id => id, id => AllNeededBy(id, mods));
        return needs.Keys
            .Where(id => needs[id].Contains(id))
            .Select(id => string.Join(", ", needs[id].Where(other => needs[other].Contains(id)).Order(StringComparer.Ordinal)))
            .Distinct()
            .Select(circle => Problem($"Circular dependency: {circle}", "None of them can be loaded before the others."));
    }

    private static HashSet<string> AllNeededBy(string id, Dictionary<string, InspectedMod> mods)
    {
        var found = new HashSet<string>();
        var pending = new Queue<string>([id]);
        while (pending.TryDequeue(out var current))
        {
            foreach (var dependency in mods[current].Dependencies.Where(d => d.Required && mods.ContainsKey(d.Id)))
            {
                if (found.Add(dependency.Id))
                    pending.Enqueue(dependency.Id);
            }
        }
        return found;
    }

    /// <summary>One finding, with the first error that names the mod.</summary>
    private static IEnumerable<Finding> LogErrors(InspectedMod mod, LogSummary? log) => (log?.Issues ?? [])
        .Where(i => i.Level <= LogLevel.Error)
        .Where(i => i.Details.Prepend(i.Message).Prepend(i.Source).Any(text =>
            text.Contains(mod.Id, StringComparison.OrdinalIgnoreCase) || text.Contains(mod.Name, StringComparison.OrdinalIgnoreCase)))
        .Take(1)
        .Select(i => Problem($"{mod.Id} fails", $"An error of the log names it: {i.Message}"));

    /// <summary>"1.0" and "1.0.0" are the same version; for <see cref="Version"/> they are not.</summary>
    private static bool TryParse(string? text, out Version version)
    {
        var isValid = Version.TryParse(text, out var parsed);
        version = isValid
            ? new Version(parsed!.Major, parsed.Minor, Math.Max(parsed.Build, 0), Math.Max(parsed.Revision, 0))
            : new Version();
        return isValid;
    }
}
