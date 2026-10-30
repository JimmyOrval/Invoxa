using Application.Abstractions;
using Application.Exceptions;
using MediatR;

namespace Application.Features.Users.Queries.GetCurrentUser;

public sealed class GetCurrentUserQueryHandler(IAppUserQueries users, ICurrentUser currentUser)
    : IRequestHandler<GetCurrentUserQuery, CurrentUserDto>
{
    public async Task<CurrentUserDto> Handle(GetCurrentUserQuery request, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(currentUser.UserId, ct)
                   ?? throw new NotFoundException("User", currentUser.UserId);

        return new CurrentUserDto(user.Id, user.DisplayName, user.Role);
    }
}