using TicketAPI.Queue;

namespace TicketFlowApi.Tests;

public class TicketQueueTests
{
    private static TicketJob Job(string key) => new(key, "t", "s", 1, 1, DateTime.UtcNow);

    [Fact]
    public void Full_queue_rejects_new_jobs_instead_of_growing()
    {
        var queue = new TicketQueue(new QueueSettings { Capacity = 2 });

        Assert.True(queue.TryEnqueue(Job("a")));
        Assert.True(queue.TryEnqueue(Job("b")));
        Assert.False(queue.TryEnqueue(Job("c")));

        var stats = queue.Stats();
        Assert.Equal(2, stats.Enqueued);
        Assert.Equal(1, stats.Rejected);
        Assert.Equal(2, stats.Depth);
    }

    [Fact]
    public async Task Concurrent_producers_never_exceed_capacity()
    {
        var queue = new TicketQueue(new QueueSettings { Capacity = 1000 });

        var accepted = await Task.WhenAll(Enumerable.Range(0, 5000)
            .Select(i => Task.Run(() => queue.TryEnqueue(Job($"k{i}")))));

        var stats = queue.Stats();
        Assert.Equal(1000, accepted.Count(a => a));
        Assert.Equal(1000, stats.Enqueued);
        Assert.Equal(4000, stats.Rejected);
        Assert.Equal(1000, stats.MaxDepth);
    }
}
