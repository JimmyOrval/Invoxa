using MediatR;

namespace Application.Features.Users.Queries.ListUsers;

public sealed record ListUsersQuery : IRequest<IReadOnlyList<UserListItemDto>>;