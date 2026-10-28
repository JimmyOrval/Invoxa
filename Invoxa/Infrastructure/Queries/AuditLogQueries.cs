using Application.Abstractions;
using Application.Features.Audit.Queries.ListAuditTrail;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Queries;

internal sealed class AuditLogQueries(InvoxaDbContext db) : IAuditLogQueries
{
    public async Task<IReadOnlyList<AuditEntryDto>> ListForEntityAsync(
        string entityType, Guid entityId, CancellationToken ct)
    {
        // Oldest first; Id as tiebreaker for entries written in the same instant.
        return await (from a in db.AuditLogs.AsNoTracking()
                join u in db.Set<AppUser>().AsNoTracking() on a.UserId equals u.Id
                where a.EntityType == entityType && a.EntityId == entityId
                orderby a.OccurredAt, a.Id
                select new AuditEntryDto(
                    a.Id, a.UserId, u.DisplayName, a.Action, a.EntityType, a.EntityId,
                    a.FieldName, a.OldValue, a.NewValue, a.OccurredAt))
            .ToListAsync(ct);
    }
}