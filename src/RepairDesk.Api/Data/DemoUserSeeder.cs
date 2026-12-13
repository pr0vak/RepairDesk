using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RepairDesk.Api.Models;

namespace RepairDesk.Api.Data;

public class DemoUserSeeder(RepairDeskDbContext db, IConfiguration configuration,
    IPasswordHasher<User> passwordHasher)
{
    public async Task SeedAsync()
    {
        await SeedUserAsync("anna", "Анна", UserRole.Client, "DemoUsers:Anna:Password");
        await SeedUserAsync("dmitry", "Дмитрий", UserRole.Client, "DemoUsers:Dmitry:Password");
        await SeedUserAsync("ivan", "Иван", UserRole.Master, "DemoUsers:Ivan:Password");
        await SeedUserAsync("olga", "Ольга", UserRole.Master, "DemoUsers:Olga:Password");
    }

    private async Task SeedUserAsync(string login, string firstName, UserRole role, string passwordKey)
    {
        if (await db.Users.AnyAsync(u => u.Login == login))
        {
            return;
        }
        
        var password = configuration[passwordKey];

        if (string.IsNullOrEmpty(password))
        {
            throw new InvalidOperationException($"Не задан пароль для ключа {passwordKey}.");
        }
        
        var user = new User
        {
            Login = login,
            FirstName = firstName,
            PasswordHash = string.Empty,
            Role = role
        };
        
        user.PasswordHash = passwordHasher.HashPassword(user, password);
        
        db.Users.Add(user);
        await db.SaveChangesAsync();
    }
}
