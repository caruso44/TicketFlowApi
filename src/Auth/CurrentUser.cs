using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TicketAPI.Data;
using TicketAPI.Model;

namespace TicketAPI.Auth;

public static class CurrentUser
{
    public static async Task<User?> GetCurrentUserAsync(this AppDbContext db, ClaimsPrincipal principal)
    {
        var sub = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!int.TryParse(sub, out var userId)) return null;
        return await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
    }

    public static IQueryable<Ticket> VisibleTo(this IQueryable<Ticket> query, User user) =>
        user.IsAdmin ? query : query.Where(t => t.TenantId == user.OrganizationId);

    public static IQueryable<Message> VisibleTo(this IQueryable<Message> query, User user) =>
        user.IsAdmin ? query : query.Where(m => m.TenantId == user.OrganizationId);

    public static IQueryable<User> VisibleTo(this IQueryable<User> query, User user) =>
        user.IsAdmin ? query : query.Where(u => u.Id == user.Id || (u.OrganizationId != null && u.OrganizationId == user.OrganizationId));
}
