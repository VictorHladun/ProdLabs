using PhotoLab.Models;

namespace PhotoLab.Services;

/// <summary>Job queue abstraction. Lab 2: SQS / Azure Service Bus / Pub/Sub implementations.</summary>
public interface IQueueService
{
    int Length { get; }

    ValueTask EnqueueAsync(ProcessingJob job, CancellationToken ct = default);

    ValueTask<ProcessingJob> DequeueAsync(CancellationToken ct = default);
}
