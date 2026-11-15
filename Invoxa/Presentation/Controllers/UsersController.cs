using Application.Features.Users.Commands.ActivateUser;
using Application.Features.Users.Commands.CreateUser;
using Application.Features.Users.Commands.DeactivateUser;
using Application.Features.Users.Queries.GetCurrentUser;
using Application.Features.Users.Queries.ListUsers;
using Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Presentation.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsersController(ISender sender) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<IActionResult> Create([FromBody] CreateUserRequest request, CancellationToken ct)
    {
        var id = await sender.Send(
            new CreateUserCommand(request.FirebaseUid, request.DisplayName, request.Role), ct);

        return StatusCode(StatusCodes.Status201Created, new { userId = id });
    }

    [HttpGet]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<IActionResult> List(CancellationToken ct)
        => Ok(await sender.Send(new ListUsersQuery(), ct));

    // Who am I? React reads this at startup (which role, what name to show).
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken ct)
        => Ok(await sender.Send(new GetCurrentUserQuery(), ct));

    [HttpPost("{id:guid}/deactivate")]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        await sender.Send(new DeactivateUserCommand(id), ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/activate")]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<IActionResult> Activate(Guid id, CancellationToken ct)
    {
        await sender.Send(new ActivateUserCommand(id), ct);
        return NoContent();
    }
}

public sealed record CreateUserRequest(string FirebaseUid, string DisplayName, UserRole? Role);