using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TicketAPI.Data;
using TicketAPI.Model;

namespace TicketAPI.Auth;

public static class VerificationCode
{
    public static string Generate() =>
        Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    public static async Task<string> IssueEmailTokenAsync(this AppDbContext db, string email, TimeSpan validity)
    {
        var now = DateTime.UtcNow;
        var previous = await db.EmailTokens
            .Where(t => t.Email == email && t.UsedAt == null)
            .ToListAsync();
        foreach (var t in previous) t.UsedAt = now;

        var code = Generate();
        db.EmailTokens.Add(new EmailToken
        {
            Email = email,
            TokenHash = Hash(code),
            CreatedAt = now,
            ExpiresAt = now.Add(validity)
        });
        return code;
    }

    public static async Task<List<EmailToken>?> ConsumeEmailTokenAsync(this AppDbContext db, string email, string code)
    {
        var now = DateTime.UtcNow;
        var hash = Hash(code);
        var pending = await db.EmailTokens
            .Where(t => t.Email == email && t.UsedAt == null)
            .ToListAsync();

        if (!pending.Any(t => t.TokenHash == hash && t.ExpiresAt > now))
            return null;

        foreach (var t in pending) t.UsedAt = now;
        return pending;
    }
}
