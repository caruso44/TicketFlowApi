using Microsoft.EntityFrameworkCore;
using TicketAPI.Data;
using TicketAPI.Dtos;
using TicketAPI.Model;

namespace TicketAPI.Endpoints;

public static class UserEndpoints
{
    public static void MapUserEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/users").RequireAuthorization();

        g.MapGet("/", async (AppDbContext db) =>
            Results.Ok(await db.Users.ToListAsync()));

        g.MapGet("/{id:int}", async (int id, AppDbContext db) =>
        {
            var user = await db.Users.FindAsync(id);
            return user is null ? Results.NotFound() : Results.Ok(user);
        });

        g.MapPost("/", async (CreateUserRequest req, AppDbContext db) =>
        {
            if (!await db.Organizations.AnyAsync(o => o.Id == req.OrganizationId))
                return Results.BadRequest($"Organização {req.OrganizationId} não existe.");

            var user = new User
            {
                Name = req.Name,
                Email = req.Email,
                OrganizationId = req.OrganizationId
            };

            db.Users.Add(user);
            await db.SaveChangesAsync();

            return Results.Created($"/users/{user.Id}", user);
        });

        g.MapPut("/{id:int}", async (int id, UpdateUserRequest req, AppDbContext db) =>
        {
            var user = await db.Users.FindAsync(id);
            if (user is null) return Results.NotFound();

            if (!await db.Organizations.AnyAsync(o => o.Id == req.OrganizationId))
                return Results.BadRequest($"Organização {req.OrganizationId} não existe.");

            user.Name = req.Name;
            user.Email = req.Email;
            user.OrganizationId = req.OrganizationId;

            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        g.MapDelete("/{id:int}", async (int id, AppDbContext db) =>
        {
            var user = await db.Users.FindAsync(id);
            if (user is null) return Results.NotFound();

            db.Users.Remove(user);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }
}
