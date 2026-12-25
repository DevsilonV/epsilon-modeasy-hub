using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using HarmonyLib;

namespace ModEasyHub.Core.Tests.TestDoubles;

/// <summary>Generates small .dll files that look like a game or a mod. They are never loaded.</summary>
public sealed class TestAssembly
{
    private readonly PersistedAssemblyBuilder _assembly;
    private readonly ModuleBuilder _module;

    public TestAssembly(string name)
    {
        _assembly = new PersistedAssemblyBuilder(new AssemblyName(name), typeof(object).Assembly);
        _module = _assembly.DefineDynamicModule(name);
    }

    /// <summary>A class with empty methods. Returns it, to be the target of a patch.</summary>
    public Type AddClass(string name, params string[] methods) => AddSubclass(name, typeof(object), methods);

    public Type AddSubclass(string name, Type parent, params string[] methods)
    {
        var type = _module.DefineType(name, TypeAttributes.Public, parent);
        foreach (var method in methods)
            AddMethod(type, method);
        return type.CreateType();
    }

    /// <summary>"<paramref name="name"/> : <paramref name="name"/>&lt;string&gt;", with the methods in the generic base.</summary>
    public void AddClassWithGenericBase(string name, params string[] baseMethods)
    {
        var generic = _module.DefineType(name + "`1", TypeAttributes.Public);
        generic.DefineGenericParameters("T");
        foreach (var method in baseMethods)
            AddMethod(generic, method);
        generic.CreateType();
        _module.DefineType(name, TypeAttributes.Public, generic.MakeGenericType(typeof(string))).CreateType();
    }

    /// <summary>A plugin class. <paramref name="extra"/>: its dependencies and incompatibilities.</summary>
    public TestAssembly AddPlugin(string id, string name, string version, params CustomAttributeBuilder[] extra)
    {
        var type = _module.DefineType("Plugin_" + id.Replace('.', '_'), TypeAttributes.Public);
        type.SetCustomAttribute(Attribute<BepInPlugin>(id, name, version));
        foreach (var attribute in extra)
            type.SetCustomAttribute(attribute);
        type.CreateType();
        return this;
    }

    /// <summary>A Harmony patch class, with its attributes and those of its only method.</summary>
    public TestAssembly AddPatch(string name, CustomAttributeBuilder[] onClass, params CustomAttributeBuilder[] onMethod)
    {
        var type = _module.DefineType(name, TypeAttributes.Public);
        foreach (var attribute in onClass)
            type.SetCustomAttribute(attribute);
        var method = AddMethod(type, "Postfix");
        foreach (var attribute in onMethod)
            method.SetCustomAttribute(attribute);
        type.CreateType();
        return this;
    }

    public byte[] ToBytes()
    {
        using var stream = new MemoryStream();
        _assembly.Save(stream);
        return stream.ToArray();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, ToBytes());
    }

    public static CustomAttributeBuilder Requires(string id) =>
        Attribute<BepInDependency>(id, BepInDependency.DependencyFlags.HardDependency);

    public static CustomAttributeBuilder Requires(string id, string minVersion) =>
        Attribute<BepInDependency>(id, minVersion);

    public static CustomAttributeBuilder Uses(string id) =>
        Attribute<BepInDependency>(id, BepInDependency.DependencyFlags.SoftDependency);

    public static CustomAttributeBuilder IncompatibleWith(string id) => Attribute<BepInIncompatibility>(id);

    public static CustomAttributeBuilder Patch(params object[] args) => Attribute<HarmonyPatch>(args);

    private static MethodBuilder AddMethod(TypeBuilder type, string name)
    {
        var method = type.DefineMethod(name, MethodAttributes.Public | MethodAttributes.Static, typeof(void), []);
        method.GetILGenerator().Emit(OpCodes.Ret);
        return method;
    }

    private static CustomAttributeBuilder Attribute<T>(params object[] args)
    {
        var constructor = typeof(T).GetConstructors().Single(c =>
        {
            var parameters = c.GetParameters();
            return parameters.Length == args.Length
                && parameters.Zip(args).All(p => p.First.ParameterType.IsInstanceOfType(p.Second));
        });
        return new CustomAttributeBuilder(constructor, args);
    }
}
