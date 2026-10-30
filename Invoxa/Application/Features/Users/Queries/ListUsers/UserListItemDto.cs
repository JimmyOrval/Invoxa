using Domain.Enums;

namespace Application.Features.Users.Queries.ListUsers;

public sealed record UserListItemDto(
    Guid Id, string DisplayName, UserRole Role, bool IsActive, DateTimeOffset CreatedAt);