using PhotoLab.Telemetry;

namespace PhotoLab.Services;

public class LocalStorageService : IStorageService
{
    private readonly string _root;

    public LocalStorageService(string rootPath)
    {
        _root = Path.GetFullPath(rootPath);
        Directory.CreateDirectory(_root);
    }

    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken ct = default)
    {
        using var activity = Tracing.Source.StartActivity("Storage.Save");
        var name = $"{Guid.NewGuid():N}{extension}";
        await using var file = File.Create(Path.Combine(_root, name));
        await content.CopyToAsync(file, ct);
        activity?.SetTag("storage.name", name);
        return name;
    }

    public async Task<Stream> OpenReadAsync(string name, CancellationToken ct = default)
    {
        using var activity = Tracing.Source.StartActivity("Storage.Read");
        var path = Resolve(name);

        // FLAW: the whole file is loaded into memory instead of streaming it (memory / LOH pressure)
        var bytes = await File.ReadAllBytesAsync(path, ct);
        return new MemoryStream(bytes);
    }

    public Task DeleteAsync(string name, CancellationToken ct = default)
    {
        var path = Resolve(name);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private string Resolve(string name)
    {
        if (name != Path.GetFileName(name))
        {
            throw new ArgumentException("Invalid file name", nameof(name));
        }

        return Path.Combine(_root, name);
    }
}
