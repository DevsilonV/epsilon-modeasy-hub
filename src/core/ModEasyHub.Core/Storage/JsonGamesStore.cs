using System.Text.Json;
using ModEasyHub.Core.Games;
using ModEasyHub.Core.Repos;

namespace ModEasyHub.Core.Storage;

public sealed class JsonGamesStore(string filePath) : IGamesStore
{
    private const int SchemaVersionV1 = 1;
    private const int CurrentSchemaVersion = 2;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public StoreLoadResult Load()
    {
        if (!File.Exists(filePath))
            return new StoreLoadResult([], [], false);

        string text;
        try
        {
            text = File.ReadAllText(filePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new GamesStoreException("The games file could not be read.", ex);
        }

        var parsed = TryParse(text);
        if (parsed is not null)
            return parsed;

        BackUpCorruptFile();
        return new StoreLoadResult([], [], true);
    }

    public void Save(IReadOnlyList<Game> games, IReadOnlyList<RepoRef> repos)
    {
        var dto = new FileDto
        {
            SchemaVersion = CurrentSchemaVersion,
            Repos = repos.Select(ToDto).ToList(),
            Games = games.Select(g => new GameDto
            {
                Id = g.Id,
                Name = g.Name,
                ExePath = g.ExePath,
                Repo = g.Repo is null ? null : ToDto(g.Repo),
                Installed = g.Installed is null
                    ? null
                    : new InstalledDto { ReleaseId = g.Installed.ReleaseId, Tag = g.Installed.Tag, Digest = g.Installed.Digest }
            }).ToList()
        };

        var tempPath = filePath + ".tmp";
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(filePath))!;
            Directory.CreateDirectory(directory);
            File.WriteAllText(tempPath, JsonSerializer.Serialize(dto, JsonOptions));
            File.Move(tempPath, filePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new GamesStoreException("The games file could not be saved.", ex);
        }
        finally
        {
            // Tras un Move correcto el .tmp ya no existe; si algo falló, no dejamos basura.
            TryDeleteTempFile(tempPath);
        }
    }

    private static void TryDeleteTempFile(string tempPath)
    {
        try
        {
            File.Delete(tempPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Limpieza de mejor esfuerzo: no debe ocultar el error original.
        }
    }

    private static RepoDto ToDto(RepoRef repo) => new() { Owner = repo.Owner, Name = repo.Name };

    /// <summary>
    /// Lee un archivo v1 (solo juegos) o v2 (repos y, por juego, repo asignado y paquete instalado).
    /// Devuelve <c>null</c> si el archivo no es válido, para tratarlo como corrupto.
    /// </summary>
    private static StoreLoadResult? TryParse(string text)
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

        if (dto is null || dto.Games is null)
            return null;
        if (dto.SchemaVersion != SchemaVersionV1 && dto.SchemaVersion != CurrentSchemaVersion)
            return null;

        var repos = new List<RepoRef>();
        if (dto.SchemaVersion == CurrentSchemaVersion)
        {
            if (dto.Repos is null)
                return null;
            foreach (var entry in dto.Repos)
            {
                var repo = ToRepo(entry);
                if (repo is null)
                    return null;
                repos.Add(repo);
            }
        }

        var games = new List<Game>();
        foreach (var entry in dto.Games)
        {
            if (entry is null
                || entry.Id == Guid.Empty
                || string.IsNullOrWhiteSpace(entry.Name)
                || string.IsNullOrWhiteSpace(entry.ExePath))
                return null;

            RepoRef? repo = null;
            if (entry.Repo is not null)
            {
                repo = ToRepo(entry.Repo);
                // El juego solo puede apuntar a un repo de la lista.
                if (repo is null || !repos.Contains(repo))
                    return null;
            }

            InstalledPackage? installed = null;
            if (entry.Installed is not null)
            {
                if (string.IsNullOrWhiteSpace(entry.Installed.Tag))
                    return null;
                installed = new InstalledPackage(entry.Installed.ReleaseId, entry.Installed.Tag, entry.Installed.Digest);
            }

            games.Add(new Game(entry.Id, entry.Name, entry.ExePath, repo, installed));
        }

        return new StoreLoadResult(games, repos, false);
    }

    private static RepoRef? ToRepo(RepoDto? dto) =>
        dto is null || string.IsNullOrWhiteSpace(dto.Owner) || string.IsNullOrWhiteSpace(dto.Name)
            ? null
            : new RepoRef(dto.Owner, dto.Name);

    private void BackUpCorruptFile()
    {
        var stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var backupPath = $"{filePath}.{stamp}.bak";
        for (var n = 1; File.Exists(backupPath); n++)
            backupPath = $"{filePath}.{stamp}-{n}.bak";

        try
        {
            File.Move(filePath, backupPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new GamesStoreException("The corrupt games file could not be backed up.", ex);
        }
    }

    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public List<RepoDto>? Repos { get; set; }
        public List<GameDto>? Games { get; set; }
    }

    private sealed class GameDto
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
        public string? ExePath { get; set; }
        public RepoDto? Repo { get; set; }
        public InstalledDto? Installed { get; set; }
    }

    private sealed class RepoDto
    {
        public string? Owner { get; set; }
        public string? Name { get; set; }
    }

    private sealed class InstalledDto
    {
        public long ReleaseId { get; set; }
        public string? Tag { get; set; }
        public string? Digest { get; set; }
    }
}
