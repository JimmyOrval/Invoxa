using Domain.Enums;

namespace Application.Features.Users;

public sealed record AppUserDto(Guid Id, string DisplayName, UserRole Role, bool IsActive);