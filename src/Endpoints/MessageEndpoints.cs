using Microsoft.EntityFrameworkCore;
using TicketAPI.Data;
using TicketAPI.Dtos;
using TicketAPI.Model;

namespace TicketAPI.Endpoints;

public static class MessageEndpoints
{
    public static void MapMessageEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/tickets/{ticketId:int}/messages").RequireAuthorization().RequireRateLimiting("throttling").RequireRateLimiting("ratelimit");

        g.MapGet("/", async (int ticketId, AppDbContext db) =>
        {
            if (!await db.Tickets.AnyAsync(t => t.Id == ticketId))
                return Results.NotFound();

            var mensagens = await db.Messages
                .Where(m => m.TicketId == ticketId)
                .OrderBy(m => m.SentAt)
                .ToListAsync();

            return Results.Ok(mensagens);
        });

        g.MapPost("/", async (int ticketId, CreateMessageRequest req, AppDbContext db) =>
        {
            if (!await db.Tickets.AnyAsync(t => t.Id == ticketId))
                return Results.NotFound();

            if (!await db.Users.AnyAsync(u => u.Id == req.AuthorId))
                return Results.BadRequest($"Usuário {req.AuthorId} não existe.");

            var message = new Message
            {
                TicketId = ticketId,
                AuthorId = req.AuthorId,
                Content = req.Content
            };

            db.Messages.Add(message);
            await db.SaveChangesAsync();

            return Results.Created($"/messages/{message.Id}", message);
        });

        var message_endpoint = app.MapGroup("/messages").RequireAuthorization();

        message_endpoint.MapGet("/{id:int}", async (int id, AppDbContext db) =>
        {
            var message = await db.Messages.FindAsync(id);
            return message is null ? Results.NotFound() : Results.Ok(message);
        });

        message_endpoint.MapPut("/{id:int}", async (int id, UpdateMessageRequest req, AppDbContext db) =>
        {
            var message = await db.Messages.FindAsync(id);
            if (message is null) return Results.NotFound();

            message.Content = req.Content;

            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        message_endpoint.MapDelete("/{id:int}", async (int id, AppDbContext db) =>
        {
            var message = await db.Messages.FindAsync(id);
            if (message is null) return Results.NotFound();

            db.Messages.Remove(message);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }
}
