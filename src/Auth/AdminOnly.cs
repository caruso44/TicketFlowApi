using TicketAPI.Data;

namespace TicketAPI.Auth;

public class AdminOnlyFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var db = http.RequestServices.GetRequiredService<AppDbContext>();
        var me = await db.GetCurrentUserAsync(http.User);

        if (me is null || !me.IsAdmin)
            return Results.Forbid();

        return await next(context);
    }
}

public static class AdminOnlyExtensions
{
    public static TBuilder RequireAdmin<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder
    {
        builder.AddEndpointFilter<TBuilder, AdminOnlyFilter>();
        return builder;
    }
}
