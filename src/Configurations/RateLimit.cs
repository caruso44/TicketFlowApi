using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace TicketAPI.Configuration;

public static class RateLimitAndThrottlingConfig
{
    public static IServiceCollection AddRateLimitAndThrottling(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(_ =>
                RateLimitPartition.GetConcurrencyLimiter("global", _ => new ConcurrencyLimiterOptions
                {
                    PermitLimit = 5,
                    QueueLimit = 50,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                }));
            options.AddPolicy("ratelimit", ctx =>
                RateLimitPartition.GetFixedWindowLimiter(
                    ctx.User.FindFirst("sub")?.Value
                        ?? ctx.Connection.RemoteIpAddress?.ToString()
                        ?? "anon",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));
        });
        return services;
    }
}