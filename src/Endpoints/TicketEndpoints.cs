using Microsoft.EntityFrameworkCore;
using TicketAPI.Data;
using TicketAPI.Dtos;
using TicketAPI.Model;

namespace TicketAPI.Endpoints;

public static class TicketEndpoints
{
    public static void MapTicketEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/tickets");

        // ── LISTAR ── GET /tickets
        g.MapGet("/", async (AppDbContext db) =>
            Results.Ok(await db.Tickets.ToListAsync()));

        // ── BUSCAR ── GET /tickets/5
        g.MapGet("/{id:int}", async (int id, AppDbContext db) =>
        {
            var ticket = await db.Tickets.FindAsync(id);
            return ticket is null ? Results.NotFound() : Results.Ok(ticket);
        });

        // ── CRIAR ── POST /tickets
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

            db.Tickets.Add(ticket);          // marca para inserir (ainda não foi ao banco)
            await db.SaveChangesAsync();     // executa o INSERT; o Id é preenchido aqui

            return Results.Created($"/tickets/{ticket.Id}", ticket);   // 201
        });

        // ── EDITAR ── PUT /tickets/5
        g.MapPut("/{id:int}", async (int id, UpdateTicketRequest req, AppDbContext db) =>
        {
            var ticket = await db.Tickets.FindAsync(id);
            if (ticket is null) return Results.NotFound();

            ticket.Title = req.Title;        // só altera o objeto...
            ticket.Subject = req.Subject;
            ticket.Status = req.Status;
            ticket.UpdatedAt = DateTime.UtcNow;

            await db.SaveChangesAsync();     // ...e o EF detecta a mudança e gera o UPDATE
            return Results.NoContent();      // 204
        });

        // ── APAGAR ── DELETE /tickets/5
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
