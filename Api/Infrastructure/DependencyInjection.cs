using Api.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // En .NET Aspire, la cadena de conexión se pasa con la clave asignada en el AppHost ("bd")
        var connectionString =
            configuration.GetConnectionString("bd")
            ?? configuration.GetConnectionString("DefaultConnection")
            ?? "Server=(localdb)\\mssqllocaldb;Database=CleanApiDb;Trusted_Connection=True;MultipleActiveResultSets=true";

        var provider = configuration["DatabaseProvider"]?.ToLowerInvariant() ?? "sqlserver";

        services.AddDbContext<ApplicationDbContext>(options =>
        {
            if (provider == "sqlite")
            {
                options.UseSqlite(connectionString);
            }
            else
            {
                options.UseSqlServer(connectionString);
            }
        });

        return services;
    }
}
