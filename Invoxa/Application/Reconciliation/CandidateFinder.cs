using Domain.Enums;

namespace Application.Reconciliation;

// DaysAfterUpstream = downstream date minus upstream date (negative: dated before its upstream).
// LinkedElsewhere: the candidate already has a partner on that side; confirming would take it from there.
public sealed record LinkCandidate(
    ReconciliationDocument Document, bool SameVendor, bool AmountMatches, int DaysAfterUpstream, bool LinkedElsewhere);

public sealed record LinkCandidates(IReadOnlyList<LinkCandidate> Upstream, IReadOnlyList<LinkCandidate> Downstream);

// Pure function behind the manual-link picker. Offers everything that could legally be linked, the best first;
// it never offers a Closed document, a forbidden pair, the current partner, or anything that would
// contradict an existing human confirmation. The reviewer decides; the code only orders the options.
public static class CandidateFinder
{
    public static LinkCandidates Find(Guid subjectId, ReconciliationSnapshot snapshot)
    {
        var subject = snapshot.Documents.Single(d => d.Id == subjectId);
        var none = Array.Empty<LinkCandidate>();

        if (subject.IsClosed) return new LinkCandidates(none, none);

        var caseOf = new Dictionary<Guid, StoredCase>();
        foreach (var storedCase in snapshot.Cases)
        {
            Guid?[] slots =
            [
                storedCase.PurchaseOrderId, storedCase.InvoiceId, storedCase.PaymentVoucherId, storedCase.BankStatementId
            ];
            foreach (var id in slots.Where(s => s.HasValue).Select(s => s!.Value))
                caseOf[id] = storedCase;
        }

        var forbidden = snapshot.Forbidden.ToHashSet();
        var confirmed = snapshot.Confirmed;

        // A side where the subject already has a human-confirmed partner offers nothing until that changes.
        var upstreamBlocked = confirmed.Any(p => p.DownstreamId == subject.Id);
        var downstreamBlocked = confirmed.Any(p => p.UpstreamId == subject.Id);

        IReadOnlyList<LinkCandidate> Offer(DocumentType? type, bool candidatesAreUpstream, bool sideBlocked)
        {
            if (type is null || sideBlocked) return none;

            return
            [
                .. snapshot.Documents
                    .Where(d => d.Type == type && !d.IsClosed)
                    .Where(d => !forbidden.Contains(candidatesAreUpstream
                        ? new DocumentPair(d.Id, subject.Id)
                        : new DocumentPair(subject.Id, d.Id)))
                    .Where(d => !IsCurrentPartner(caseOf, subject, d))
                    // the candidate already has a confirmed partner on the side facing the subject
                    .Where(d => !confirmed.Any(p =>
                        candidatesAreUpstream ? p.UpstreamId == d.Id : p.DownstreamId == d.Id))
                    .Select(d => new LinkCandidate(
                        d,
                        ReconciliationMatcher.AreSameVendor(d, subject),
                        // Other is a catch-all (EUR, GBP, ...): two Other amounts are never shown to be the same money.
                        d.Currency != Currency.Other
                        && d.TotalAmount == subject.TotalAmount
                        && d.Currency == subject.Currency,
                        candidatesAreUpstream
                            ? subject.IssueDate.DayNumber - d.IssueDate.DayNumber
                            : d.IssueDate.DayNumber - subject.IssueDate.DayNumber,
                        caseOf.TryGetValue(d.Id, out var candidateCase) &&
                        SlotOf(candidateCase, subject.Type) is not null))
                    .OrderByDescending(c => c.SameVendor)
                    .ThenByDescending(c => c.AmountMatches)
                    .ThenBy(c => Math.Abs(c.DaysAfterUpstream))
                    .ThenBy(c => c.Document.Id)
            ];
        }

        return new LinkCandidates(
            Offer(UpstreamTypeOf(subject.Type), candidatesAreUpstream: true, upstreamBlocked),
            Offer(DownstreamTypeOf(subject.Type), candidatesAreUpstream: false, downstreamBlocked));
    }

    private static bool IsCurrentPartner(
        Dictionary<Guid, StoredCase> caseOf, ReconciliationDocument subject, ReconciliationDocument candidate) =>
        caseOf.TryGetValue(subject.Id, out var subjectCase) && SlotOf(subjectCase, candidate.Type) == candidate.Id;

    private static Guid? SlotOf(StoredCase storedCase, DocumentType type) => type switch
    {
        DocumentType.PurchaseOrder => storedCase.PurchaseOrderId,
        DocumentType.Invoice => storedCase.InvoiceId,
        DocumentType.PaymentVoucher => storedCase.PaymentVoucherId,
        _ => storedCase.BankStatementId
    };

    private static DocumentType? UpstreamTypeOf(DocumentType type) => type switch
    {
        DocumentType.Invoice => DocumentType.PurchaseOrder,
        DocumentType.PaymentVoucher => DocumentType.Invoice,
        DocumentType.BankStatement => DocumentType.PaymentVoucher,
        _ => null
    };

    private static DocumentType? DownstreamTypeOf(DocumentType type) => type switch
    {
        DocumentType.PurchaseOrder => DocumentType.Invoice,
        DocumentType.Invoice => DocumentType.PaymentVoucher,
        DocumentType.PaymentVoucher => DocumentType.BankStatement,
        _ => null
    };
}