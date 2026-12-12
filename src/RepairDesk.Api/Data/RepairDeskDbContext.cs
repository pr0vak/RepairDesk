using RepairDesk.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace RepairDesk.Api.Data;

public class RepairDeskDbContext(DbContextOptions<RepairDeskDbContext> options) : DbContext(options)
{
    public DbSet<User> Users { get; set; }
    public DbSet<Ticket> Tickets { get; set; }
    public DbSet<TicketHistoryEntry> TicketHistoryEntries { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>()
            .HasIndex(user => user.Login)
            .IsUnique();

        modelBuilder.Entity<Ticket>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(ticket => ticket.ClientId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<TicketHistoryEntry>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(ticketHistoryEntry => ticketHistoryEntry.ActorId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Ticket>()
            .Property(ticket => ticket.DeviceModel)
            .HasMaxLength(120);

        modelBuilder.Entity<Ticket>()
            .Property(ticket => ticket.Problem)
            .HasMaxLength(2000);

        modelBuilder.Entity<Ticket>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(ticket => ticket.MasterId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Ticket>()
            .Property(ticket => ticket.Result)
            .HasMaxLength(2000);

        modelBuilder.Entity<Ticket>()
            .Property(ticket => ticket.Status)
            .IsConcurrencyToken();
    }
}
