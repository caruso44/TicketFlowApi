using System.Threading.Channels;

namespace TicketAPI.Queue;

public class QueueSettings
{
    public int Capacity { get; set; } = 10000;
    public int BatchSize { get; set; } = 200;
    public int MaxRetries { get; set; } = 8;
}

public record TicketJob(string IdempotencyKey, string Title, string Subject, int UserId, int TenantId, DateTime CreatedAt);

public record QueueStats(long Depth, long MaxDepth, int Capacity, long Enqueued, long Rejected,
    long Processed, long DuplicatesSkipped, long Dropped);

public class TicketQueue(QueueSettings settings)
{
    private readonly Channel<TicketJob> _channel = Channel.CreateBounded<TicketJob>(
        new BoundedChannelOptions(settings.Capacity) { SingleReader = true });

    private long _depth, _maxDepth, _enqueued, _rejected, _processed, _duplicates, _dropped;

    public ChannelReader<TicketJob> Reader => _channel.Reader;

    public bool TryEnqueue(TicketJob job)
    {
        if (!_channel.Writer.TryWrite(job))
        {
            Interlocked.Increment(ref _rejected);
            return false;
        }
        Interlocked.Increment(ref _enqueued);
        var depth = Interlocked.Increment(ref _depth);
        long max;
        while (depth > (max = Interlocked.Read(ref _maxDepth)) &&
               Interlocked.CompareExchange(ref _maxDepth, depth, max) != max) { }
        return true;
    }

    public void MarkDequeued(int count) => Interlocked.Add(ref _depth, -count);
    public void MarkProcessed(int inserted, int duplicates)
    {
        Interlocked.Add(ref _processed, inserted);
        Interlocked.Add(ref _duplicates, duplicates);
    }
    public void MarkDropped(int count) => Interlocked.Add(ref _dropped, count);

    public QueueStats Stats() => new(
        Depth: Interlocked.Read(ref _depth),
        MaxDepth: Interlocked.Read(ref _maxDepth),
        Capacity: settings.Capacity,
        Enqueued: Interlocked.Read(ref _enqueued),
        Rejected: Interlocked.Read(ref _rejected),
        Processed: Interlocked.Read(ref _processed),
        DuplicatesSkipped: Interlocked.Read(ref _duplicates),
        Dropped: Interlocked.Read(ref _dropped));
}
