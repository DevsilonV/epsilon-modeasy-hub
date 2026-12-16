using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ModEasyHub.Core.AppUpdates;

/// <summary>
/// Versión del programa (<c>MAJOR.MINOR.PATCH</c>), la de la etiqueta de su release sin la <c>v</c>.
/// Se compara por número: <c>0.10.0</c> es mayor que <c>0.9.0</c>.
/// </summary>
public sealed partial record AppVersion(int Major, int Minor, int Patch) : IComparable<AppVersion>
{
    /// <summary>
    /// Lee <c>1.2.3</c> o <c>v1.2.3</c>. Cualquier otra forma (sufijos como <c>-beta</c> o <c>-dev</c>,
    /// espacios, dos o cuatro números) se rechaza.
    /// </summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out AppVersion? version)
    {
        version = null;
        if (text is null)
            return false;

        var match = VersionPattern().Match(text);
        if (!match.Success
            || !int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var major)
            || !int.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var minor)
            || !int.TryParse(match.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var patch))
            return false;

        version = new AppVersion(major, minor, patch);
        return true;
    }

    /// <summary>
    /// La versión de un ensamblado (<c>AssemblyInformationalVersion</c>), sin el <c>+commit</c> que añade .NET.
    /// Devuelve <c>null</c> para la versión de desarrollo (<c>0.0.0-dev</c>) o cualquier cosa que no se entienda.
    /// </summary>
    public static AppVersion? FromInformationalVersion(string? informationalVersion)
    {
        if (informationalVersion is null)
            return null;

        var plus = informationalVersion.IndexOf('+');
        var text = plus >= 0 ? informationalVersion[..plus] : informationalVersion;
        return TryParse(text, out var version) ? version : null;
    }

    public int CompareTo(AppVersion? other)
    {
        if (other is null)
            return 1;
        if (Major != other.Major)
            return Major.CompareTo(other.Major);
        if (Minor != other.Minor)
            return Minor.CompareTo(other.Minor);
        return Patch.CompareTo(other.Patch);
    }

    public override string ToString() => $"{Major}.{Minor}.{Patch}";

    [GeneratedRegex(@"^[vV]?(\d+)\.(\d+)\.(\d+)$", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();
}
