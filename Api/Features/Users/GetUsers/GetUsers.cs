using Api.Domain.Entities;
using Api.Infrastructure.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace Api.Features.Users.GetUsers;

public record PaginatedResult<T>(List<T> Items, int PageNumber, int PageSize, int TotalCount, int TotalPages);

// 1. Query (Request de MediatR)
public record GetUsersQuery(
    [Range(1, int.MaxValue, ErrorMessage = "pageNumber debe ser mayor o igual a 1.")]
    int PageNumber = 1,

    [Range(1, 100, ErrorMessage = "pageSize debe ser entre 1 y 100.")]
    int PageSize = 20
) : IRequest<PaginatedResult<UserDto>>;

// DTO para representar el usuario externamente (Mapeo)
public record UserDto(Guid Id, string FirstName, string LastName, string Email, DateTime CreatedAt);

// 2. Manejador (Handler de MediatR)
internal sealed class GetUsersQueryHandler : IRequestHandler<GetUsersQuery, PaginatedResult<UserDto>>
{
    private readonly ApplicationDbContext _context;

    public GetUsersQueryHandler(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PaginatedResult<UserDto>> Handle(
        GetUsersQuery request,
        CancellationToken cancellationToken
    )
    {
        var query = _context.Users
            .Where(u => u.DeletedAt == null)
            .OrderBy(u => u.CreatedAt);

        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = (int)Math.Ceiling(totalCount / (double)request.PageSize);

        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(u => new UserDto(
                u.Id,
                u.FirstName,
                u.LastName,
                u.Email.Value,
                u.CreatedAt
            ))
            .ToListAsync(cancellationToken);

        return new PaginatedResult<UserDto>(items, request.PageNumber, request.PageSize, totalCount, totalPages);
    }
}
