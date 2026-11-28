using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace TicketAPI.Configuration;

public class RateLimitSettings
{
    public bool Enabled { get; set; } = true;
    public int PerClientPermitPerMinute { get; set; } = 120;
    public int ConcurrencyLimit { get; set; } = 1000;
    public int QueueLimit { get; set; } = 10000;
}

public static class RateLimitAndThrottlingConfig
{
    public static IServiceCollection AddRateLimitAndThrottling(this IServiceCollection services, IConfiguration configuration)
    {
        var cfg = configuration.GetSection("RateLimit").Get<RateLimitSettings>() ?? new RateLimitSettings();
        services.AddSingleton(cfg);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                return ValueTask.CompletedTask;
            };

            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                    RateLimitPartition.GetFixedWindowLimiter(ClientKey(ctx), _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = cfg.PerClientPermitPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    })),
                PartitionedRateLimiter.Create<HttpContext, string>(_ =>
                    RateLimitPartition.GetConcurrencyLimiter("global", _ => new ConcurrencyLimiterOptions
                    {
                        PermitLimit = cfg.ConcurrencyLimit,
                        QueueLimit = cfg.QueueLimit,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                    })));

            options.AddPolicy("ratelimit", ctx =>
                RateLimitPartition.GetFixedWindowLimiter(ClientKey(ctx), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));
        });
        return services;
    }

    static string ClientKey(HttpContext ctx) =>
        ctx.User.FindFirst("sub")?.Value
        ?? ctx.Connection.RemoteIpAddress?.ToString()
        ?? "anon";
}
