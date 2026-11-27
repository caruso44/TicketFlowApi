using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TicketAPI.Auth;
using TicketAPI.Configuration;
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

        app.MapPost("/SendCode", async (SendCodeRequest req, AppDbContext db, IEmailService email,
            IOptions<EmailSettings> emailSettings, ILogger<EmailService> logger) =>
        {
            if (string.IsNullOrWhiteSpace(req.Email))
                return Results.BadRequest("E-mail obrigatório.");

            var active = await db.Users.AnyAsync(u => u.Email == req.Email && u.PasswordHash != null);
            var cooldown = DateTime.UtcNow.AddSeconds(-60);
            var recentlySent = await db.EmailTokens.AnyAsync(t => t.Email == req.Email && t.CreatedAt > cooldown);

            if (!active && !recentlySent)
            {
                var code = await db.IssueEmailTokenAsync(req.Email,
                    TimeSpan.FromHours(emailSettings.Value.TokenExpirationHours));
                await db.SaveChangesAsync();
                try
                {
                    await email.EnviarConfirmacaoAsync(req.Email, code);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Falha ao enviar código de confirmação");
                    return Results.Problem("Não foi possível enviar o e-mail.", statusCode: StatusCodes.Status503ServiceUnavailable);
                }
            }

            return Results.Accepted();
        }).RequireRateLimiting("ratelimit");

        app.MapPost("/Register", async (CreateLoginRequest req, AppDbContext db) =>
        {
            if (string.IsNullOrEmpty(req.Token))
                return Results.BadRequest("Código de confirmação obrigatório.");

            var existing = await db.Users.FirstOrDefaultAsync(u => u.Email == req.Email);
            if (existing?.PasswordHash is not null)
                return Results.Conflict("E-mail já cadastrado.");

            if (await db.ConsumeEmailTokenAsync(req.Email, req.Token) is null)
                return Results.BadRequest("Código inválido ou expirado.");

            var user = existing ?? db.Users.Add(new User { Name = req.Name, Email = req.Email }).Entity;
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password, bcryptCost);
            await db.SaveChangesAsync();

            return Results.Ok(new { user.Name, user.Email });
        }).RequireRateLimiting("ratelimit");

        app.MapPost("/Login", async (LoginRequest req, AppDbContext db) =>
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Email == req.Email);
            if (user?.PasswordHash is null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            {
                return Results.Unauthorized();
            }
            var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
            var expires = DateTime.UtcNow.AddMinutes(15);
            var token = new JwtSecurityToken(
                claims:
                [
                    new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                    new Claim(JwtRegisteredClaimNames.Email, user.Email)
                ],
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
            var user = await db.Users.FirstOrDefaultAsync(u => u.Email == req.Email);
            if (user?.PasswordHash is null || !BCrypt.Net.BCrypt.Verify(req.OldPassword, user.PasswordHash))
            {
                return Results.Unauthorized();
            }
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword, bcryptCost);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }
}
