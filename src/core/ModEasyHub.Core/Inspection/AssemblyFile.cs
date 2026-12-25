namespace ModEasyHub.Core.Inspection;

internal static class AssemblyFile
{
    /// <summary>
    /// The exceptions of a file that cannot be read or whose metadata is broken: the metadata reader throws
    /// several kinds, depending on where the damage is.
    /// </summary>
    public static bool IsReadError(Exception e) =>
        e is BadImageFormatException or IOException or InvalidDataException or UnauthorizedAccessException
            or InvalidOperationException or ArgumentException or OverflowException or NotSupportedException;
}
