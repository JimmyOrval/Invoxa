using System.Security.Claims;
using Application.Features.Users.Commands.CreateUser;
using Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Presentation.Auth;

namespace Presentation.Controllers;

[ApiController]
[Route("api/[controller]")]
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

    // Who am I? Useful for testing now and for the React app later (which role am I?).
    [HttpGet("me")]
    public IActionResult Me() => Ok(new
    {
        userId = User.FindFirst(AppClaims.UserId)?.Value,
        role = User.FindFirst(ClaimTypes.Role)?.Value
    });
}

public sealed record CreateUserRequest(string FirebaseUid, string DisplayName, UserRole? Role);