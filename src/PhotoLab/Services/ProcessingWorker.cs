using System.Diagnostics;
using PhotoLab.Data;
using PhotoLab.Models;
using PhotoLab.Telemetry;

namespace PhotoLab.Services;

public class ProcessingWorker(
    IQueueService queue,
    IServiceScopeFactory scopes,
    ILogger<ProcessingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Processing worker started");

        while (!stoppingToken.IsCancellationRequested)
        {
            ProcessingJob job;
            try
            {
                job = await queue.DequeueAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await HandleAsync(job, stoppingToken);
        }
    }

    private async Task HandleAsync(ProcessingJob job, CancellationToken ct)
    {
        using var activity = Tracing.Source.StartActivity("ProcessPhoto");
        activity?.SetTag("photo.id", job.PhotoId);
        activity?.SetTag("photo.filter", job.Filter);

        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PhotoDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IStorageService>();
        var processor = scope.ServiceProvider.GetRequiredService<IImageProcessor>();
        var tagger = scope.ServiceProvider.GetRequiredService<ITaggingService>();

        var photo = await db.Photos.FindAsync(new object[] { job.PhotoId }, ct);
        if (photo is null)
        {
            logger.LogWarning("Photo {PhotoId} not found, job skipped", job.PhotoId);
            return;
        }

        try
        {
            photo.Status = PhotoStatus.Processing;
            await db.SaveChangesAsync(ct);

            byte[] original;
            using (var input = await storage.OpenReadAsync(photo.StoredName, ct))
            using (var ms = new MemoryStream())
            {
                await input.CopyToAsync(ms, ct);
                original = ms.ToArray();
            }

            var sw = Stopwatch.StartNew();
            var result = processor.Process(original, job.Filter);
            var tags = tagger.GetTags(original);
            sw.Stop();

            photo.ProcessedName = await SaveAsync(storage, result.Full, ct);
            photo.ThumbnailName = await SaveAsync(storage, result.Thumbnail, ct);
            ThumbnailCache.Items.Add(result.Thumbnail); // FLAW: leak, see ThumbnailCache

            db.Tags.AddRange(tags.Select(t => new PhotoTag { PhotoId = photo.Id, Name = t }));
            photo.Status = PhotoStatus.Done;
            photo.ProcessedAt = DateTime.UtcNow;
            photo.ProcessingMs = sw.Elapsed.TotalMilliseconds;
            await db.SaveChangesAsync(ct);

            AppMetrics.ProcessingSeconds.WithLabels(job.Filter).Observe(sw.Elapsed.TotalSeconds);
            logger.LogInformation(
                "Photo {PhotoId} processed with filter {Filter} in {ElapsedMs:F0} ms, tags: {Tags}",
                photo.Id, job.Filter, sw.Elapsed.TotalMilliseconds, string.Join(",", tags));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Processing of photo {PhotoId} failed", job.PhotoId);
            AppMetrics.ProcessingFailures.Inc();
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);

            photo.Status = PhotoStatus.Failed;
            try
            {
                await db.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception)
            {
            }
        }
    }

    private static async Task<string> SaveAsync(IStorageService storage, byte[] bytes, CancellationToken ct)
    {
        using var stream = new MemoryStream(bytes);
        return await storage.SaveAsync(stream, ".jpg", ct);
    }
}
