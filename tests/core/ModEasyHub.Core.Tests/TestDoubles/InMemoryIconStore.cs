using ModEasyHub.Core.Icons;

namespace ModEasyHub.Core.Tests.TestDoubles;

public sealed class InMemoryIconStore : IIconStore
{
    public Dictionary<Guid, byte[]> Icons { get; } = [];

    public bool ThrowOnSave { get; set; }

    public bool ThrowOnDelete { get; set; }

    public int DeleteCalls { get; private set; }

    public void Save(Guid gameId, byte[] image)
    {
        if (ThrowOnSave)
            throw new IOException("Save failed (test double).");
        Icons[gameId] = image;
    }

    public string? GetPath(Guid gameId) => Icons.ContainsKey(gameId) ? $"/icons/{gameId}.png" : null;

    public void Delete(Guid gameId)
    {
        DeleteCalls++;
        if (ThrowOnDelete)
            throw new IOException("Delete failed (test double).");
        Icons.Remove(gameId);
    }

    public IReadOnlyCollection<Guid> ListIds() => [.. Icons.Keys];
}
