using Microsoft.EntityFrameworkCore;
using TicketAPI.Model;

namespace TicketAPI.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<EmailToken> EmailTokens => Set<EmailToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>()
            .HasOne<Organization>()
            .WithMany()
            .HasForeignKey(u => u.OrganizationId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<Ticket>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(t => t.UserId);
        modelBuilder.Entity<Ticket>()
            .HasIndex(t => new { t.TenantId, t.IdempotencyKey })
            .IsUnique();
        modelBuilder.Entity<Ticket>()
            .HasOne<Organization>()
            .WithMany()
            .HasForeignKey(t => t.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Message>()
            .HasOne<Ticket>()
            .WithMany()
            .HasForeignKey(m => m.TicketId);
        modelBuilder.Entity<Message>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(m => m.AuthorId);
        modelBuilder.Entity<Message>()
            .HasOne<Organization>()
            .WithMany()
            .HasForeignKey(m => m.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<EmailToken>()
            .HasIndex(t => new { t.Email, t.TokenHash });
    }
}
