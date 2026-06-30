using Api.Domain.Entities;
using Api.Infrastructure.Data;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Users.GetUsers;

// 1. Query (Request de MediatR)
public record GetUsersQuery : IRequest<List<UserDto>>;

// DTO para representar el usuario externamente
public record UserDto(Guid Id, string FirstName, string LastName, string Email, DateTime CreatedAt);

// 2. Manejador (Handler de MediatR)
internal sealed class GetUsersQueryHandler : IRequestHandler<GetUsersQuery, List<UserDto>>
{
    private readonly ApplicationDbContext _context;

    public GetUsersQueryHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<UserDto>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        return await _context.Users
            .Select(u => new UserDto(u.Id, u.FirstName, u.LastName, u.Email.Value, u.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}

// 3. Endpoint de Minimal API
public static class GetUsersEndpoint
{
    public static void MapGetUsers(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/users", async (ISender sender) =>
        {
            var users = await sender.Send(new GetUsersQuery());
            return Results.Ok(users);
        })
        .WithName("GetUsers")
        .WithTags("Users")
        .Produces<List<UserDto>>(StatusCodes.Status200OK);
    }
}
