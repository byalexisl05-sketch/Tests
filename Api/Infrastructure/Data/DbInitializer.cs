using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Bogus;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Api.Infrastructure.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<ApplicationDbContext>>();

        try
        {
            // Crea la base de datos si no existe y aplica el esquema
            await context.Database.EnsureCreatedAsync();

            if (!await context.Users.AnyAsync())
            {
                logger.LogInformation(
                    "Iniciando la generación de datos de prueba (seeding) con Bogus..."
                );

                // Configurar Faker para generar usuarios del dominio usando Vogen Email
                var userFaker = new Faker<User>().CustomInstantiator(f => new User(
                    Guid.NewGuid(),
                    f.Name.FirstName(),
                    f.Name.LastName(),
                    Email.From(f.Internet.Email(f.Name.FirstName(), f.Name.LastName()))
                ));

                var seedUsers = userFaker.Generate(15);

                context.Users.AddRange(seedUsers);
                await context.SaveChangesAsync();

                logger.LogInformation(
                    "Se han generado {Count} usuarios de prueba con éxito.",
                    seedUsers.Count
                );
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ocurrió un error al inicializar y sembrar la base de datos.");
        }
    }
}
