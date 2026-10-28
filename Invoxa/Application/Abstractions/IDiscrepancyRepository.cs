using Domain.Entities;

namespace Application.Abstractions;

public interface IDiscrepancyRepository
{
    // Tracked, so the handler can apply the decision and save.
    Task<Discrepancy?> GetAsync(Guid id, CancellationToken ct);

    // Translates a stale write into ConcurrentModificationException.
    Task SaveChangesAsync(CancellationToken ct);
}