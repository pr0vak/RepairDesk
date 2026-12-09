using RepairDesk.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace RepairDesk.Api.Data;

public class RepairDeskDbContext(DbContextOptions<RepairDeskDbContext> options) : DbContext(options)
{
    public DbSet<User> Users { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>()
            .HasIndex(user => user.Login)
            .IsUnique();
    }
}
