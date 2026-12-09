using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RepairDesk.Api.Models;

namespace RepairDesk.Api.Data;

public class DemoUserSeeder(RepairDeskDbContext db, IConfiguration configuration,
    IPasswordHasher<User> passwordHasher)
{
    public async Task SeedAsync()
    {
        if (await db.Users.AnyAsync(u => u.Login == "anna"))
        {
            return;
        }

        var password = configuration["DemoUsers:Anna:Password"];

        if (string.IsNullOrEmpty(password))
        {
            throw new InvalidOperationException("Не задан пароль в секции DemoUsers:Anna:Password.");
        }

        var anna = new User
        {
            Login = "anna",
            FirstName = "Анна",
            PasswordHash = string.Empty,
            Role = UserRole.Client
        };

        anna.PasswordHash = passwordHasher.HashPassword(anna, password);

        db.Users.Add(anna);
        await db.SaveChangesAsync();
    }
}
