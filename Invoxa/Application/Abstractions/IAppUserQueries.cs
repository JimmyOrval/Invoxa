using Application.Features.Users;

namespace Application.Abstractions;

public interface IAppUserQueries
{
    Task<AppUserDto?> FindByFirebaseUidAsync(string firebaseUid, CancellationToken ct);
}