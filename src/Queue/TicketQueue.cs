using System.Threading.Channels;

namespace TicketAPI.Queue;

public class QueueSettings
{
    public bool Enabled { get; set; }
    public int Capacity { get; set; } = 5000;
    public int BatchSize { get; set; } = 200;
    public int MaxRetries { get; set; } = 8;
}

public record TicketJob(string IdempotencyKey, string Title, string Subject, int UserId, int TenantId, DateTime CreatedAt);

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

    public object Stats() => new
    {
        depth = Interlocked.Read(ref _depth),
        maxDepth = Interlocked.Read(ref _maxDepth),
        capacity = settings.Capacity,
        enqueued = Interlocked.Read(ref _enqueued),
        rejected = Interlocked.Read(ref _rejected),
        processed = Interlocked.Read(ref _processed),
        duplicatesSkipped = Interlocked.Read(ref _duplicates),
        dropped = Interlocked.Read(ref _dropped)
    };
}
