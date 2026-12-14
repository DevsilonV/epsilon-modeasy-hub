using System.Text.Json;

namespace ModEasyHub.Core.Repos;

/// <summary>
/// Saves the <see cref="RepoRegistry"/> to <c>repos-cache.json</c>. It is only a cache: a missing,
/// unreadable or damaged file gives an empty registry, without warning or backup copy, and is rebuilt
/// on the next check. Save errors are ignored for the same reason.
/// </summary>
public sealed class JsonRepoCacheStore(string filePath)
{
    private const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public RepoRegistry Load()
    {
        try
        {
            if (!File.Exists(filePath))
                return new RepoRegistry();
            return TryParse(File.ReadAllText(filePath)) ?? new RepoRegistry();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new RepoRegistry();
        }
    }

    public void Save(RepoRegistry registry)
    {
        var dto = new FileDto
        {
            SchemaVersion = CurrentSchemaVersion,
            Repos = registry.All.Select(pair => new RepoDto
            {
                Owner = pair.Key.Owner,
                Name = pair.Key.Name,
                ETag = pair.Value.ETag,
                Release = new ReleaseDto
                {
                    Id = pair.Value.Release.Id,
                    Tag = pair.Value.Release.Tag,
                    Assets = pair.Value.Release.Assets.Select(a => new AssetDto
                    {
                        Name = a.Name,
                        Size = a.Size,
                        DownloadUrl = a.DownloadUrl,
                        Digest = a.Digest
                    }).ToList<AssetDto?>()
                }
            }).ToList<RepoDto?>()
        };

        var tempPath = filePath + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
            File.WriteAllText(tempPath, JsonSerializer.Serialize(dto, JsonOptions));
            File.Move(tempPath, filePath, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Caché: si no se puede guardar, se reconstruye en la siguiente comprobación.
        }
        finally
        {
            try
            {
                File.Delete(tempPath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Limpieza de mejor esfuerzo.
            }
        }
    }

    /// <summary>Devuelve <c>null</c> si el archivo no es válido: se descarta entero.</summary>
    private static RepoRegistry? TryParse(string text)
    {
        FileDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<FileDto>(text, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }

        if (dto is null || dto.SchemaVersion != CurrentSchemaVersion || dto.Repos is null)
            return null;

        var registry = new RepoRegistry();
        foreach (var repo in dto.Repos)
        {
            if (repo is null
                || string.IsNullOrWhiteSpace(repo.Owner)
                || string.IsNullOrWhiteSpace(repo.Name)
                || repo.Release is null
                || string.IsNullOrWhiteSpace(repo.Release.Tag)
                || repo.Release.Assets is null)
                return null;

            var assets = new List<ReleaseAsset>();
            foreach (var asset in repo.Release.Assets)
            {
                if (asset is null
                    || string.IsNullOrWhiteSpace(asset.Name)
                    || string.IsNullOrWhiteSpace(asset.DownloadUrl))
                    return null;
                assets.Add(new ReleaseAsset(asset.Name, asset.Size, asset.DownloadUrl, asset.Digest));
            }

            registry.Set(
                new RepoRef(repo.Owner, repo.Name),
                new RepoEntry(repo.ETag, new ReleaseInfo(repo.Release.Id, repo.Release.Tag, assets)));
        }

        return registry;
    }

    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public List<RepoDto?>? Repos { get; set; }
    }

    private sealed class RepoDto
    {
        public string? Owner { get; set; }
        public string? Name { get; set; }
        public string? ETag { get; set; }
        public ReleaseDto? Release { get; set; }
    }

    private sealed class ReleaseDto
    {
        public long Id { get; set; }
        public string? Tag { get; set; }
        public List<AssetDto?>? Assets { get; set; }
    }

    private sealed class AssetDto
    {
        public string? Name { get; set; }
        public long Size { get; set; }
        public string? DownloadUrl { get; set; }
        public string? Digest { get; set; }
    }
}
