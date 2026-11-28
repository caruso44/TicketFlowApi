using TicketAPI.Queue;

namespace TicketAPI.Configuration;

public static class TicketQueueConfig
{
    public static IServiceCollection AddTicketQueue(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection("Queue").Get<QueueSettings>() ?? new QueueSettings();
        services.AddSingleton(settings);
        services.AddSingleton<TicketQueue>();
        if (settings.Enabled)
            services.AddHostedService<TicketQueueWorker>();
        return services;
    }

    public static void MapQueueStatsEndpoint(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment()) return;
        app.MapGet("/internal/queue-stats", (TicketQueue queue) => Results.Ok(queue.Stats()))
            .DisableRateLimiting();
    }
}
