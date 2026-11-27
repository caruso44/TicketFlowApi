using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TicketAPI.Auth;
using TicketAPI.Data;
using TicketAPI.Dtos;
using TicketAPI.Model;

namespace TicketAPI.Endpoints;

public static class MessageEndpoints
{
    public static void MapMessageEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/tickets/{ticketId:int}/messages").RequireAuthorization().RequireRateLimiting("throttling").RequireRateLimiting("ratelimit");

        g.MapGet("/", async (int ticketId, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var me = await db.GetCurrentUserAsync(principal);
            if (me is null) return Results.Forbid();

            if (!await db.Tickets.VisibleTo(me).AnyAsync(t => t.Id == ticketId))
                return Results.NotFound();

            var mensagens = await db.Messages
                .Where(m => m.TicketId == ticketId)
                .OrderBy(m => m.SentAt)
                .ToListAsync();

            return Results.Ok(mensagens);
        });

        g.MapPost("/", async (int ticketId, CreateMessageRequest req, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var me = await db.GetCurrentUserAsync(principal);
            if (me is null) return Results.Forbid();

            var ticket = await db.Tickets.VisibleTo(me).FirstOrDefaultAsync(t => t.Id == ticketId);
            if (ticket is null)
                return Results.NotFound();

            var message = new Message
            {
                TicketId = ticket.Id,
                AuthorId = me.Id,
                Content = req.Content,
                TenantId = ticket.TenantId
            };

            db.Messages.Add(message);
            await db.SaveChangesAsync();

            return Results.Created($"/messages/{message.Id}", message);
        });

        var message_endpoint = app.MapGroup("/messages").RequireAuthorization();

        message_endpoint.MapGet("/{id:int}", async (int id, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var me = await db.GetCurrentUserAsync(principal);
            if (me is null) return Results.Forbid();

            var message = await db.Messages.VisibleTo(me).FirstOrDefaultAsync(m => m.Id == id);
            return message is null ? Results.NotFound() : Results.Ok(message);
        });

        message_endpoint.MapPut("/{id:int}", async (int id, UpdateMessageRequest req, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var me = await db.GetCurrentUserAsync(principal);
            if (me is null) return Results.Forbid();

            var message = await db.Messages.VisibleTo(me).FirstOrDefaultAsync(m => m.Id == id);
            if (message is null) return Results.NotFound();

            message.Content = req.Content;

            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        message_endpoint.MapDelete("/{id:int}", async (int id, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var me = await db.GetCurrentUserAsync(principal);
            if (me is null) return Results.Forbid();

            var message = await db.Messages.VisibleTo(me).FirstOrDefaultAsync(m => m.Id == id);
            if (message is null) return Results.NotFound();

            db.Messages.Remove(message);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }
}
