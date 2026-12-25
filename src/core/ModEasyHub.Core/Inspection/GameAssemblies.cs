using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace ModEasyHub.Core.Inspection;

/// <param name="Missing">Methods the mod changes that this version of the game does not have.</param>
/// <param name="Unverifiable">
/// Patches that could not be checked or are in doubt: "Type.Method", with a note if the method is only in a base
/// class, or the patch class if it chooses its target in code.
/// </param>
public sealed record PatchCheck(IReadOnlyList<PatchTarget> Missing, IReadOnlyList<string> Unverifiable);

/// <summary>Compares what a mod changes with the game's own code. Only reads metadata.</summary>
public static class GameAssemblies
{
    /// <summary>
    /// Checks the methods that <paramref name="mod"/> declares it changes against <c>&lt;game&gt;_Data/Managed/</c>.
    /// Only by name: a method whose parameters changed still counts as present. Never throws.
    /// </summary>
    public static PatchCheck Check(string gameFolder, InspectedMod mod)
    {
        var managed = FindManagedFolder(gameFolder);
        var missing = new List<PatchTarget>();
        var unverifiable = new List<string>();
        foreach (var assembly in mod.PatchTargets.GroupBy(t => t.Assembly))
        {
            var methods = managed is null ? null : ReadMethods(managed, assembly.Key);
            foreach (var target in assembly)
            {
                if (methods is null || methods.Forwarded.Contains(target.Type))
                    unverifiable.Add($"{target.Type}.{target.Method}");
                else if (methods.Declared.Contains((target.Type, target.Method)))
                    continue;
                else if (FindBaseWithMethod(methods, target) is { } parent)
                    unverifiable.Add($"{target.Type}.{target.Method} (inherited from {parent})");
                else
                    missing.Add(target);
            }
        }
        unverifiable.AddRange(mod.UndeclaredPatches);
        return new PatchCheck(missing, unverifiable);
    }

    private static string? FindManagedFolder(string gameFolder)
    {
        try
        {
            return Directory.EnumerateDirectories(gameFolder, "*_Data")
                .Select(data => Path.Combine(data, "Managed"))
                .FirstOrDefault(Directory.Exists);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// The closest base class, in the same assembly, that has the method. Harmony looks for it only in the type
    /// itself, so the patch may fail, but the game does have the method.
    /// </summary>
    private static string? FindBaseWithMethod(AssemblyMethods methods, PatchTarget target)
    {
        // Visited types: broken metadata could have a loop.
        var visited = new HashSet<string>();
        var type = target.Type;
        while (visited.Add(type) && methods.Bases.TryGetValue(type, out var parent))
        {
            if (methods.Declared.Contains((parent, target.Method)))
                return parent;
            type = parent;
        }
        return null;
    }

    /// <param name="Bases">Base class of each type, only if it is in the same assembly.</param>
    /// <param name="Forwarded">Types that the assembly only redirects to another one.</param>
    private sealed record AssemblyMethods(
        HashSet<(string Type, string Method)> Declared, Dictionary<string, string> Bases, HashSet<string> Forwarded);

    /// <summary>Null if the game does not have that assembly or it cannot be read.</summary>
    private static AssemblyMethods? ReadMethods(string managed, string assembly)
    {
        // The name comes from the mod: it must be a plain file name, never a path.
        if (assembly.Length == 0 || assembly.IndexOfAny(['/', '\\', ':']) >= 0)
            return null;

        try
        {
            using var stream = new FileStream(
                Path.Combine(managed, assembly + ".dll"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var pe = new PEReader(stream);
            var reader = pe.GetMetadataReader();
            var declared = new HashSet<(string, string)>();
            var bases = new Dictionary<string, string>();
            foreach (var handle in reader.TypeDefinitions)
            {
                var type = AttributeTypes.FullName(reader, handle);
                var definition = reader.GetTypeDefinition(handle);
                if (FindBase(reader, definition.BaseType) is { IsNil: false } parent)
                    bases[type] = AttributeTypes.FullName(reader, parent);
                foreach (var method in definition.GetMethods())
                    declared.Add((type, reader.GetString(reader.GetMethodDefinition(method).Name)));
            }
            var forwarded = reader.ExportedTypes
                .Select(reader.GetExportedType)
                .Select(t => reader.GetString(t.Namespace) is { Length: > 0 } ns
                    ? $"{ns}.{reader.GetString(t.Name)}"
                    : reader.GetString(t.Name))
                .ToHashSet();
            return new AssemblyMethods(declared, bases, forwarded);
        }
        catch (Exception e) when (AssemblyFile.IsReadError(e))
        {
            return null;
        }
    }

    /// <summary>The base class if it is defined in this assembly, also when it is generic (Base&lt;X&gt;). Nil otherwise.</summary>
    private static TypeDefinitionHandle FindBase(MetadataReader reader, EntityHandle handle)
    {
        if (handle.Kind == HandleKind.TypeSpecification)
        {
            var signature = reader.GetBlobReader(reader.GetTypeSpecification((TypeSpecificationHandle)handle).Signature);
            if (signature.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance)
                return default;
            signature.ReadCompressedInteger(); // Class or value type.
            handle = signature.ReadTypeHandle();
        }
        return handle.Kind == HandleKind.TypeDefinition ? (TypeDefinitionHandle)handle : default;
    }
}
