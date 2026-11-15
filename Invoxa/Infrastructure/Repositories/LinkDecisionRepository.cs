using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Infrastructure.Repositories;

public class LinkDecisionRepository(InvoxaDbContext db) : ILinkDecisionRepository
{
    public Task<LinkDecision?> FindPairAsync(Guid upstreamId, Guid downstreamId, CancellationToken ct) =>
        db.Set<LinkDecision>().FirstOrDefaultAsync(
            l =>
                l.UpstreamDocumentId == upstreamId
                && l.DownstreamDocumentId == downstreamId, ct);

    public Task<bool> HasConfirmedConflictAsync(Guid upstreamId, Guid downstreamId, CancellationToken ct) =>
        db.Set<LinkDecision>().AnyAsync(l =>
            l.Kind == LinkDecisionKind.Confirmed
            && ((l.UpstreamDocumentId == upstreamId
                 && l.DownstreamDocumentId != downstreamId)
                || (l.DownstreamDocumentId == downstreamId
                    && l.UpstreamDocumentId != upstreamId)), ct);

    public async Task AddAsync(LinkDecision decision, CancellationToken ct) =>
        await db.Set<LinkDecision>().AddAsync(decision, ct);

    public void Remove(LinkDecision decision) => db.Set<LinkDecision>().Remove(decision);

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
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                               { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another request inserted a decision for the same pair first.
            throw new ConcurrentModificationException(ex);
        }
    }
}