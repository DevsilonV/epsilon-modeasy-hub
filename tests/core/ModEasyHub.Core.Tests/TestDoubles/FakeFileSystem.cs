using ModEasyHub.Core.IO;

namespace ModEasyHub.Core.Tests.TestDoubles;

public sealed class FakeFileSystem(params string[] existing) : IFileSystem
{
    // Rutas repetidas en el constructor se aceptan, como con el HashSet de antes.
    private readonly Dictionary<string, byte[]> _files = existing.Distinct().ToDictionary(p => p, _ => Array.Empty<byte>());

    public void Add(string path) => _files[path] = [];

    public void Add(string path, byte[] content) => _files[path] = content;

    public void Remove(string path) => _files.Remove(path);

    public bool FileExists(string path) => _files.ContainsKey(path);

    public Stream OpenRead(string path) =>
        _files.TryGetValue(path, out var content)
            ? new MemoryStream(content, writable: false)
            : throw new FileNotFoundException("File not found (test double).", path);
}
