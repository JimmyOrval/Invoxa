using Application.Reconciliation;

namespace Application.Abstractions;

public interface IReconciliationRepository
{
    // Verified and Closed documents, stored human link decisions, stored cases and discrepancies.
    Task<ReconciliationSnapshot> LoadAsync(CancellationToken ct);

    // Applies the plan atomically (one transaction). Overlapping runs surface as ConcurrentModificationException.
    Task ApplyAsync(ReconciliationPlan plan, CancellationToken ct);
}