using System.Threading.Channels;
using PhotoLab.Models;
using PhotoLab.Telemetry;

namespace PhotoLab.Services;

public class ChannelQueueService : IQueueService
{
    // FLAW: unbounded queue - no back-pressure when uploads arrive faster than processing
    private readonly Channel<ProcessingJob> _channel = Channel.CreateUnbounded<ProcessingJob>();
    private int _length;

    public int Length => Volatile.Read(ref _length);

    public async ValueTask EnqueueAsync(ProcessingJob job, CancellationToken ct = default)
    {
        await _channel.Writer.WriteAsync(job, ct);
        AppMetrics.QueueLength.Set(Interlocked.Increment(ref _length));
    }

    public async ValueTask<ProcessingJob> DequeueAsync(CancellationToken ct = default)
    {
        var job = await _channel.Reader.ReadAsync(ct);
        AppMetrics.QueueLength.Set(Interlocked.Decrement(ref _length));
        return job;
    }
}
