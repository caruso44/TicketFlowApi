using Microsoft.EntityFrameworkCore;
using TicketAPI.Data;
using TicketAPI.Model;

namespace TicketAPI.Cli;

public static class CreateAdminCommand
{
    public static async Task<int> RunAsync(string[] args, AppDbContext db, int bcryptCost)
    {
        var email = GetOption(args, "--email");
        var name = GetOption(args, "--name");
        var password = GetOption(args, "--password");
        var orgArg = GetOption(args, "--org");

        if (string.IsNullOrWhiteSpace(email))
        {
            Console.Error.WriteLine("Uso: create-admin --email <email> [--name <nome>] [--password <senha>] [--org <id>]");
            return 1;
        }

        int? orgId = null;
        if (orgArg is not null)
        {
            if (!int.TryParse(orgArg, out var parsed) || !await db.Organizations.AnyAsync(o => o.Id == parsed))
            {
                Console.Error.WriteLine($"Organização '{orgArg}' não existe.");
                return 1;
            }
            orgId = parsed;
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
        var createdCredentials = false;

        if (user is null)
        {
            user = new User { Email = email, Name = name ?? email };
            db.Users.Add(user);
        }
        else if (name is not null)
        {
            user.Name = name;
        }

        if (user.PasswordHash is null || password is not null)
        {
            password ??= ReadPassword("Senha do admin: ");
            if (string.IsNullOrEmpty(password))
            {
                Console.Error.WriteLine("Senha obrigatória.");
                return 1;
            }
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password, bcryptCost);
            createdCredentials = true;
        }

        user.IsAdmin = true;
        if (orgId is not null) user.OrganizationId = orgId;

        await db.SaveChangesAsync();
        Console.WriteLine($"Admin pronto: {user.Email} (id {user.Id}){(createdCredentials ? ", senha definida" : "")}.");
        return 0;
    }

    static string? GetOption(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    static string ReadPassword(string prompt)
    {
        Console.Write(prompt);
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";

        var chars = new List<char>();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace) { if (chars.Count > 0) chars.RemoveAt(chars.Count - 1); }
            else if (!char.IsControl(key.KeyChar)) chars.Add(key.KeyChar);
        }
        Console.WriteLine();
        return new string(chars.ToArray());
    }
}
