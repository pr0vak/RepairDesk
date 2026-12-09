using Microsoft.EntityFrameworkCore;
using RepairDesk.Api.Data;

namespace RepairDesk.Api.Extensions;

public static class PostgreSqlExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddPostgreSqlDbContext(IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("RepairDesk")
                ?? throw new InvalidOperationException("Не задана строка подключения RepairDesk.");

            services.AddDbContext<RepairDeskDbContext>(options
                => options.UseNpgsql(connectionString));

            return services;
        }
    }
}
