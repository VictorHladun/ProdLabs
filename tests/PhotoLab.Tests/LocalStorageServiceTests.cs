using PhotoLab.Services;

namespace PhotoLab.Tests;

public sealed class LocalStorageServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "photolab-tests-" + Guid.NewGuid().ToString("N"));
    private readonly LocalStorageService _storage;

    public LocalStorageServiceTests()
    {
        _storage = new LocalStorageService(_dir);
    }

    [Fact]
    public async Task Save_ThenRead_ReturnsSameBytes()
    {
        var bytes = new byte[] { 1, 2, 3, 4, 5 };

        var name = await _storage.SaveAsync(new MemoryStream(bytes), ".jpg");
        await using var stream = await _storage.OpenReadAsync(name);
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);

        Assert.EndsWith(".jpg", name);
        Assert.Equal(bytes, copy.ToArray());
    }

    [Fact]
    public async Task Delete_RemovesFile()
    {
        var name = await _storage.SaveAsync(new MemoryStream(new byte[] { 9 }), ".png");

        await _storage.DeleteAsync(name);

        await Assert.ThrowsAsync<FileNotFoundException>(async () => await _storage.OpenReadAsync(name));
    }

    [Fact]
    public async Task OpenRead_WithPathTraversal_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(async () => await _storage.OpenReadAsync("../secret.txt"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }
}
