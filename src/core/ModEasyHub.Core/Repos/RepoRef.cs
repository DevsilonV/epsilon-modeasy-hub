using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace ModEasyHub.Core.Repos;

/// <summary>
/// A public GitHub repository, as <c>owner/name</c>. GitHub does not distinguish case in
/// either part, so equality ignores case; <see cref="ToString"/> keeps the case as written.
/// </summary>
public sealed partial record RepoRef(string Owner, string Name)
{
    private const string GitSuffix = ".git";

    /// <summary>
    /// Parses a link to a GitHub repository (<c>https://github.com/owner/repo</c>, optionally
    /// with a trailing <c>/</c>, a <c>.git</c> suffix or extra path such as <c>/releases</c>).
    /// Anything else is rejected.
    /// </summary>
    public static bool TryParse(string? url, [NotNullWhen(true)] out RepoRef? repo)
    {
        repo = null;
        if (string.IsNullOrWhiteSpace(url))
            return false;

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
            return false;
        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            return false;
        if (!uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
            && !uri.Host.Equals("www.github.com", StringComparison.OrdinalIgnoreCase))
            return false;

        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2)
            return false;

        var owner = segments[0];
        var name = segments[1];
        if (name.EndsWith(GitSuffix, StringComparison.OrdinalIgnoreCase))
            name = name[..^GitSuffix.Length];

        if (!OwnerPattern().IsMatch(owner) || !NamePattern().IsMatch(name))
            return false;

        repo = new RepoRef(owner, name);
        return true;
    }

    public bool Equals(RepoRef? other) =>
        other is not null
        && string.Equals(Owner, other.Owner, StringComparison.OrdinalIgnoreCase)
        && string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() =>
        HashCode.Combine(
            StringComparer.OrdinalIgnoreCase.GetHashCode(Owner),
            StringComparer.OrdinalIgnoreCase.GetHashCode(Name));

    public override string ToString() => $"{Owner}/{Name}";

    [GeneratedRegex("^[A-Za-z0-9-]+$")]
    private static partial Regex OwnerPattern();

    [GeneratedRegex("^[A-Za-z0-9._-]+$")]
    private static partial Regex NamePattern();
}
