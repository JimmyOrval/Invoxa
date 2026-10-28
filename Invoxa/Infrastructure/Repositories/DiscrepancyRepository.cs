using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repositories;

public class DiscrepancyRepository(InvoxaDbContext db) : IDiscrepancyRepository
{
    public Task<Discrepancy?> GetAsync(Guid id, CancellationToken ct) =>
        db.Set<Discrepancy>().FirstOrDefaultAsync(d => d.Id == id, ct);

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrentModificationException(ex);
        }
    }
}