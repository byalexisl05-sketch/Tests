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
        var updateCommand = command with { Id = id };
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
