using Application.Features.Audit.Queries.ListAuditTrail;

namespace Application.Abstractions;

public interface IAuditLogQueries
{
    // Oldest first: a trail reads like a history.
    Task<IReadOnlyList<AuditEntryDto>> ListForEntityAsync(string entityType, Guid entityId, CancellationToken ct);
}