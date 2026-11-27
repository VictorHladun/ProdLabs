namespace PhotoLab.Services;

/// <summary>File storage abstraction. Lab 2: S3 / Azure Blob / Google Cloud Storage implementations.</summary>
public interface IStorageService
{
    Task<string> SaveAsync(Stream content, string extension, CancellationToken ct = default);

    Task<Stream> OpenReadAsync(string name, CancellationToken ct = default);

    Task DeleteAsync(string name, CancellationToken ct = default);
}
