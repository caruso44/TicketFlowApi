using Microsoft.EntityFrameworkCore;
using TicketAPI.Model;

namespace TicketAPI.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Login> Logins => Set<Login>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>()
            .HasOne<Organization>()
            .WithMany()
            .HasForeignKey(u => u.OrganizationId);
        modelBuilder.Entity<Ticket>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(t => t.UserId);
        modelBuilder.Entity<Message>()
            .HasOne<Ticket>()
            .WithMany()
            .HasForeignKey(m => m.TicketId);
        modelBuilder.Entity<Message>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(m => m.AuthorId);
    }

};


