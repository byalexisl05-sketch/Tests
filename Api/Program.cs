using Api.Infrastructure;
using Api.Infrastructure.Data;
using Api.Features.Products.CreateProduct;
using Api.Features.Users.CreateUser;
using Api.Features.Users.GetUsers;
using FluentValidation;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddInfrastructure(builder.Configuration);

// Registrar MediatR y FluentValidation
builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));
builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly);

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

// Mapear los endpoints de Vertical Slices
app.MapCreateProduct();
app.MapCreateUser();
app.MapGetUsers();

// Inicializar base de datos y sembrar datos con Bogus
await DbInitializer.InitializeAsync(app.Services);

app.Run();

