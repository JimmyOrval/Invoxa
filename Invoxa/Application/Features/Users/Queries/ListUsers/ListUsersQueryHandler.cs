using Application.Abstractions;
using MediatR;

namespace Application.Features.Users.Queries.ListUsers;

public sealed class ListUsersQueryHandler(IAppUserQueries users)
    : IRequestHandler<ListUsersQuery, IReadOnlyList<UserListItemDto>>
{
    public Task<IReadOnlyList<UserListItemDto>> Handle(ListUsersQuery request, CancellationToken ct)
        => users.ListAsync(ct);
}