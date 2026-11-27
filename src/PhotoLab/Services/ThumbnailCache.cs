namespace PhotoLab.Services;

/// <summary>
/// FLAW (memory leak): a "cache" that only grows. Nothing is ever evicted,
/// so memory grows with every processed photo (visible in dotnet-counters / gcdump).
/// </summary>
public static class ThumbnailCache
{
    public static readonly List<byte[]> Items = new();
}
