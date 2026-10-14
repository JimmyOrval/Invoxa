using Domain.Enums;
using MediatR;

namespace Application.Features.Users.Commands.CreateUser;

// Role is nullable on purpose: an omitted role must fail validation, not default to Admin (enum 0).
public sealed record CreateUserCommand(string FirebaseUid, string DisplayName, UserRole? Role)
    : IRequest<Guid>;