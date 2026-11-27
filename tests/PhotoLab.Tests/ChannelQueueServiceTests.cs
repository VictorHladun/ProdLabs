using PhotoLab.Models;
using PhotoLab.Services;

namespace PhotoLab.Tests;

public class ChannelQueueServiceTests
{
    [Fact]
    public async Task EnqueueDequeue_KeepsOrderAndUpdatesLength()
    {
        var queue = new ChannelQueueService();

        await queue.EnqueueAsync(new ProcessingJob(1, "blur"));
        await queue.EnqueueAsync(new ProcessingJob(2, "sepia"));
        Assert.Equal(2, queue.Length);

        var first = await queue.DequeueAsync();
        var second = await queue.DequeueAsync();

        Assert.Equal(1, first.PhotoId);
        Assert.Equal(2, second.PhotoId);
        Assert.Equal(0, queue.Length);
    }

    [Fact]
    public async Task Dequeue_OnEmptyQueue_WaitsUntilCancelled()
    {
        var queue = new ChannelQueueService();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await queue.DequeueAsync(cts.Token));
    }
}
