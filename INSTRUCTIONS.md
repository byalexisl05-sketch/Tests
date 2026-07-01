# Guía de Clean Architecture (Single-Project + Vertical Slice + CQRS con Controladores)

Esta guía detalla las instrucciones para estructurar un proyecto de ASP.NET Core API utilizando una arquitectura limpia simplificada en **un solo proyecto físico**. Combinamos las bondades de **Clean Architecture** (aislamiento del dominio e inversión de dependencia) con **Vertical Slice Architecture / CQRS** (alta cohesión por funcionalidad) para lograr un sistema altamente mantenible, escalable y libre de sobre-ingeniería de múltiples proyectos `.csproj`.

En este diseño, la comunicación externa (HTTP) se resuelve mediante **Controladores tradicionales** de ASP.NET Core (`ApiController`), mientras que los componentes internos de cada caso de uso (Command, Query, Handler, Validaciones y DTOs) se agrupan en **un solo archivo por feature** para maximizar la cohesión y claridad de la solución.

---

## 📐 Conceptos de Diseño

En lugar de separar la solución en múltiples proyectos (`.Core`, `.Application`, `.Infrastructure`, `.Api`), organizamos todo dentro del proyecto único **Api** utilizando espacios de nombres (namespaces) y carpetas bien delimitadas:

```
Controllers [Controladores HTTP] --> Features [Vertical Slices] --> Domain [Capilla de Dominio]
Infrastructure [Infraestructura / Datos] --> Domain
Infrastructure --> Features
Program.cs [Orquestador] --> Controllers
Program.cs --> Infrastructure
```

*   **Dominio (Domain)**: El núcleo del negocio. No depende de nada. Contiene Entidades, Objetos de Valor (Value Objects de Vogen), Eventos de Dominio y Excepciones.
*   **Características (Features / Aplicación)**: Aquí implementamos CQRS (Commands, Queries, Handlers, Validaciones y DTOs) en un solo archivo. Si cambia una funcionalidad de "Crear Producto", solo modificamos la carpeta/archivo de esa feature.
*   **Controladores (Controllers)**: Actúan como puntos de entrada HTTP tradicionales (`ApiController`). Reciben las peticiones, las delegan a MediatR (`ISender`) y devuelven respuestas HTTP adecuadas (`Ok`, `Created`, etc.).
*   **Infraestructura (Infrastructure)**: Implementa las interfaces del dominio o características utilizando tecnologías externas (EF Core, Dapper, SMTP, APIs de terceros, etc.).

---

## 📂 Estructura de Directorios Propuesta

A continuación se muestra cómo estructurar la carpeta `Api`:

```text
Api/
│
├── Domain/                     # NÚCLEO: Lógica y Reglas de Negocio (Sin dependencias externas)
│   ├── Common/                 # Clases base (Entity, ValueObject, DomainEvent)
│   │   └── Entity.cs           # Clase abstracta con propiedades comunes (Id, CreatedAt)
│   ├── Entities/               # Entidades de negocio (ej. Product, User)
│   └── ValueObjects/           # Objetos de valor Vogen (ej. Price, Email)
│
├── Features/                   # APLICACIÓN: Vertical Slices organizados por Dominio/Funcionalidad
│   ├── Products/               # Módulo de Productos
│   │   └── CreateProduct/
│   │       └── CreateProduct.cs  # Archivo ÚNICO (Command + Handler + Validator)
│   └── Users/                  # Módulo de Usuarios
│       ├── CreateUser/
│       │   └── CreateUser.cs     # Archivo ÚNICO (Command + Handler + Validator)
│       └── GetUsers/
│           └── GetUsers.cs       # Archivo ÚNICO (Query + Handler + DTOs)
│
├── Controllers/                # API: Controladores HTTP que despachan a MediatR
│   ├── ProductsController.cs   # Acciones para productos
│   └── UsersController.cs      # Acciones para usuarios (listar, crear, etc.)
│
├── Infrastructure/             # DETALLES: Implementaciones de tecnología y servicios externos
│   ├── Data/                   # Persistencia de Datos
│   │   ├── ApplicationDbContext.cs
│   │   ├── DbInitializer.cs    # Inicialización y Sembrado (Seed) con Bogus
│   │   └── Migrations/         # Migraciones de EF Core
│   └── DependencyInjection.cs  # Métodos de extensión para registrar servicios (.NET Aspire)
│
├── Program.cs                  # Configuración y bootstrapping del API
└── appsettings.json
```

---

## 📦 Paquetes NuGet Recomendados

Para dar soporte a esta arquitectura dentro del proyecto `Api.csproj`, se sugieren e instalan los siguientes paquetes:

```bash
# Para CQRS y envío de comandos/queries en memoria
dotnet add package MediatR

# Para validación declarativa de datos de entrada
dotnet add package FluentValidation.DependencyInjectionExtensions

# Para generación automatizada de Objetos de Valor robustos y seguros
dotnet add package Vogen

# Para generación de datos mock realistas (Seeds)
dotnet add package Bogus

# Para acceso a base de datos mediante Entity Framework Core
dotnet add package Microsoft.EntityFrameworkCore.SqlServer
dotnet add package Microsoft.EntityFrameworkCore.Design
```

---

## 💻 Ejemplos de Implementación de Código

A continuación se presentan los ejemplos de código base de la solución actual.

### 1. Capa de Dominio (Domain)

El dominio contiene reglas inmutables y debe estar libre de dependencias de bases de datos o frameworks externos.

#### Entidad Base (`Domain/Common/Entity.cs`)
```csharp
namespace Api.Domain.Common;

public abstract class Entity
{
    public Guid Id { get; protected set; }
    public DateTime CreatedAt { get; protected set; } = DateTime.UtcNow;
    public DateTime? DeletedAt { get; protected set; }  // Soft delete

    public void SoftDelete()
    {
        DeletedAt = DateTime.UtcNow;
    }

    public bool IsDeleted => DeletedAt.HasValue;
}
```

> **Soft Delete**: La propiedad `DeletedAt` permite marcar entidades como eliminadas sin borrarlas realmente de la BD.
> El método `SoftDelete()` establece la marca de tiempo actual.
> La propiedad `IsDeleted` es una utilidad para verificar si una entidad fue eliminada.

#### Objetos de Valor con Vogen (`Domain/ValueObjects/`)
Los objetos de valor son inmutables y se definen por sus atributos.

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

### 2. Capa de Features (CQRS + Vertical Slices en Archivo Único)

Cada caso de uso está autocontenido en un solo archivo que encapsula su Request, su Validator y su Handler.

#### Caso de Uso: Crear Producto (`Features/Products/CreateProduct/CreateProduct.cs`)
```csharp
using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Api.Infrastructure.Data;
using FluentValidation;
using MediatR;

namespace Api.Features.Products.CreateProduct;

public record CreateProductCommand(string Name, string Description, decimal PriceAmount) : IRequest<Guid>;

public class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PriceAmount).GreaterThan(0);
    }
}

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

#### Caso de Uso: Crear Usuario (`Features/Users/CreateUser/CreateUser.cs`)
```csharp
using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Api.Infrastructure.Data;
using FluentValidation;
using MediatR;

namespace Api.Features.Users.CreateUser;

public record CreateUserCommand(string FirstName, string LastName, string Email) : IRequest<Guid>;

public class CreateUserValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
    }
}

internal sealed class CreateUserCommandHandler : IRequestHandler<CreateUserCommand, Guid>
{
    private readonly ApplicationDbContext _context;

    public CreateUserCommandHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Guid> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        var email = Email.From(request.Email);
        var user = new User(Guid.NewGuid(), request.FirstName, request.LastName, email);

        _context.Users.Add(user);
        await _context.SaveChangesAsync(cancellationToken);

        return user.Id;
    }
}
```

#### Caso de Uso: Actualizar Usuario (`Features/Users/UpdateUser/UpdateUser.cs`)
```csharp
using Api.Domain.Entities;
using Api.Domain.ValueObjects;
using Api.Infrastructure.Data;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Users.UpdateUser;

public record UpdateUserCommand(
    Guid Id,
    string FirstName,
    string LastName,
    string Email
) : IRequest<bool>;  // Devuelve true si la actualización fue exitosa, false si no existe el usuario

public class UpdateUserValidator : AbstractValidator<UpdateUserCommand>
{
    public UpdateUserValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("El ID del usuario es requerido.");

        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage("El nombre es requerido.")
            .MaximumLength(100).WithMessage("El nombre no puede exceder 100 caracteres.");

        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage("El apellido es requerido.")
            .MaximumLength(100).WithMessage("El apellido no puede exceder 100 caracteres.");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("El email es requerido.")
            .EmailAddress().WithMessage("El email debe ser válido.");
    }
}

internal sealed class UpdateUserCommandHandler : IRequestHandler<UpdateUserCommand, bool>
{
    private readonly ApplicationDbContext _context;

    public UpdateUserCommandHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);

        if (user is null)
            return false;

        var email = Email.From(request.Email);
        user.UpdateProfile(request.FirstName, request.LastName, email);

        _context.Users.Update(user);
        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }
}
```

#### Caso de Uso: Eliminar Usuario (Soft Delete) (`Features/Users/DeleteUser/DeleteUser.cs`)
```csharp
using Api.Infrastructure.Data;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Users.DeleteUser;

public record DeleteUserCommand(Guid Id) : IRequest<bool>;  // Devuelve true si fue eliminado, false si no existe

public class DeleteUserValidator : AbstractValidator<DeleteUserCommand>
{
    public DeleteUserValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("El ID del usuario es requerido.");
    }
}

internal sealed class DeleteUserCommandHandler : IRequestHandler<DeleteUserCommand, bool>
{
    private readonly ApplicationDbContext _context;

    public DeleteUserCommandHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteUserCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);

        if (user is null || user.DeletedAt.HasValue)
            return false;  // Usuario no existe o ya fue eliminado

        user.SoftDelete();  // Marca como eliminado sin borrar de la BD
        _context.Users.Update(user);
        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }
}
```

#### Caso de Uso: Obtener Usuarios (`Features/Users/GetUsers/GetUsers.cs`)
```csharp
using Api.Domain.Entities;
using Api.Infrastructure.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace Api.Features.Users.GetUsers;

public record PaginatedResult<T>(List<T> Items, int PageNumber, int PageSize, int TotalCount, int TotalPages);

public record GetUsersQuery(
    [Range(1, int.MaxValue, ErrorMessage = "pageNumber debe ser mayor o igual a 1.")]
    int PageNumber = 1,

    [Range(1, 100, ErrorMessage = "pageSize debe ser entre 1 y 100.")]
    int PageSize = 20
) : IRequest<PaginatedResult<UserDto>>;

public record UserDto(Guid Id, string FirstName, string LastName, string Email, DateTime CreatedAt);

internal sealed class GetUsersQueryHandler : IRequestHandler<GetUsersQuery, PaginatedResult<UserDto>>
{
    private readonly ApplicationDbContext _context;

    public GetUsersQueryHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PaginatedResult<UserDto>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        // Filtrar solo usuarios NO eliminados (DeletedAt == null) - Soft Delete
        var query = _context.Users
            .Where(u => u.DeletedAt == null)
            .OrderBy(u => u.CreatedAt);

        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = (int)Math.Ceiling(totalCount / (double)request.PageSize);

        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(u => new UserDto(u.Id, u.FirstName, u.LastName, u.Email.Value, u.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PaginatedResult<UserDto>(items, request.PageNumber, request.PageSize, totalCount, totalPages);
    }
}

// Query para obtener usuario por ID
public record GetUserByIdQuery(Guid Id) : IRequest<UserDto?>;

internal sealed class GetUserByIdQueryHandler : IRequestHandler<GetUserByIdQuery, UserDto?>
{
    private readonly ApplicationDbContext _context;

    public GetUserByIdQueryHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<UserDto?> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
    {
        return await _context.Users
            .Where(u => u.Id == request.Id && u.DeletedAt == null)  // Solo usuarios no eliminados
            .Select(u => new UserDto(u.Id, u.FirstName, u.LastName, u.Email.Value, u.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
```

> **Nota sobre Soft Delete**: Las queries filtran automáticamente por `DeletedAt == null` para excluir usuarios eliminados.

---

### 3. Capa de Controladores (Controllers)

Los controladores exponen las rutas HTTP y delegan la ejecución a MediatR.

#### Productos (`Controllers/ProductsController.cs`)
```csharp
using Api.Features.Products.CreateProduct;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly ISender _sender;

    public ProductsController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateProductCommand command)
    {
        var id = await _sender.Send(command);
        return CreatedAtAction(nameof(Create), new { id }, new { Id = id });
    }
}
```

#### Usuarios (`Controllers/UsersController.cs`)
```csharp
using Api.Features.Users.CreateUser;
using Api.Features.Users.GetUsers;
using Api.Features.Users.UpdateUser;
using Api.Features.Users.DeleteUser;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly ISender _sender;

    public UsersController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateUserCommand command)
    {
        var id = await _sender.Send(command);
        return Created($"/api/users/{id}", new { id });
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] GetUsersQuery query)
    {
        var users = await _sender.Send(query);
        return Ok(users);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var user = await _sender.Send(new GetUserByIdQuery(id));
        return user is null ? NotFound() : Ok(user);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateUserCommand command)
    {
        var updateCommand = command with { Id = id };  // Reemplaza el ID del comando
        var result = await _sender.Send(updateCommand);
        return result ? Ok(new { message = "Usuario actualizado exitosamente" }) : NotFound();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _sender.Send(new DeleteUserCommand(id));
        return result ? Ok(new { message = "Usuario eliminado exitosamente" }) : NotFound();
    }
}
```

> **CRUD Completo**:
> - `POST /api/users` : Crear usuario
> - `GET /api/users` : Listar usuarios (paginado)
> - `GET /api/users/{id}` : Obtener usuario por ID
> - `PUT /api/users/{id}` : Actualizar usuario
> - `DELETE /api/users/{id}` : Eliminar usuario (soft delete)

---

### 4. Capa de Infraestructura (Infrastructure)

La infraestructura contiene la conexión a base de datos, la configuración técnica y procesos técnicos como el sembrado de base de datos.

#### Contexto de Base de Datos (`Infrastructure/Data/ApplicationDbContext.cs`)

### 5. Proyecto de Pruebas Integrado (Api.Tests)

Este proyecto utiliza:

- `NUnit` para los tests.
- `Microsoft.AspNetCore.Mvc.Testing` para crear un host de pruebas de MVC.
- `Respawn` para reiniciar la base de datos entre pruebas.
- `FluentAssertions` para aserciones legibles.

El objetivo es ejecutar pruebas funcionales con:

- una base de datos SQL Server local (`(localdb)\\MSSQLLocalDB`),
- un `WebApplicationFactory<Program>` que arranca el pipeline real de ASP.NET Core,
- `ISender` de MediatR para enviar queries a través del pipeline y no llamar a handlers directamente.

#### Estructura del proyecto de pruebas

- `Api.Tests/Api.Tests.csproj` : referencias al proyecto `Api` y paquetes de pruebas.
- `Api.Tests/CustomWebApplicationFactory.cs` : configura una base de datos de prueba y crea el host de pruebas.
- `Api.Tests/UsersTests.cs` : prueba la creación de usuarios y la consulta paginada a través del pipeline.

#### Flujo de pruebas y reinicio de BD

1. `CustomWebApplicationFactory` configura la cadena de conexión de prueba y reemplaza `ApplicationDbContext`.
2. Al crear el host de pruebas, se asegura que la base de datos exista con `EnsureCreated()`.
3. Cada test llama a `ResetDatabaseAsync()` para limpiar tablas usando `Respawn`.
4. Las pruebas pueden utilizar HTTP y/o `ISender` para verificar el comportamiento real.

> El AppHost `Api.AppHost` ya define un recurso de base de datos `bd` usando `AddSqlServer("bdserver")` y `AddDatabase("bd")`, por lo que la solución visualiza el host de BD separado y la API espera a ese recurso.

### 6. Ejecución de pruebas

Desde la raíz del repositorio:

```powershell
cd C:\Users\User\OneDrive\Desktop\Tests
dotnet test Api.Tests\Api.Tests.csproj
```

Este comando ejecuta todas las pruebas NUnit y reinicia la base de datos de prueba entre cada `SetUp`.

#### Nota

Si quieres adaptar las pruebas para apuntar al AppHost real de Aspire en lugar de `localdb`, basta cambiar `CustomWebApplicationFactory` para configurar la cadena de conexión del recurso `bd` del AppHost y mantener `Respawn` para la limpieza.

#### Fin de la documentación de pruebas

#### Contexto de Base de Datos (`Infrastructure/Data/ApplicationDbContext.cs`)
```csharp
using Api.Domain.Entities;
using Api.Domain.ValueObjects;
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
            
            // Convertidor Vogen Price
            entity.Property(e => e.Price)
                .HasConversion<Price.EfCoreValueConverter>()
                .HasColumnName("Price")
                .HasPrecision(18, 2);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.FirstName).IsRequired().HasMaxLength(100);
            entity.Property(e => e.LastName).IsRequired().HasMaxLength(100);
            
            // Convertidor Vogen Email
            entity.Property(e => e.Email)
                .HasConversion<Email.EfCoreValueConverter>()
                .HasColumnName("Email")
                .IsRequired()
                .HasMaxLength(150);

            entity.HasIndex(e => e.Email).IsUnique();
        });

        base.OnModelCreating(modelBuilder);
    }
}
```

#### Siembra de Datos con Bogus (`Infrastructure/Data/DbInitializer.cs`)
```csharp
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
            await context.Database.EnsureCreatedAsync();

            if (!await context.Users.AnyAsync())
            {
                logger.LogInformation("Iniciando la generación de datos de prueba (seeding) con Bogus...");

                var userFaker = new Faker<User>()
                    .CustomInstantiator(f => new User(
                        Guid.NewGuid(),
                        f.Name.FirstName(),
                        f.Name.LastName(),
                        Email.From(f.Internet.Email(f.Name.FirstName(), f.Name.LastName()))
                    ));

                var seedUsers = userFaker.Generate(15);
                context.Users.AddRange(seedUsers);
                await context.SaveChangesAsync();

                logger.LogInformation("Se han generado {Count} usuarios de prueba.", seedUsers.Count);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ocurrió un error al inicializar y sembrar la base de datos.");
        }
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
        // En .NET Aspire, se busca la cadena de conexión "bd" configurada en el AppHost.
        var connectionString = configuration.GetConnectionString("bd") 
            ?? configuration.GetConnectionString("DefaultConnection") 
            ?? "Server=(localdb)\\mssqllocaldb;Database=CleanApiDb;Trusted_Connection=True;MultipleActiveResultSets=true";

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(connectionString));

        return services;
    }
}
```

---

## 🚀 Puesta en Marcha (`Program.cs`)

```csharp
using Api.Infrastructure;
using Api.Infrastructure.Data;
using Api.Infrastructure.Behaviors;
using FluentValidation;

var builder = WebApplication.CreateBuilder(args);

// 1. Agregar servicios de Infraestructura y Datos
builder.Services.AddInfrastructure(builder.Configuration);

// 2. Registrar MediatR con behaviors (logging, timing, validation)
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly);
    cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
    cfg.AddOpenBehavior(typeof(TimingBehavior<,>));
});

// 3. Registrar FluentValidation
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);

// 4. Registrar Controladores HTTP
builder.Services.AddControllers();

builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

// 5. Mapear rutas de controladores
app.MapControllers();

// 6. Inicializar base de datos y sembrar datos de prueba con Bogus
await DbInitializer.InitializeAsync(app.Services);

app.Run();
```

> Los **behaviors** `LoggingBehavior` y `TimingBehavior` se ejecutan automáticamente para cada comando/query que pase por MediatR, proporcionando observabilidad sin necesidad de modificar el código de los handlers.

---

## 🛠️ Buenas Prácticas a Seguir

1.  **Un Solo Archivo por Feature**: Las clases `Command/Query`, `Validator`, `Handler` y los correspondientes `DTOs` de mapeo deben escribirse dentro del mismo archivo físico (ej. `CreateProduct.cs`) para evitar la fragmentación.
2.  **Responsabilidad Única del Controlador**: El controlador únicamente interactúa con MediatR. No contiene lógica de validación, lógica de mapeo avanzada o accesos directos a base de datos.
3.  **Aislamiento en Features**: Las slices verticales (`Features/`) son autocontenidas y no deben llamarse unas a otras directamente.
4.  **Acceso Directo a DbContext en Features**: Las slices verticales (`Features/`) inyectan y utilizan directamente `ApplicationDbContext` para operaciones de lectura y escritura. Esto evita el uso redundante de capas de abstracción como repositorios personalizados y optimiza el uso de características nativas de EF Core (como LINQ y tracking).

---

## 🗑️ Soft Delete

El **soft delete** es una práctica de diseño que marca registros como eliminados sin borrarlos realmente de la base de datos. En esta solución:

- **Propiedad `DeletedAt`**: Un campo nullable que se establece con la marca de tiempo cuando se realiza el borrado.
- **Método `SoftDelete()`**: Llamado en los handlers de eliminación para marcar la entidad como eliminada.
- **Filtro automático**: Todas las queries filtran automáticamente por `DeletedAt == null` para excluir registros eliminados.
- **Recuperabilidad**: Los registros eliminados se conservan en la BD por auditoría y recuperación.

### Ventajas
- ✅ Mantiene integridad referencial histórica.
- ✅ Permite auditoría y recuperación.
- ✅ No requiere borrados en cascada complejos.
- ✅ Los reportes históricos siguen siendo accesibles.

### Implementación
El handler de delete valida que:
1. El usuario exista.
2. El usuario no haya sido eliminado previamente.
3. Luego invoca `user.SoftDelete()` y persiste los cambios.

---

## � Behaviors (Pipeline Middleware en MediatR)

Los **behaviors** actúan como middleware en el pipeline de MediatR, interceptando cada comando/query antes de que llegue al handler. Esto proporciona funcionalidades transversales como logging, timing, validación y manejo de errores sin contaminar la lógica de negocio.

### LoggingBehavior (`Infrastructure/Behaviors/LoggingBehavior.cs`)

Registra automáticamente el inicio, parámetros y resultado de cada operación:

```csharp
using MediatR;
using System.Text.Json;

namespace Api.Infrastructure.Behaviors;

public sealed class LoggingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ILogger<LoggingBehavior<TRequest, TResponse>> _logger;

    public LoggingBehavior(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var requestId = Guid.NewGuid().ToString("N")[..8];  // Primeros 8 caracteres del GUID

        try
        {
            var requestJson = SerializeRequest(request);
            _logger.LogInformation(
                "[LOG-{RequestId}] Iniciando: {RequestName} | Parámetros: {Request}",
                requestId,
                requestName,
                requestJson);

            var response = await next();

            var responseJson = SerializeResponse(response);
            _logger.LogInformation(
                "[LOG-{RequestId}] Completado: {RequestName} | Resultado: {Response}",
                requestId,
                requestName,
                responseJson);

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "[LOG-{RequestId}] Error en: {RequestName}",
                requestId,
                requestName);

            throw;
        }
    }

    private static string SerializeRequest(TRequest request)
    {
        try
        {
            var json = JsonSerializer.Serialize(request);
            return json.Length > 500 ? json[..500] + "..." : json;
        }
        catch
        {
            return $"[No serializable: {typeof(TRequest).Name}]";
        }
    }

    private static string SerializeResponse(TResponse response)
    {
        if (response is null) return "null";
        try
        {
            var json = JsonSerializer.Serialize(response);
            return json.Length > 500 ? json[..500] + "..." : json;
        }
        catch
        {
            return $"[No serializable: {typeof(TResponse).Name}]";
        }
    }
}
```

**Ejemplo de salida**:
```
[LOG-a3f7b2c1] Iniciando: CreateUserCommand | Parámetros: {"firstName":"John","lastName":"Doe","email":"john@example.com"}
[LOG-a3f7b2c1] Completado: CreateUserCommand | Resultado: "3fa85f64-5717-4562-b3fc-2c963f66afa6"
```

### TimingBehavior (`Infrastructure/Behaviors/TimingBehavior.cs`)

Mide automáticamente el tiempo de ejecución y registra warnings para operaciones lentas:

```csharp
using MediatR;
using System.Diagnostics;

namespace Api.Infrastructure.Behaviors;

public sealed class TimingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ILogger<TimingBehavior<TRequest, TResponse>> _logger;
    private const long SlowQueryThresholdMilliseconds = 1000;

    public TimingBehavior(ILogger<TimingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await next();
            stopwatch.Stop();

            if (stopwatch.ElapsedMilliseconds > SlowQueryThresholdMilliseconds)
            {
                _logger.LogWarning(
                    "[TIMING] {RequestName} ejecutado en {ElapsedMilliseconds}ms (LENTO)",
                    typeof(TRequest).Name,
                    stopwatch.ElapsedMilliseconds);
            }
            else
            {
                _logger.LogDebug(
                    "[TIMING] {RequestName} ejecutado en {ElapsedMilliseconds}ms",
                    typeof(TRequest).Name,
                    stopwatch.ElapsedMilliseconds);
            }

            return response;
        }
        catch
        {
            stopwatch.Stop();
            _logger.LogError(
                "[TIMING] {RequestName} falló después de {ElapsedMilliseconds}ms",
                typeof(TRequest).Name,
                stopwatch.ElapsedMilliseconds);

            throw;
        }
    }
}
```

**Ejemplo de salida**:
```
[TIMING] CreateUserCommand ejecutado en 45ms
[TIMING] GetUsersQuery ejecutado en 1200ms (LENTO)
[TIMING] UpdateUserCommand falló después de 123ms
```

### Orden de Ejecución del Pipeline

En `Program.cs`, los behaviors se registran en este orden:
1. `LoggingBehavior` → Inicia sesión
2. `TimingBehavior` → Inicia timer
3. **Handler** → Ejecuta la lógica de negocio
4. `TimingBehavior` → Detiene timer y registra
5. `LoggingBehavior` → Registra resultado

Esto permite rastrear correlacionando el `RequestId` entre logs de inicio, timing y finalización.

---

## �📊 Testing Integrado

El proyecto incluye una suite de pruebas NUnit (`Api.Tests`) con:

- **9 casos de prueba CRUD completos**:
  - ✅ Crear usuario
  - ✅ Obtener usuario por ID
  - ✅ Obtener usuario no encontrado
  - ✅ Listar usuarios paginados
  - ✅ Actualizar usuario exitosamente
  - ✅ Actualizar usuario no encontrado
  - ✅ Eliminar usuario (soft delete)
  - ✅ Eliminar usuario no encontrado
  - ✅ Prevención de doble eliminación

- **Tecnologías de prueba**:
  - `NUnit` para framework de pruebas.
  - `Shouldly` para aserciones fluidas.
  - `Bogus` para generación de datos fake.
  - `WebApplicationFactory<Program>` para host de pruebas in-memory.
  - SQLite in-memory para aislamiento de BD.

Ejecutar pruebas:
```powershell
dotnet test Api.Tests\Api.Tests.csproj
```

Resultado esperado: **9 pruebas pasadas, 0 fallos**
