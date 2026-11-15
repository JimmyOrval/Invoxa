using Domain.Entities;

namespace Application.Abstractions;

public interface ILinkDecisionRepository
{
    // Tracked, so the handler can change the decision in place.
    Task<LinkDecision?> FindPairAsync(Guid upstreamId, Guid downstreamId, CancellationToken ct);

    // Is either document already confirmed by a person to a DIFFERENT partner on the same side?
    Task<bool> HasConfirmedConflictAsync(Guid upstreamId, Guid downstreamId, CancellationToken ct);

    // Only stages; persisted by SaveChangesAsync together with the audit row.
    Task AddAsync(LinkDecision decision, CancellationToken ct);

    // Only stages the deletion; persisted by SaveChangesAsync together with the audit row.
    void Remove(LinkDecision decision);

    // Translates a stale write or a double insert into ConcurrentModificationException.
    Task SaveChangesAsync(CancellationToken ct);
}