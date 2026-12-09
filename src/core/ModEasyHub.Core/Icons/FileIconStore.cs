namespace ModEasyHub.Core.Icons;

/// <summary>
/// Guarda cada icono como <c>&lt;Id&gt;.png</c> o <c>&lt;Id&gt;.ico</c> (según sus bytes) en una carpeta propia de la app.
/// Escribe a un .tmp y lo mueve, como JsonGamesStore, para no dejar un icono a medias.
/// </summary>
public sealed class FileIconStore(string directory) : IIconStore
{
    private static readonly string[] Extensions = [".png", ".ico"];

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47];

    public void Save(Guid gameId, byte[] image)
    {
        var extension = image.AsSpan().StartsWith(PngSignature) ? ".png" : ".ico";
        var path = PathFor(gameId, extension);
        var tempPath = path + ".tmp";

        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllBytes(tempPath, image);
            File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            // Tras un Move correcto el .tmp ya no existe; si algo falló, no dejamos basura.
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }

        // El icono del otro formato, si lo había, ya no corresponde.
        foreach (var other in Extensions.Where(e => e != extension))
            File.Delete(PathFor(gameId, other));
    }

    public string? GetPath(Guid gameId) =>
        Extensions.Select(e => PathFor(gameId, e)).FirstOrDefault(File.Exists);

    public void Delete(Guid gameId)
    {
        // File.Delete no falla si el archivo no existe (sí si no existe la carpeta).
        if (!Directory.Exists(directory))
            return;
        foreach (var extension in Extensions)
            File.Delete(PathFor(gameId, extension));
    }

    public IReadOnlyCollection<Guid> ListIds()
    {
        if (!Directory.Exists(directory))
            return [];

        return Directory.EnumerateFiles(directory)
            .Where(f => Extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
            .Select(f => Guid.TryParse(Path.GetFileNameWithoutExtension(f), out var id) ? id : (Guid?)null)
            .OfType<Guid>()
            .Distinct()
            .ToList();
    }

    private string PathFor(Guid gameId, string extension) => Path.Combine(directory, gameId + extension);
}
