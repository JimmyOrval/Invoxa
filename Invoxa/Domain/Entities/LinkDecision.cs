using Domain.Enums;
using Domain.Exceptions;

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

    // A person may only decide about documents that are adjacent in the chain
    // (PO > invoice > voucher > bank record) and only while both are Verified:
    // Pending documents are not final yet, Closed ones are final.
    public static void EnsureAllowed(Document upstream, Document downstream)
    {
        var adjacent = (upstream.Type, downstream.Type) is
            (DocumentType.PurchaseOrder, DocumentType.Invoice)
            or (DocumentType.Invoice, DocumentType.PaymentVoucher)
            or (DocumentType.PaymentVoucher, DocumentType.BankStatement);

        if (!adjacent)
            throw new BusinessRuleException($"A {upstream.Type} cannot be linked to a {downstream.Type}.");

        EnsureLinkable(upstream);
        EnsureLinkable(downstream);
    }

    // A person changes their mind about a pair: the decision is replaced, never stacked.
    public void Decide(LinkDecisionKind kind, Guid decidedByUserId)
    {
        if (decidedByUserId == Guid.Empty)
            throw new ArgumentException("A decision needs the user who made it.", nameof(decidedByUserId));

        Kind = kind;
        DecidedByUserId = decidedByUserId;
        DecidedAt = DateTimeOffset.UtcNow;
    }

    private static void EnsureLinkable(Document document)
    {
        if (document.Status == DocumentStatus.Closed)
            throw new BusinessRuleException("A closed document can no longer be re-linked.");
        if (document.Status != DocumentStatus.Verified)
            throw new BusinessRuleException(
                $"Only a Verified document can be linked (current status: {document.Status}).");
    }
}