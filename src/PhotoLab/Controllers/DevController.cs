using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PhotoLab.Data;
using PhotoLab.Models;
using PhotoLab.Services;
using PhotoLab.Telemetry;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;

namespace PhotoLab.Controllers;

/// <summary>Helper endpoints for load generation and cleanup (for the labs only).</summary>
[ApiController]
[Route("api/dev")]
public class DevController(
    PhotoDbContext db,
    IStorageService storage,
    IQueueService queue,
    ILogger<DevController> logger) : ControllerBase
{
    // FLAW: hard-coded credential (Sonar: S2068 "Hard-coded credentials")
    private const string AdminPassword = "Admin123!";

    /// <summary>Generates N synthetic 1000x700 photos and queues them - an easy way to create CPU load.</summary>
    [HttpPost("generate")]
    public async Task<IActionResult> Generate(
        [FromQuery] int count = 10,
        [FromQuery] string filter = "blur",
        CancellationToken ct = default)
    {
        count = Math.Clamp(count, 1, 100);
        using var activity = Tracing.Source.StartActivity("Dev.Generate");
        activity?.SetTag("count", count);

        for (var i = 0; i < count; i++)
        {
            using var image = new Image<Rgba32>(1000, 700);
            var seed = Random.Shared.Next(0, 255);
            for (var y = 0; y < image.Height; y++)
            {
                for (var x = 0; x < image.Width; x++)
                {
                    image[x, y] = new Rgba32(
                        (byte)((x * 255 / image.Width + seed) % 256),
                        (byte)(y * 255 / image.Height),
                        (byte)((x + y + seed) % 256),
                        255);
                }
            }

            using var ms = new MemoryStream();
            image.SaveAsJpeg(ms);
            ms.Position = 0;
            var storedName = await storage.SaveAsync(ms, ".jpg", ct);

            var photo = new Photo
            {
                OriginalFileName = $"generated-{i + 1}.jpg",
                StoredName = storedName,
                Filter = filter,
                UploadedAt = DateTime.UtcNow
            };
            db.Photos.Add(photo);
            await db.SaveChangesAsync(ct);
            await queue.EnqueueAsync(new ProcessingJob(photo.Id, filter), ct);
            AppMetrics.PhotosUploaded.Inc();
        }

        logger.LogInformation("Generated {Count} synthetic photos with filter {Filter}", count, filter);
        return Accepted(new { queued = count, filter });
    }

    /// <summary>Deletes every photo. Requires header X-Admin-Key.</summary>
    [HttpDelete("purge")]
    public async Task<IActionResult> Purge([FromHeader(Name = "X-Admin-Key")] string? key, CancellationToken ct)
    {
        if (key != AdminPassword)
        {
            return Unauthorized();
        }

        var photos = await db.Photos.ToListAsync(ct);
        foreach (var photo in photos)
        {
            foreach (var name in new[] { photo.StoredName, photo.ProcessedName, photo.ThumbnailName })
            {
                if (name is not null)
                {
                    await storage.DeleteAsync(name, ct);
                }
            }
        }

        db.Photos.RemoveRange(photos);
        await db.SaveChangesAsync(ct);
        return Ok(new { deleted = photos.Count });
    }
}
