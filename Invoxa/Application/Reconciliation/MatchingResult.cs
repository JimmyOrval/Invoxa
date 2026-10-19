namespace Application.Reconciliation;

public enum LinkType
{
    PurchaseOrderToInvoice,
    InvoiceToPaymentVoucher,
    PaymentVoucherToBankStatement
}

// Reference = matched by the number the document states; Fallback = vendor + amount + date.
// The UI shows the difference: a fallback link is weaker evidence.
public enum LinkBasis
{
    Reference,
    Fallback
}

public sealed record ProposedLink(LinkType Type, Guid UpstreamId, Guid DownstreamId, LinkBasis Basis);

// One downstream document with several plausible upstream documents: a human picks.
public sealed record AmbiguousMatch(
    LinkType Type, Guid DownstreamId, IReadOnlyList<Guid> UpstreamCandidateIds, LinkBasis Basis);

// One upstream document claimed by several downstream documents
// (e.g. two vouchers for the same invoice). Nothing is linked; 3.2 reports it.
public sealed record CompetingClaim(LinkType Type, Guid UpstreamId, IReadOnlyList<Guid> DownstreamIds);

public sealed record MatchingResult(
    IReadOnlyList<ProposedLink> Links,
    IReadOnlyList<AmbiguousMatch> Ambiguous,
    IReadOnlyList<CompetingClaim> Competing);