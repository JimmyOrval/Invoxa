using Application.Abstractions;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repositories;

public sealed class AppUserRepository(InvoxaDbContext db) : IAppUserRepository
{
    public Task<bool> ExistsAsync(string firebaseUid, CancellationToken ct)
        => db.Set<AppUser>().AnyAsync(u => u.FirebaseUid == firebaseUid, ct);

    public async Task AddAsync(AppUser user, CancellationToken ct)
        => await db.Set<AppUser>().AddAsync(user, ct);

    public Task SaveChangesAsync(CancellationToken ct)
        => db.SaveChangesAsync(ct);
    
    public Task<AppUser?> GetAsync(Guid id, CancellationToken ct)
        => db.Set<AppUser>().FirstOrDefaultAsync(u => u.Id == id, ct);
}