namespace ModEasyHub.Core.Inspection;

/// <param name="MinVersion">Lowest version that works, or null if any does.</param>
/// <param name="Required">False for an optional dependency: the mod also loads without it.</param>
public sealed record ModDependency(string Id, string? MinVersion, bool Required);

/// <summary>A method that a mod declares it changes with Harmony.</summary>
/// <param name="Assembly">Name of the assembly that should have the type, or empty if the mod does not say.</param>
/// <param name="Type">Full name of the type; a nested one is "Outer+Inner".</param>
/// <param name="Method">Name in the metadata: a property is "get_X" or "set_X"; a constructor, ".ctor".</param>
public sealed record PatchTarget(string Assembly, string Type, string Method);

/// <summary>What a mod says about itself in its .dll.</summary>
/// <param name="File">Path inside plugins/, with "/".</param>
/// <param name="PatchTargets">Of the whole .dll: if it has several mods, all of them have the same.</param>
/// <param name="UndeclaredPatches">Patch classes that choose their target in code: it cannot be known without running it.</param>
public sealed record InspectedMod(
    string Id,
    string Name,
    string Version,
    string File,
    IReadOnlyList<ModDependency> Dependencies,
    IReadOnlyList<string> Incompatibilities,
    IReadOnlyList<PatchTarget> PatchTargets,
    IReadOnlyList<string> UndeclaredPatches);

/// <param name="UnreadableFiles">The .dll files that could not be read (broken or no permission).</param>
public sealed record ModScan(IReadOnlyList<InspectedMod> Mods, IReadOnlyList<string> UnreadableFiles);
