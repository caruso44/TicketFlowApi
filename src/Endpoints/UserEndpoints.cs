using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TicketAPI.Auth;
using TicketAPI.Data;
using TicketAPI.Dtos;
using TicketAPI.Model;

namespace TicketAPI.Endpoints;

public static class UserEndpoints
{
    public static void MapUserEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/users").RequireAuthorization();

        g.MapGet("/", async (ClaimsPrincipal principal, AppDbContext db) =>
        {
            var me = await db.GetCurrentUserAsync(principal);
            if (me is null) return Results.Forbid();

            return Results.Ok(await db.Users.VisibleTo(me).ToListAsync());
        });

        g.MapGet("/{id:int}", async (int id, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var me = await db.GetCurrentUserAsync(principal);
            if (me is null) return Results.Forbid();

            var user = await db.Users.VisibleTo(me).FirstOrDefaultAsync(u => u.Id == id);
            return user is null ? Results.NotFound() : Results.Ok(user);
        });

        var bcryptCost = app.Configuration.GetValue<int>("Auth:BcryptCost");

        g.MapPost("/", async (CreateUserRequest req, AppDbContext db) =>
        {
            if (await db.Users.AnyAsync(u => u.Email == req.Email))
                return Results.Conflict($"Já existe um usuário com o e-mail {req.Email}.");

            var user = new User
            {
                Name = req.Name,
                Email = req.Email,
                IsAdmin = req.IsAdmin,
                PasswordHash = string.IsNullOrEmpty(req.Password)
                    ? null
                    : BCrypt.Net.BCrypt.HashPassword(req.Password, bcryptCost)
            };

            db.Users.Add(user);
            await db.SaveChangesAsync();

            return Results.Created($"/users/{user.Id}", user);
        }).RequireAdmin();

        g.MapPut("/{id:int}", async (int id, UpdateUserRequest req, AppDbContext db) =>
        {
            var user = await db.Users.FindAsync(id);
            if (user is null) return Results.NotFound();

            if (await db.Users.AnyAsync(u => u.Email == req.Email && u.Id != id))
                return Results.Conflict($"Já existe um usuário com o e-mail {req.Email}.");

            user.Name = req.Name;
            user.Email = req.Email;

            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAdmin();

        g.MapPut("/{id:int}/organization", async (int id, AssignOrganizationRequest req, AppDbContext db) =>
        {
            var user = await db.Users.FindAsync(id);
            if (user is null) return Results.NotFound();

            if (req.OrganizationId is int orgId && !await db.Organizations.AnyAsync(o => o.Id == orgId))
                return Results.BadRequest($"Organização {orgId} não existe.");

            user.OrganizationId = req.OrganizationId;

            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAdmin();

        g.MapDelete("/{id:int}", async (int id, AppDbContext db) =>
        {
            var user = await db.Users.FindAsync(id);
            if (user is null) return Results.NotFound();

            db.Users.Remove(user);
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAdmin();
    }
}
