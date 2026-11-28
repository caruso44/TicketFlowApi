using System.Diagnostics;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using TicketAPI.Configuration;
using TicketAPI.Queue;
using TicketFlowApi.Tests.Infrastructure;
using Xunit.Abstractions;

namespace TicketFlowApi.Tests;

/// <summary>
/// Fires every request at the same instant and checks that the API answers all of them
/// and that the queue persists every ticket exactly once.
/// </summary>
[Collection(ApiCollection.Name)]
public class ConcurrencyTests(ApiFactory api, ITestOutputHelper output)
{
    [Theory]
    [InlineData(100)]
    [InlineData(500)]
    [InlineData(1000)]
    [InlineData(2000)]
    public async Task Many_users_creating_tickets_at_once_are_all_accepted_and_persisted(int users)
    {
        var clients = await api.CreateUsersAsync(users);
        var prefix = $"burst{users}-{Guid.NewGuid():N}-";
        var dropped = Queue.Stats().Dropped;

        var (statuses, latencies, elapsed) = await FireAtOnce(clients.Select((c, i) => (c, $"{prefix}{i}")));
        var tickets = await api.WaitForTicketsAsync(prefix, expected: users);

        Report($"{users} simultaneous users", statuses, latencies, elapsed, tickets.Count);
        Assert.All(statuses, s => Assert.Equal(HttpStatusCode.Accepted, s));
        Assert.Equal(users, tickets.Count);
        Assert.Equal(users, tickets.Select(t => t.IdempotencyKey).Distinct().Count());
        Assert.Equal(dropped, Queue.Stats().Dropped);
    }

    [Fact]
    public async Task Same_request_sent_concurrently_creates_exactly_one_ticket()
    {
        var client = (await api.CreateUsersAsync(1))[0];
        var key = $"double-click-{Guid.NewGuid():N}";

        var (statuses, _, _) = await FireAtOnce(Enumerable.Repeat((client, key), 50));
        var tickets = await api.WaitForTicketsAsync(key, expected: 2, timeout: TimeSpan.FromSeconds(3));

        Assert.All(statuses, s => Assert.True(s is HttpStatusCode.Accepted or HttpStatusCode.OK, $"status {s}"));
        Assert.Single(tickets);
    }

    [Fact]
    public async Task A_single_client_above_its_limit_is_throttled_without_affecting_the_others()
    {
        var limit = api.Services.GetRequiredService<RateLimitSettings>().PerClientPermitPerMinute;
        var clients = await api.CreateUsersAsync(2);
        var (abuser, regular) = (clients[0], clients[1]);
        var prefix = $"abuse-{Guid.NewGuid():N}-";

        var (statuses, _, _) = await FireAtOnce(Enumerable.Range(0, limit + 30).Select(i => (abuser, $"{prefix}{i}")));
        var regularResponse = await ApiFactory.PostTicketAsync(regular, $"regular-{Guid.NewGuid():N}");

        output.WriteLine(string.Join(", ", statuses.GroupBy(s => (int)s).Select(g => $"{g.Key}: {g.Count()}")));
        Assert.Equal(limit, statuses.Count(s => s == HttpStatusCode.Accepted));
        Assert.Equal(30, statuses.Count(s => s == HttpStatusCode.TooManyRequests));
        Assert.Equal(HttpStatusCode.Accepted, regularResponse.StatusCode);
    }

    private TicketQueue Queue => api.Services.GetRequiredService<TicketQueue>();

    private static async Task<(List<HttpStatusCode> Statuses, List<double> LatenciesMs, TimeSpan Elapsed)> FireAtOnce(
        IEnumerable<(HttpClient Client, string Key)> requests)
    {
        var start = new TaskCompletionSource();
        var total = Stopwatch.StartNew();
        var tasks = requests.Select(async r =>
        {
            await start.Task;
            var sw = Stopwatch.StartNew();
            var response = await ApiFactory.PostTicketAsync(r.Client, r.Key);
            return (response.StatusCode, sw.Elapsed.TotalMilliseconds);
        }).ToList();

        total.Restart();
        start.SetResult();
        var results = await Task.WhenAll(tasks);
        return (results.Select(r => r.StatusCode).ToList(), results.Select(r => r.TotalMilliseconds).ToList(), total.Elapsed);
    }

    private void Report(string label, List<HttpStatusCode> statuses, List<double> latencies, TimeSpan elapsed, int persisted)
    {
        latencies.Sort();
        double P(double p) => latencies[(int)Math.Ceiling(p / 100 * latencies.Count) - 1];
        var byStatus = string.Join(", ", statuses.GroupBy(s => (int)s).OrderBy(g => g.Key).Select(g => $"{g.Key}: {g.Count()}"));

        output.WriteLine($"{label}");
        output.WriteLine($"  responses   {byStatus}");
        output.WriteLine($"  latency     p50 {P(50):F0} ms | p95 {P(95):F0} ms | p99 {P(99):F0} ms | max {latencies[^1]:F0} ms");
        output.WriteLine($"  throughput  {statuses.Count / elapsed.TotalSeconds:F0} req/s ({elapsed.TotalMilliseconds:F0} ms for all responses)");
        output.WriteLine($"  persisted   {persisted}/{statuses.Count}");
    }
}
