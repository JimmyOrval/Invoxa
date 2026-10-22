using Domain.Enums;

namespace Domain.Entities;

// A stored human decision about one pair of documents. Recompute treats these as fixed:
// Confirmed pairs are always linked, Forbidden pairs are never proposed.
public class LinkDecision
{
    public Guid Id { get; private set; }
    public Guid UpstreamDocumentId { get; private set; }
    public Guid DownstreamDocumentId { get; private set; }
    public LinkDecisionKind Kind { get; private set; }
    public Guid DecidedByUserId { get; private set; }
    public DateTimeOffset DecidedAt { get; private set; } = DateTimeOffset.UtcNow;

    public LinkDecision(
        Guid id, Guid upstreamDocumentId, Guid downstreamDocumentId, LinkDecisionKind kind, Guid decidedByUserId)
    {
        if (id == Guid.Empty) throw new ArgumentException("A decision needs an id.", nameof(id));
        if (upstreamDocumentId == Guid.Empty || downstreamDocumentId == Guid.Empty)
            throw new ArgumentException("A link decision needs two documents.");
        if (upstreamDocumentId == downstreamDocumentId)
            throw new ArgumentException("A document cannot be linked to itself.");
        if (decidedByUserId == Guid.Empty)
            throw new ArgumentException("A decision needs the user who made it.", nameof(decidedByUserId));

        Id = id;
        UpstreamDocumentId = upstreamDocumentId;
        DownstreamDocumentId = downstreamDocumentId;
        Kind = kind;
        DecidedByUserId = decidedByUserId;
    }
}