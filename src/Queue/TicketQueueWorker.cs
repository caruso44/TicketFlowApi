using Microsoft.EntityFrameworkCore;
using TicketAPI.Data;
using TicketAPI.Model;

namespace TicketAPI.Queue;

public class TicketQueueWorker(TicketQueue queue, QueueSettings settings, IServiceScopeFactory scopes,
    ILogger<TicketQueueWorker> logger) : BackgroundService
{
    static readonly TimeSpan BaseDelay = TimeSpan.FromMilliseconds(100);
    static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new List<TicketJob>(settings.BatchSize);
        while (await queue.Reader.WaitToReadAsync(stoppingToken))
        {
            batch.Clear();
            while (batch.Count < settings.BatchSize && queue.Reader.TryRead(out var job))
                batch.Add(job);
            queue.MarkDequeued(batch.Count);

            await ProcessWithRetryAsync(batch, stoppingToken);
        }
    }

    async Task ProcessWithRetryAsync(List<TicketJob> batch, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await SaveBatchAsync(batch, ct);
                return;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested && attempt < settings.MaxRetries)
            {
                var cap = Math.Min(MaxDelay.TotalMilliseconds, BaseDelay.TotalMilliseconds * Math.Pow(2, attempt));
                var delay = TimeSpan.FromMilliseconds(Random.Shared.NextDouble() * cap);
                logger.LogWarning(ex, "Falha ao gravar lote de {Count} chamados (tentativa {Attempt}); nova tentativa em {Delay} ms",
                    batch.Count, attempt + 1, (int)delay.TotalMilliseconds);
                await Task.Delay(delay, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Lote de {Count} chamados descartado após {Attempts} tentativas", batch.Count, attempt + 1);
                queue.MarkDropped(batch.Count);
                return;
            }
        }
    }

    async Task SaveBatchAsync(List<TicketJob> batch, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var unique = batch.DistinctBy(j => (j.IdempotencyKey, j.TenantId)).ToList();
        var keys = unique.Select(j => j.IdempotencyKey).ToList();
        var existing = (await db.Tickets
            .Where(t => t.IdempotencyKey != null && keys.Contains(t.IdempotencyKey))
            .Select(t => new { t.TenantId, t.IdempotencyKey })
            .ToHashSetAsync(ct))
            .Select(t => ( t.TenantId, t.IdempotencyKey ))
            .ToHashSet();

        var now = DateTime.UtcNow;
        var toInsert = unique.Where(j => !existing.Contains((j.TenantId ,j.IdempotencyKey))).ToList();
        db.Tickets.AddRange(toInsert.Select(j => new Ticket
        {
            Title = j.Title,
            Subject = j.Subject,
            UserId = j.UserId,
            TenantId = j.TenantId,
            IdempotencyKey = j.IdempotencyKey,
            CreatedAt = j.CreatedAt,
            ProcessedAt = now
        }));
        await db.SaveChangesAsync(ct);

        queue.MarkProcessed(toInsert.Count, batch.Count - toInsert.Count);
    }
}
