using System.Net;
using System.Net.Http.Json;
using TicketAPI.Model;
using TicketFlowApi.Tests.Infrastructure;

namespace TicketFlowApi.Tests;

[Collection(ApiCollection.Name)]
public class TicketCreationTests(ApiFactory api)
{
    [Fact]
    public async Task Post_without_idempotency_key_returns_400()
    {
        var client = (await api.CreateUsersAsync(1))[0];

        var response = await ApiFactory.PostTicketAsync(client, idempotencyKey: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Post_is_queued_and_persisted_by_the_worker()
    {
        var client = (await api.CreateUsersAsync(1))[0];
        var key = $"queued-{Guid.NewGuid():N}";

        var response = await ApiFactory.PostTicketAsync(client, key, title: "Impressora parada");

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var ticket = Assert.Single(await api.WaitForTicketsAsync(key, expected: 1));
        Assert.Equal("Impressora parada", ticket.Title);
        Assert.NotNull(ticket.ProcessedAt);
    }

    [Fact]
    public async Task Retry_after_processing_returns_the_existing_ticket()
    {
        var client = (await api.CreateUsersAsync(1))[0];
        var key = $"retry-{Guid.NewGuid():N}";

        await ApiFactory.PostTicketAsync(client, key);
        var persisted = Assert.Single(await api.WaitForTicketsAsync(key, expected: 1));

        var retry = await ApiFactory.PostTicketAsync(client, key);

        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        var body = await retry.Content.ReadFromJsonAsync<Ticket>();
        Assert.Equal(persisted.Id, body!.Id);
        Assert.Single(await api.WaitForTicketsAsync(key, expected: 2, timeout: TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public async Task Same_key_in_different_organizations_creates_one_ticket_each()
    {
        var orgA = (await api.CreateUsersAsync(1))[0];
        var orgB = (await api.CreateUsersAsync(1))[0];
        var key = $"shared-{Guid.NewGuid():N}";

        await Task.WhenAll(ApiFactory.PostTicketAsync(orgA, key), ApiFactory.PostTicketAsync(orgB, key));

        var tickets = await api.WaitForTicketsAsync(key, expected: 2);
        Assert.Equal(2, tickets.Select(t => t.TenantId).Distinct().Count());
    }
}
