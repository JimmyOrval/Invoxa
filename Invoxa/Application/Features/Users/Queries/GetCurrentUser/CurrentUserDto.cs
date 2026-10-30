using Domain.Enums;

namespace Application.Features.Users.Queries.GetCurrentUser;

// The shape React reads at startup: who am I, and what may I see?
public sealed record CurrentUserDto(Guid UserId, string DisplayName, UserRole Role);