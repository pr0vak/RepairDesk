using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RepairDesk.Api.Data;
using System.Security.Cryptography;

namespace RepairDesk.Api.IntegrationTests.Infrastructure;

public class RepairDeskWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18")
            .WithDatabase("repairdesk_tests")
            .Build();

    private readonly string _jwtSigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public RepairDeskWebApplicationFactory()
    {
        ClientOptions.BaseAddress = new Uri("https://localhost");
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(configuration =>
        {
            configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    [HostDefaults.EnvironmentKey] = "Testing",
                    ["ConnectionStrings:RepairDesk"] = _postgres.GetConnectionString(),
                    ["Jwt:SigningKey"] = _jwtSigningKey,
                    ["DemoUsers:Anna:Password"] = TestUsers.AnnaPassword,
                    ["DemoUsers:Dmitry:Password"] = TestUsers.DmitryPassword,
                    ["DemoUsers:Ivan:Password"] = TestUsers.IvanPassword,
                    ["DemoUsers:Olga:Password"] = TestUsers.OlgaPassword
                }
            );
        });

        return base.CreateHost(builder);
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        await using var scope = Services.CreateAsyncScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<RepairDeskDbContext>();

        await dbContext.Database.MigrateAsync();

        var seeder = scope.ServiceProvider.GetRequiredService<DemoUserSeeder>();

        await seeder.SeedAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}