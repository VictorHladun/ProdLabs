namespace PhotoLab.Models;

public static class PhotoStatus
{
    public const string Pending = "Pending";
    public const string Processing = "Processing";
    public const string Done = "Done";
    public const string Failed = "Failed";
}

public class Photo
{
    public int Id { get; set; }
    public string OriginalFileName { get; set; } = "";
    public string StoredName { get; set; } = "";
    public string Filter { get; set; } = "none";
    public string Status { get; set; } = PhotoStatus.Pending;
    public DateTime UploadedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public double? ProcessingMs { get; set; }
    public string? ProcessedName { get; set; }
    public string? ThumbnailName { get; set; }
    public List<PhotoTag> Tags { get; set; } = new();
}

public class PhotoTag
{
    public int Id { get; set; }
    public int PhotoId { get; set; }
    public string Name { get; set; } = "";
}

public record ProcessingJob(int PhotoId, string Filter);

public record ProcessedResult(byte[] Full, byte[] Thumbnail);

public record PhotoDto(
    int Id,
    string FileName,
    string Filter,
    string Status,
    DateTime UploadedAt,
    double? ProcessingMs,
    IReadOnlyList<string> Tags);
