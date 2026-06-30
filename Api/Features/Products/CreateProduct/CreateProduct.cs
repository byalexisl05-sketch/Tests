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
