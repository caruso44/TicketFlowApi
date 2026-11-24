using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TicketAPI.Data;
using TicketAPI.Dtos;
using TicketAPI.Model;

namespace TicketAPI.Endpoints;

public static class LoginEndpoints
{
    public static void MapLoginEndpoints(this WebApplication app)
    {
        var bcryptCost = app.Configuration.GetValue<int>("Auth:BcryptCost");
        var jwt_secret = app.Configuration.GetValue<string>("Jwt:Secret") ?? throw new InvalidOperationException("Jwt:Secret não configurado.");
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt_secret));
        app.MapPost("/Register", async (CreateLoginRequest req, AppDbContext db) =>
        {
            if (await db.Logins.AnyAsync(l => l.Email == req.Email))
                return Results.Conflict("E-mail já cadastrado.");
            var hash = BCrypt.Net.BCrypt.HashPassword(req.Password, bcryptCost);
            var login = new Login
            {
                Name = req.Name,
                Email = req.Email,
                Password = hash
            };
            db.Logins.Add(login);
            await db.SaveChangesAsync();

            return Results.Ok(new { login.Name, login.Email });
        });
        app.MapPost("/Login", async (LoginRequest req, AppDbContext db) =>
        {
            var login = await db.Logins.FirstOrDefaultAsync(l => l.Email == req.Email);
            if(login is null || !BCrypt.Net.BCrypt.Verify(req.Password, login.Password))
            {
                return Results.Unauthorized();
            }
            var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
            var expires = DateTime.UtcNow.AddMinutes(15);
            var token = new JwtSecurityToken(
                claims: [ new Claim(JwtRegisteredClaimNames.Sub, login.Email) ],
                expires: expires,
                signingCredentials: credentials);

            var accessToken = new JwtSecurityTokenHandler().WriteToken(token);

            return Results.Ok(new
            {
                accessToken,
                expiresAt = expires
            });
        });
        app.MapPost("/UpdateLogin", async (UpdateLoginRequest req, AppDbContext db) =>
        {
            var login = await db.Logins.FirstOrDefaultAsync(l => l.Email == req.Email);
            if(login is null || !BCrypt.Net.BCrypt.Verify(req.OldPassword, login.Password))
            {
                return Results.Unauthorized();
            }
            var hash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword, bcryptCost);
            login.Password = hash;
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
        
        
    }
}