# Guía de Clean Architecture (Single-Project + Vertical Slice + CQRS)

Esta guía detalla las instrucciones para estructurar un proyecto de ASP.NET Core API utilizando una arquitectura limpia simplificada en **un solo proyecto físico**. Combinamos las bondades de **Clean Architecture** (aislamiento del dominio e inversión de dependencia) con **Vertical Slice Architecture / CQRS** (alta cohesión por funcionalidad) para lograr un sistema altamente mantenible, escalable y libre de sobre-ingeniería de múltiples proyectos `.csproj`.

---

## 📐 Conceptos de Diseño

En lugar de separar la solución en múltiples proyectos (`.Core`, `.Application`, `.Infrastructure`, `.Api`), organizamos todo dentro del proyecto único **Api** utilizando espacios de nombres (namespaces) y carpetas bien delimitadas:

```
Features[Capilla de Features / Vertical Slices] --> Domain[Capilla de Dominio]
Infrastructure[Infraestructura] --> Domain
Infrastructure --> Features
ApiBootstrap[Program.cs / Endpoints] --> Features
ApiBootstrap --> Infrastructure
```

*   **Dominio (Domain)**: El núcleo del negocio. No depende de nada (cero referencias a otras carpetas o paquetes externos de BD/API). Contiene Entidades, Objetos de Valor (Value Objects), Eventos de Dominio y Excepciones.
*   **Características (Features / Aplicación)**: Aquí implementamos CQRS (Commands, Queries, Handlers). Cada feature representa un caso de uso vertical (Vertical Slice). Si cambia una funcionalidad de "Crear Producto", solo modificamos la carpeta de esa feature.
*   **Infraestructura (Infrastructure)**: Implementa las interfaces del dominio o características utilizando tecnologías externas (EF Core, Dapper, SMTP, APIs de terceros, etc.).

---

## 📂 Estructura de Directorios Propuesta

A continuación se muestra cómo estructurar la carpeta `Api`:

```text
Api/
│
├── Domain/                     # NÚCLEO: Lógica y Reglas de Negocio (Sin dependencias externas)
│   ├── Common/                 # Clases base (Entity, ValueObject, DomainEvent)
│   ├── Entities/               # Entidades de negocio (ej. Product, User)
│   ├── ValueObjects/           # Objetos de valor inmutables (ej. Money, Email, Address)
│   ├── Exceptions/             # Excepciones de negocio específicas
│   └── Repositories/           # Contratos de persistencia (ej. IProductRepository)
│
├── Features/                   # APLICACIÓN: Vertical Slices organizados por Dominio/Funcionalidad
│   └── Products/               # Módulo de Productos
│       ├── CreateProduct/      # Caso de Uso: Crear Producto (Command + Handler + Endpoint)
│       │   ├── CreateProduct.cs          # Archivo unificado o dividido (Command, Handler, Validator)
│       │   └── CreateProductEndpoint.cs  # Definición de Endpoint (Minimal APIs o Controller)
│       ├── GetProduct/         # Caso de Uso: Obtener Producto (Query + Handler + Endpoint)
│       │   ├── GetProduct.cs
│       │   └── GetProductEndpoint.cs
│       └── Common/             # DTOs y Mappers específicos de este conjunto de features
│
├── Infrastructure/             # DETALLES: Implementaciones de tecnología y servicios externos
│   ├── Data/                   # Persistencia de Datos
│   │   ├── ApplicationDbContext.cs
│   │   ├── Migrations/         # Migraciones de EF Core
│   │   └── Repositories/       # Implementaciones concretas de interfaces de repositorios
│   ├── Services/               # Clientes de APIs externas, Email, JWT, etc.
│   └── DependencyInjection.cs  # Métodos de extensión para registrar servicios de infraestructura
│
├── Program.cs                  # Configuración y bootstrapping del API
└── appsettings.json
```

---

## 📦 Paquetes NuGet Recomendados

Para dar soporte a esta arquitectura dentro del proyecto `Api.csproj`, se sugiere instalar los siguientes paquetes:

```bash
# Para CQRS y envío de comandos/queries en memoria
dotnet add package MediatR

# Para validación declarativa de datos de entrada
dotnet add package FluentValidation.DependencyInjectionExtensions

# Para mapear automáticamente entre entidades y DTOs (Opcional, se puede hacer manual)
dotnet add package Mapster

# Para acceso a base de datos mediante Entity Framework Core
dotnet add package Microsoft.EntityFrameworkCore.SqlServer
dotnet add package Microsoft.EntityFrameworkCore.Design

# Para registrar endpoints de Minimal APIs de manera limpia y modular (Opcional)
dotnet add package Carter
```

---

## 💻 Ejemplos de Implementación de Código

A continuación se presentan los ejemplos de código base para implementar esta estructura.

### 1. Capa de Dominio (Domain)

El dominio contiene reglas inmutables y debe estar libre de dependencias de bases de datos o frameworks externos.

#### Entidad Base (`Domain/Common/Entity.cs`)
Para mantener el código reutilizable, todas las entidades heredan de esta clase base que encapsula el identificador único (`Id`) y campos comunes como la fecha de creación.

```csharp
namespace Api.Domain.Common;

public abstract class Entity
{
    public Guid Id { get; protected set; }
    public DateTime CreatedAt { get; protected set; } = DateTime.UtcNow;
}
```

#### Objetos de Valor con Vogen (`Domain/ValueObjects/`)
Los objetos de valor se modelan utilizando la librería **Vogen**, la cual genera mediante Source Generators la estructura inmutable óptima para cada tipo y maneja la validación de manera nativa sin necesidad de código repetitivo de comparación.

##### Correo Electrónico (`Email.cs`)
```csharp
using Vogen;

namespace Api.Domain.ValueObjects;

[ValueObject<string>(conversions: Conversions.EfCoreValueConverter)]
public partial struct Email
{
    private static Validation Validate(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Validation.Invalid("El correo electrónico no puede estar vacío.");

        if (!value.Contains("@") || !value.Contains("."))
            return Validation.Invalid("El correo electrónico no tiene un formato válido.");

        return Validation.Ok;
    }
}
```

##### Precio (`Price.cs`)
```csharp
using Vogen;

namespace Api.Domain.ValueObjects;

[ValueObject<decimal>(conversions: Conversions.EfCoreValueConverter)]
public partial struct Price
{
    private static Validation Validate(decimal value)
    {
        if (value < 0)
            return Validation.Invalid("El precio no puede ser negativo.");

        return Validation.Ok;
    }
}
```

#### Entidades de Dominio (Domain/Entities/)
Las entidades de dominio heredan de la clase reutilizable `Entity` y consumen los tipos fuertemente tipados provistos por Vogen.

##### Producto (`Product.cs`)
```csharp
using Api.Domain.Common;
using Api.Domain.ValueObjects;

namespace Api.Domain.Entities;

public class Product : Entity
{
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public Price Price { get; private set; }

    private Product() { }

    public Product(Guid id, string name, string description, Price price)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("El nombre del producto es requerido.");

        Id = id;
        Name = name;
        Description = description;
        Price = price;
        CreatedAt = DateTime.UtcNow;
    }

    public void UpdatePrice(Price newPrice)
    {
        Price = newPrice;
    }
}
```

##### Usuario (`User.cs`)
```csharp
using Api.Domain.Common;
using Api.Domain.ValueObjects;

namespace Api.Domain.Entities;

public class User : Entity
{
    public string FirstName { get; private set; } = string.Empty; // Nombres
    public string LastName { get; private set; } = string.Empty;  // Apellidos
    public Email Email { get; private set; }

    private User() { }

    public User(Guid id, string firstName, string lastName, Email email)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            throw new ArgumentException("El nombre es requerido.", nameof(firstName));

        if (string.IsNullOrWhiteSpace(lastName))
            throw new ArgumentException("El apellido es requerido.", nameof(lastName));

        Id = id;
        FirstName = firstName;
        LastName = lastName;
        Email = email;
        CreatedAt = DateTime.UtcNow;
    }

    public void UpdateProfile(string firstName, string lastName, Email email)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            throw new ArgumentException("El nombre es requerido.", nameof(firstName));

        if (string.IsNullOrWhiteSpace(lastName))
            throw new ArgumentException("El apellido es requerido.", nameof(lastName));

        FirstName = firstName;
        LastName = lastName;
        Email = email;
    }
}
```

---

### 2. Capa de Features (CQRS + Vertical Slice)

Cada caso de uso está autocontenido. En el mismo directorio, o incluso en el mismo archivo (gracias a C# `file` scopes y records), podemos definir el Command, Handler y Validator para evitar saltar entre múltiples carpetas.

#### Caso de Uso: Crear Producto (`Features/Products/CreateProduct/CreateProduct.cs`)

```csharp
using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Api.Infrastructure.Data;
using FluentValidation;
using MediatR;

namespace Api.Features.Products.CreateProduct;

// 1. Comando (Request de MediatR)
public record CreateProductCommand(
    string Name, 
    string Description, 
    decimal PriceAmount) : IRequest<Guid>;

// 2. Validador (FluentValidation)
public class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PriceAmount).GreaterThan(0);
    }
}

// 3. Manejador (Handler de MediatR)
internal sealed class CreateProductCommandHandler : IRequestHandler<CreateProductCommand, Guid>
{
    private readonly ApplicationDbContext _context;

    public CreateProductCommandHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Guid> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var price = Price.From(request.PriceAmount);
        
        var product = new Product(
            Guid.NewGuid(),
            request.Name,
            request.Description,
            price
        );

        _context.Products.Add(product);
        await _context.SaveChangesAsync(cancellationToken);

        return product.Id;
    }
}
```

#### Endpoint (`Features/Products/CreateProduct/CreateProductEndpoint.cs`)
Definición del Endpoint HTTP utilizando Minimal APIs (o si prefieres, un Controller tradicional redirigiendo a MediatR).

```csharp
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Api.Features.Products.CreateProduct;

public static class CreateProductEndpoint
{
    public static void MapCreateProduct(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/products", async (CreateProductCommand command, ISender sender) =>
        {
            var productId = await sender.Send(command);
            return Results.Created($"/api/products/{productId}", new { Id = productId });
        })
        .WithName("CreateProduct")
        .WithTags("Products")
        .Produces<Guid>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest);
    }
}
```

---

### 3. Capa de Infraestructura (Infrastructure)

La infraestructura contiene la conexión a base de datos y la configuración técnica del sistema.

#### Contexto de Base de Datos (`Infrastructure/Data/ApplicationDbContext.cs`)

```csharp
using Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Api.Infrastructure.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
            
            // Configurar el Objeto de Valor como una propiedad incrustada (Owned Entity)
            entity.OwnsOne(e => e.Price, price =>
            {
                price.Property(p => p.Amount)
                    .HasColumnName("PriceAmount")
                    .HasPrecision(18, 2);
                    
                price.Property(p => p.Currency)
                    .HasColumnName("PriceCurrency")
                    .HasMaxLength(3);
            });
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.FirstName).IsRequired().HasMaxLength(100);
            entity.Property(e => e.LastName).IsRequired().HasMaxLength(100);
            
            // Configurar el correo como un Objeto de Valor embebido
            entity.OwnsOne(e => e.Email, email =>
            {
                email.Property(e => e.Value)
                    .HasColumnName("Email")
                    .IsRequired()
                    .HasMaxLength(150);
                
                email.HasIndex(e => e.Value).IsUnique();
            });
        });

        base.OnModelCreating(modelBuilder);
    }
}
```

#### Configuración de Dependencias (`Infrastructure/DependencyInjection.cs`)

```csharp
using Api.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection") 
            ?? "Server=(localdb)\\mssqllocaldb;Database=CleanApiDb;Trusted_Connection=True;MultipleActiveResultSets=true";

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(connectionString));

        return services;
    }
}
```

---

## 🚀 Puesta en Marcha (`Program.cs`)

Para orquestar todo en `Program.cs`:

```csharp
using Api.Infrastructure;
using Api.Features.Products.CreateProduct;
using FluentValidation;
using MediatR;

var builder = WebApplication.CreateBuilder(args);

// 1. Agregar servicios de Infraestructura y Datos
builder.Services.AddInfrastructure(builder.Configuration);

// 2. Registrar MediatR escaneando el ensamblado del proyecto único
builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));

// 3. Registrar FluentValidation para validaciones automáticas
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);

builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// 4. Mapear los Endpoints de los Vertical Slices
app.MapCreateProduct();
// Aquí mapearás el resto de endpoints...

app.Run();
```

---

## 🛠️ Buenas Prácticas a Seguir

1.  **Sin Referencias Cruzadas en Features**: Una feature (por ejemplo, `Products/CreateProduct`) no debe depender o llamar a otra feature (`Users/CreateUser`). Si necesitan compartir lógica, muévela a un servicio compartido en la infraestructura o a clases comunes dentro de `Domain`.
2.  **Validación Temprana**: Valida las solicitudes entrantes (Commands/Queries) en la capa de Features mediante `FluentValidation` antes de que toquen el dominio.
3.  **Mantén el Dominio Puro**: No coloques lógica de acceso a datos, librerías de mapeo JSON o frameworks externos dentro de `Domain`.
4.  **Uso Eficiente de Registros (Records)**: Usa `record` para los Commands y Queries ya que son DTOs inmutables por definición.
