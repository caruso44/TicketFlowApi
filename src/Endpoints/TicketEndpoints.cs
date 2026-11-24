using Microsoft.EntityFrameworkCore;
using TicketAPI.Data;
using TicketAPI.Dtos;
using TicketAPI.Model;

namespace TicketAPI.Endpoints;

public static class TicketEndpoints
{
    public static void MapTicketEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/tickets").RequireAuthorization();

        g.MapGet("/", async (AppDbContext db) =>
            Results.Ok(await db.Tickets.ToListAsync()));

        g.MapGet("/{id:int}", async (int id, AppDbContext db) =>
        {
            var ticket = await db.Tickets.FindAsync(id);
            return ticket is null ? Results.NotFound() : Results.Ok(ticket);
        });

        g.MapPost("/", async (CreateTicketRequest req, AppDbContext db) =>
        {
            if (!await db.Users.AnyAsync(u => u.Id == req.UserId))
                return Results.BadRequest($"Usuário {req.UserId} não existe.");

            var ticket = new Ticket
            {
                Title = req.Title,
                Subject = req.Subject,
                UserId = req.UserId
            };

            db.Tickets.Add(ticket);
            await db.SaveChangesAsync();

            return Results.Created($"/tickets/{ticket.Id}", ticket);   // 201
        });

        g.MapPut("/{id:int}", async (int id, UpdateTicketRequest req, AppDbContext db) =>
        {
            var ticket = await db.Tickets.FindAsync(id);
            if (ticket is null) return Results.NotFound();

            ticket.Title = req.Title;
            ticket.Subject = req.Subject;
            ticket.Status = req.Status;
            ticket.UpdatedAt = DateTime.UtcNow;

            await db.SaveChangesAsync();
            return Results.NoContent();      // 204
        });

        g.MapDelete("/{id:int}", async (int id, AppDbContext db) =>
        {
            var ticket = await db.Tickets.FindAsync(id);
            if (ticket is null) return Results.NotFound();

            db.Tickets.Remove(ticket);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }
}
