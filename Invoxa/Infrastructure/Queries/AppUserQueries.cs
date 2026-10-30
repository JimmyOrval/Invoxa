using Application.Abstractions;
using Application.Features.Users;
using Application.Features.Users.Queries.ListUsers;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Queries;

internal sealed class AppUserQueries(InvoxaDbContext db) : IAppUserQueries
{
    public Task<AppUserDto?> FindByFirebaseUidAsync(string firebaseUid, CancellationToken ct) =>
        db.Set<AppUser>()
            .AsNoTracking()
            .Where(u => u.FirebaseUid == firebaseUid)
            .Select(u => new AppUserDto(u.Id, u.DisplayName, u.Role, u.IsActive))
            .FirstOrDefaultAsync(ct);

    public Task<AppUserDto?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Set<AppUser>()
            .AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new AppUserDto(u.Id, u.DisplayName, u.Role, u.IsActive))
            .FirstOrDefaultAsync(ct);

    // Name, then id: a stable order for the admin screen.
    public async Task<IReadOnlyList<UserListItemDto>> ListAsync(CancellationToken ct) =>
        await db.Set<AppUser>()
            .AsNoTracking()
            .OrderBy(u => u.DisplayName).ThenBy(u => u.Id)
            .Select(u => new UserListItemDto(u.Id, u.DisplayName, u.Role, u.IsActive, u.CreatedAt))
            .ToListAsync(ct);
}