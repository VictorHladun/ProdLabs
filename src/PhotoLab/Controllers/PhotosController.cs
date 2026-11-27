using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PhotoLab.Data;
using PhotoLab.Models;
using PhotoLab.Services;
using PhotoLab.Telemetry;

namespace PhotoLab.Controllers;

[ApiController]
[Route("api/photos")]
public class PhotosController(
    PhotoDbContext db,
    IStorageService storage,
    IQueueService queue,
    ILogger<PhotosController> logger) : ControllerBase
{
    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png" };
    private static readonly string[] AllowedFilters = { "none", "grayscale", "sepia", "invert", "blur" };

    [HttpPost]
    [RequestSizeLimit(25_000_000)]
    public async Task<IActionResult> Upload(
        [FromForm] IFormFile file,
        [FromForm] string? filter,
        CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { error = "File is empty" });
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            return BadRequest(new { error = "Only .jpg and .png files are supported" });
        }

        var selectedFilter = (filter ?? "none").ToLowerInvariant();
        if (!AllowedFilters.Contains(selectedFilter))
        {
            return BadRequest(new { error = $"Unknown filter. Allowed: {string.Join(", ", AllowedFilters)}" });
        }

        string storedName;
        await using (var stream = file.OpenReadStream())
        {
            storedName = await storage.SaveAsync(stream, extension, ct);
        }

        var photo = new Photo
        {
            OriginalFileName = Path.GetFileName(file.FileName),
            StoredName = storedName,
            Filter = selectedFilter,
            Status = PhotoStatus.Pending,
            UploadedAt = DateTime.UtcNow
        };
        db.Photos.Add(photo);
        await db.SaveChangesAsync(ct);

        await queue.EnqueueAsync(new ProcessingJob(photo.Id, selectedFilter), ct);
        AppMetrics.PhotosUploaded.Inc();

        logger.LogInformation(
            "Photo {PhotoId} uploaded ({Size} bytes), filter {Filter}", photo.Id, file.Length, selectedFilter);

        return AcceptedAtAction(nameof(Get), new { id = photo.Id }, ToDto(photo, Array.Empty<string>()));
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var photos = await db.Photos
            .OrderByDescending(p => p.UploadedAt)
            .Take(100)
            .ToListAsync(ct);

        var result = new List<PhotoDto>();
        foreach (var photo in photos)
        {
            // FLAW: N+1 query - one extra DB round-trip per photo (visible as repeated spans in Jaeger).
            // Fix: .Include(p => p.Tags) or a single query grouped by PhotoId.
            using var activity = Tracing.Source.StartActivity("LoadTags");
            activity?.SetTag("photo.id", photo.Id);
            var tags = await db.Tags
                .Where(t => t.PhotoId == photo.Id)
                .Select(t => t.Name)
                .ToListAsync(ct);
            result.Add(ToDto(photo, tags));
        }

        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var photo = await db.Photos.FindAsync(new object[] { id }, ct);
        if (photo is null)
        {
            return NotFound();
        }

        var tags = await db.Tags.Where(t => t.PhotoId == id).Select(t => t.Name).ToListAsync(ct);
        return Ok(ToDto(photo, tags));
    }

    [HttpGet("{id:int}/{kind}")]
    public async Task<IActionResult> Image(int id, string kind, CancellationToken ct)
    {
        var photo = await db.Photos.FindAsync(new object[] { id }, ct);
        if (photo is null)
        {
            return NotFound();
        }

        var name = kind switch
        {
            "original" => photo.StoredName,
            "processed" => photo.ProcessedName,
            "thumbnail" => photo.ThumbnailName,
            _ => null
        };
        if (name is null)
        {
            return NotFound();
        }

        var stream = await storage.OpenReadAsync(name, ct);
        var contentType = name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";
        return File(stream, contentType);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var photo = await db.Photos.FindAsync(new object[] { id }, ct);
        if (photo is null)
        {
            return NotFound();
        }

        foreach (var name in new[] { photo.StoredName, photo.ProcessedName, photo.ThumbnailName })
        {
            if (name is not null)
            {
                await storage.DeleteAsync(name, ct);
            }
        }

        db.Photos.Remove(photo);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static PhotoDto ToDto(Photo p, IReadOnlyList<string> tags) =>
        new(p.Id, p.OriginalFileName, p.Filter, p.Status, p.UploadedAt, p.ProcessingMs, tags);
}
