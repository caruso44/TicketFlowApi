using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using TicketAPI.Data;
using TicketAPI.Model;
using Testcontainers.PostgreSql;

namespace TicketFlowApi.Tests.Infrastructure;

/// <summary>
/// Runs the real API in memory against a throwaway PostgreSQL container.
/// Rate limit and queue use the same defaults as production.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:17")
        .WithCommand("-c", "max_connections=300")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        // Program reads these eagerly while building the host, so they go in as environment variables.
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", _postgres.GetConnectionString());
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("Jwt__Secret")))
            Environment.SetEnvironmentVariable("Jwt__Secret", "integration-tests-secret-0123456789abcdef0123456789");

        _ = Server; // starts the host and applies migrations
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Development");

    public AppDbContext CreateDb() => Services.CreateScope().ServiceProvider.GetRequiredService<AppDbContext>();

    /// <summary>Creates an organization with <paramref name="count"/> users and returns one authenticated client per user.</summary>
    public async Task<List<HttpClient>> CreateUsersAsync(int count)
    {
        await using var db = CreateDb();
        var org = new Organization { Name = $"Org {Guid.NewGuid():N}" };
        db.Organizations.Add(org);
        await db.SaveChangesAsync();

        var users = Enumerable.Range(0, count)
            .Select(i => new User { Name = $"User {i}", Email = $"{Guid.NewGuid():N}@test.local", OrganizationId = org.Id })
            .ToList();
        db.Users.AddRange(users);
        await db.SaveChangesAsync();

        return users.Select(u => CreateClientFor(u.Id)).ToList();
    }

    public HttpClient CreateClientFor(int userId)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", MintToken(userId));
        return client;
    }

    private string MintToken(int userId)
    {
        var secret = Services.GetRequiredService<IConfiguration>()["Jwt:Secret"]!;
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            claims: [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString())],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static Task<HttpResponseMessage> PostTicketAsync(HttpClient client, string? idempotencyKey, string title = "Teste")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/tickets")
        {
            Content = JsonContent.Create(new { title, subject = "Testes" })
        };
        if (idempotencyKey is not null)
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        return client.SendAsync(request);
    }

    /// <summary>Waits until the queue worker has persisted <paramref name="expected"/> tickets whose key starts with <paramref name="keyPrefix"/>.</summary>
    public async Task<List<Ticket>> WaitForTicketsAsync(string keyPrefix, int expected, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(30));
        while (true)
        {
            await using var db = CreateDb();
            var tickets = await db.Tickets.AsNoTracking()
                .Where(t => t.IdempotencyKey!.StartsWith(keyPrefix))
                .ToListAsync();
            if (tickets.Count >= expected || DateTime.UtcNow > deadline)
                return tickets;
            await Task.Delay(100);
        }
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
