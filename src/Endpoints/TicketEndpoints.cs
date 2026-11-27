using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TicketAPI.Auth;
using TicketAPI.Data;
using TicketAPI.Dtos;
using TicketAPI.Model;

namespace TicketAPI.Endpoints;

public static class TicketEndpoints
{
    public static void MapTicketEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/tickets").RequireAuthorization();

        g.MapGet("/", async (ClaimsPrincipal principal, AppDbContext db) =>
        {
            var me = await db.GetCurrentUserAsync(principal);
            if (me is null) return Results.Forbid();

            return Results.Ok(await db.Tickets.VisibleTo(me).ToListAsync());
        });

        g.MapGet("/{id:int}", async (int id, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var me = await db.GetCurrentUserAsync(principal);
            if (me is null) return Results.Forbid();

            var ticket = await db.Tickets.VisibleTo(me).FirstOrDefaultAsync(t => t.Id == id);
            return ticket is null ? Results.NotFound() : Results.Ok(ticket);
        });

        g.MapPost("/", async (CreateTicketRequest req, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var me = await db.GetCurrentUserAsync(principal);
            if (me is null) return Results.Forbid();

            if (me.OrganizationId is not int tenantId)
                return Results.BadRequest("Usuário não está associado a nenhuma organização.");

            var ticket = new Ticket
            {
                Title = req.Title,
                Subject = req.Subject,
                UserId = me.Id,
                TenantId = tenantId
            };

            db.Tickets.Add(ticket);
            await db.SaveChangesAsync();

            return Results.Created($"/tickets/{ticket.Id}", ticket);   // 201
        });

        g.MapPut("/{id:int}", async (int id, UpdateTicketRequest req, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var me = await db.GetCurrentUserAsync(principal);
            if (me is null) return Results.Forbid();

            var ticket = await db.Tickets.VisibleTo(me).FirstOrDefaultAsync(t => t.Id == id);
            if (ticket is null) return Results.NotFound();

            ticket.Title = req.Title;
            ticket.Subject = req.Subject;
            ticket.Status = req.Status;
            ticket.UpdatedAt = DateTime.UtcNow;

            await db.SaveChangesAsync();
            return Results.NoContent();      // 204
        });

        g.MapDelete("/{id:int}", async (int id, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var me = await db.GetCurrentUserAsync(principal);
            if (me is null) return Results.Forbid();

            var ticket = await db.Tickets.VisibleTo(me).FirstOrDefaultAsync(t => t.Id == id);
            if (ticket is null) return Results.NotFound();

            db.Tickets.Remove(ticket);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }
}
