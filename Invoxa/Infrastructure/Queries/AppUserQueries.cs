using Application.Abstractions;
using Application.Features.Users;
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
}