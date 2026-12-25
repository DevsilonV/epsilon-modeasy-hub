using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace ModEasyHub.Core.Inspection;

/// <summary>Reads the BepInEx and Harmony attributes of a .dll from its metadata, without loading it.</summary>
internal static class ModAssemblyReader
{
    private const string PluginAttribute = "BepInEx.BepInPlugin";
    private const string DependencyAttribute = "BepInEx.BepInDependency";
    private const string IncompatibilityAttribute = "BepInEx.BepInIncompatibility";
    private const string PatchAttribute = "HarmonyLib.HarmonyPatch";

    /// <summary>BepInDependency.DependencyFlags.SoftDependency.</summary>
    private const int SoftDependency = 2;

    /// <summary>The mods in the .dll: none if it is a library or not a .NET one.</summary>
    /// <exception cref="Exception">The .dll is broken: see <see cref="AssemblyFile.IsReadError"/>.</exception>
    public static IReadOnlyList<InspectedMod> Read(Stream dll, string file)
    {
        using var pe = new PEReader(dll);
        if (!pe.HasMetadata)
            return [];

        var reader = pe.GetMetadataReader();
        var mods = new List<InspectedMod>();
        var targets = new List<PatchTarget>();
        var undeclared = new List<string>();
        foreach (var handle in reader.TypeDefinitions)
        {
            var type = reader.GetTypeDefinition(handle);
            if (ReadPlugin(reader, type, file) is { } mod)
                mods.Add(mod);
            ReadPatches(reader, handle, targets, undeclared);
        }

        var distinctTargets = targets.Distinct().ToList();
        return mods.Select(m => m with { PatchTargets = distinctTargets, UndeclaredPatches = undeclared }).ToList();
    }

    private static InspectedMod? ReadPlugin(MetadataReader reader, TypeDefinition type, string file)
    {
        var attributes = type.GetCustomAttributes();
        if (Attributes(reader, attributes, PluginAttribute).FirstOrDefault() is not [var id, var name, var version])
            return null;

        return new InspectedMod(
            Text(id), Text(name), Text(version), file,
            Attributes(reader, attributes, DependencyAttribute).Select(ToDependency).ToList(),
            Attributes(reader, attributes, IncompatibilityAttribute).Select(a => Text(a[0])).ToList(),
            [], []);
    }

    /// <summary>(id, minimum version) or (id, flags).</summary>
    private static ModDependency ToDependency(CustomAttributeTypedArgument<string>[] args) => args[1].Value switch
    {
        string minVersion => new ModDependency(Text(args[0]), minVersion, Required: true),
        int flags => new ModDependency(Text(args[0]), null, Required: (flags & SoftDependency) == 0),
        _ => new ModDependency(Text(args[0]), null, Required: true)
    };

    /// <summary>
    /// Harmony joins the attributes of the class with those of each of its methods: usually the class says the
    /// type and the method, the name.
    /// </summary>
    private static void ReadPatches(
        MetadataReader reader, TypeDefinitionHandle handle, List<PatchTarget> targets, List<string> undeclared)
    {
        var type = reader.GetTypeDefinition(handle);
        var onClass = Attributes(reader, type.GetCustomAttributes(), PatchAttribute).ToList();
        var onMethods = type.GetMethods()
            .Select(m => Attributes(reader, reader.GetMethodDefinition(m).GetCustomAttributes(), PatchAttribute).ToList())
            .Where(attributes => attributes.Count > 0)
            .ToList();
        if (onClass.Count == 0 && onMethods.Count == 0)
            return;

        // With no attribute on the methods (they are just called Prefix or Postfix), the class says it all.
        var patches = onMethods.Count > 0 ? onMethods.Select(onClass.Concat) : [onClass];
        var allDeclared = true;
        foreach (var patch in patches)
        {
            if (ToTarget(patch) is { } target)
                targets.Add(target);
            else
                allDeclared = false;
        }
        if (!allDeclared)
            undeclared.Add(AttributeTypes.FullName(reader, handle));
    }

    /// <summary>The target of a patch, or null if the attributes do not give the type and the method.</summary>
    private static PatchTarget? ToTarget(IEnumerable<CustomAttributeTypedArgument<string>[]> attributes)
    {
        string? type = null;
        string? method = null;
        var kind = MethodKind.Normal;
        foreach (var args in attributes)
        {
            // Two texts are (type name, method name); a single one is always the method.
            var texts = args.Where(a => a.Type == AttributeTypes.String).Select(Text).ToList();
            if (texts.Count > 1)
                type = texts[0];
            if (texts.Count > 0)
                method = texts[^1];

            foreach (var arg in args)
            {
                if (arg is { Type: AttributeTypes.SystemType, Value: string declaringType })
                    type = declaringType;
                else if (arg is { Type: "HarmonyLib.MethodType", Value: int value })
                    kind = (MethodKind)value;
            }
        }

        method = kind switch
        {
            MethodKind.Constructor => ".ctor",
            MethodKind.StaticConstructor => ".cctor",
            MethodKind.Getter when method is not null => "get_" + method,
            MethodKind.Setter when method is not null => "set_" + method,
            _ => method
        };
        if (string.IsNullOrEmpty(type) || string.IsNullOrEmpty(method))
            return null;

        // "Namespace.Type, Assembly, Version=…"
        var parts = type.Split(',', 3, StringSplitOptions.TrimEntries);
        return new PatchTarget(parts.Length > 1 ? parts[1] : "", parts[0], method);
    }

    /// <summary>HarmonyLib.MethodType. The rest of its values do not change the name.</summary>
    private enum MethodKind { Normal, Getter, Setter, Constructor, StaticConstructor }

    /// <summary>The constructor arguments of each attribute called <paramref name="name"/>.</summary>
    private static IEnumerable<CustomAttributeTypedArgument<string>[]> Attributes(
        MetadataReader reader, CustomAttributeHandleCollection handles, string name)
    {
        foreach (var handle in handles)
        {
            var attribute = reader.GetCustomAttribute(handle);
            if (AttributeTypes.AttributeName(reader, attribute) == name)
                yield return attribute.DecodeValue(AttributeTypes.Instance).FixedArguments.ToArray();
        }
    }

    private static string Text(CustomAttributeTypedArgument<string> argument) => argument.Value as string ?? "";
}
