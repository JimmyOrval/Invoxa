using Domain.Entities;

namespace Application.Abstractions;

public interface IAppUserRepository
{
    Task<bool> ExistsAsync(string firebaseUid, CancellationToken ct);
    Task AddAsync(AppUser user, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
    // Tracked, so the entity can be changed and saved by the caller.
    Task<AppUser?> GetAsync(Guid id, CancellationToken ct);
}