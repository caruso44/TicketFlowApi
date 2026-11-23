using Microsoft.EntityFrameworkCore;
using TicketAPI.Data;
using TicketAPI.Dtos;
using TicketAPI.Model;

namespace TicketAPI.Endpoints;

public static class OrganizationEndpoints
{
    public static void MapOrganizationEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/organizations");

        // ── LISTAR ── GET /organizations
        g.MapGet("/", async (AppDbContext db) =>
            Results.Ok(await db.Organizations.ToListAsync()));

        // ── BUSCAR ── GET /organizations/5
        g.MapGet("/{id:int}", async (int id, AppDbContext db) =>
        {
            var org = await db.Organizations.FindAsync(id);
            return org is null ? Results.NotFound() : Results.Ok(org);
        });

        // ── CRIAR ── POST /organizations
        g.MapPost("/", async (CreateOrganizationRequest req, AppDbContext db) =>
        {
            var org = new Organization { Name = req.Name };

            db.Organizations.Add(org);
            await db.SaveChangesAsync();

            return Results.Created($"/organizations/{org.Id}", org);
        });

        // ── EDITAR ── PUT /organizations/5
        g.MapPut("/{id:int}", async (int id, UpdateOrganizationRequest req, AppDbContext db) =>
        {
            var org = await db.Organizations.FindAsync(id);
            if (org is null) return Results.NotFound();

            org.Name = req.Name;

            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // ── APAGAR ── DELETE /organizations/5
        g.MapDelete("/{id:int}", async (int id, AppDbContext db) =>
        {
            var org = await db.Organizations.FindAsync(id);
            if (org is null) return Results.NotFound();

            db.Organizations.Remove(org);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }
}
