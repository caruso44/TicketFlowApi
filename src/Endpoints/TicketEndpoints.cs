using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TicketAPI.Auth;
using TicketAPI.Data;
using TicketAPI.Dtos;
using TicketAPI.Model;
using TicketAPI.Queue;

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

        g.MapPost("/", async (CreateTicketRequest req, [FromHeader(Name = "Idempotency-Key")] string? key,
            HttpResponse response, ClaimsPrincipal principal, AppDbContext db, TicketQueue queue) =>
        {
            var me = await db.GetCurrentUserAsync(principal);
            if (me is null) return Results.Forbid();

            if (me.OrganizationId is not int tenantId)
                return Results.BadRequest("Usuário não está associado a nenhuma organização.");

            if (string.IsNullOrWhiteSpace(key))
                return Results.BadRequest("Header Idempotency-Key é obrigatório.");
            if (key.Length > 100)
                return Results.BadRequest("Idempotency-Key deve ter no máximo 100 caracteres.");

            // Retry of a request that was already processed: return the ticket instead of queueing again.
            var existing = await db.Tickets.AsNoTracking()
                .FirstOrDefaultAsync(t => t.TenantId == tenantId && t.IdempotencyKey == key);
            if (existing is not null) return Results.Ok(existing);

            var job = new TicketJob(key, req.Title, req.Subject, me.Id, tenantId, DateTime.UtcNow);
            if (!queue.TryEnqueue(job))
            {
                response.Headers.RetryAfter = "1";
                return Results.Problem("Fila de chamados cheia, tente novamente.", statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            return Results.Accepted(value: new { idempotencyKey = key, status = "queued" });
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
