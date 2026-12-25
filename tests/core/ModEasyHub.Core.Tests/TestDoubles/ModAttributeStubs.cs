// Same names and constructors as the real BepInEx 5 and Harmony attributes, so that generated test mods
// carry the metadata of a real one without depending on those libraries.
#pragma warning disable CS9113 // Parameters are only read from the metadata.

namespace BepInEx
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class BepInPlugin(string guid, string name, string version) : Attribute;

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class BepInDependency : Attribute
    {
        [Flags]
        public enum DependencyFlags { HardDependency = 1, SoftDependency = 2 }

        public BepInDependency(string guid, DependencyFlags flags = DependencyFlags.HardDependency) { }

        public BepInDependency(string guid, string minimumVersion) { }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class BepInIncompatibility(string guid) : Attribute;
}

namespace HarmonyLib
{
    public enum MethodType { Normal, Getter, Setter, Constructor, StaticConstructor, Enumerator, Async }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch() { }
        public HarmonyPatch(Type declaringType) { }
        public HarmonyPatch(Type declaringType, string methodName) { }
        public HarmonyPatch(Type declaringType, string methodName, MethodType methodType) { }
        public HarmonyPatch(Type declaringType, string methodName, params Type[] argumentTypes) { }
        public HarmonyPatch(Type declaringType, MethodType methodType) { }
        public HarmonyPatch(string methodName) { }
        public HarmonyPatch(string methodName, MethodType methodType) { }
        public HarmonyPatch(MethodType methodType) { }
        public HarmonyPatch(string typeName, string methodName, MethodType methodType = MethodType.Normal) { }
    }
}
