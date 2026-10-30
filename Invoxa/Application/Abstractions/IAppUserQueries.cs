using Application.Features.Users;
using Application.Features.Users.Queries.ListUsers;

namespace Application.Abstractions;

public interface IAppUserQueries
{
    Task<AppUserDto?> FindByFirebaseUidAsync(string firebaseUid, CancellationToken ct);
    Task<AppUserDto?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<UserListItemDto>> ListAsync(CancellationToken ct);
}