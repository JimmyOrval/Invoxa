using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Application.Common;
using Domain.Enums;

namespace Application.Reconciliation;

// Pure function. Facts only: what differs and where, never why.
public static class DiscrepancyDetector
{
    public static IReadOnlyList<DiscrepancyFinding> Detect(
        IReadOnlyList<ReconciliationDocument> documents, MatchingResult matching)
    {
        var byId = documents.ToDictionary(d => d.Id);
        var findings = new List<DiscrepancyFinding>();

        // 1. Linked pairs: compare amounts and dates.
        foreach (var link in matching.Links)
        {
            var upstream = byId[link.UpstreamId];
            var downstream = byId[link.DownstreamId];

            // A PO and its invoice may legitimately differ (partial or split invoicing),
            // so only the steps where money moves are compared.
            if (link.Type != LinkType.PurchaseOrderToInvoice
                && (upstream.TotalAmount != downstream.TotalAmount || upstream.Currency != downstream.Currency))
            {
                findings.Add(Make(DiscrepancyType.AmountMismatch, link.Type, downstream.Id, [upstream.Id], null,
                    $"{Money(upstream)}|{Money(downstream)}"));
            }

            // The windows only limit fallback matching; the only date fact reported here is the direction.
            if (downstream.IssueDate < upstream.IssueDate)
            {
                findings.Add(Make(DiscrepancyType.DateAnomaly, link.Type, downstream.Id, [upstream.Id], null,
                    $"{Iso(upstream.IssueDate)}|{Iso(downstream.IssueDate)}"));
            }
        }

        // 2. Contested chain: the matcher refused to guess, so the human is told why.
        var contestedDownstream = new HashSet<Guid>();

        foreach (var match in matching.Ambiguous.Where(a => a.Basis == LinkBasis.Reference))
        {
            contestedDownstream.Add(match.DownstreamId);
            findings.Add(Make(DiscrepancyType.DuplicateReference, match.Type, match.DownstreamId,
                match.UpstreamCandidateIds, byId[match.DownstreamId].UpstreamReferenceNumber));
        }

        foreach (var claim in matching.Competing)
        {
            contestedDownstream.UnionWith(claim.DownstreamIds);
            findings.Add(Make(DiscrepancyType.DuplicateReference, claim.Type, claim.UpstreamId,
                claim.DownstreamIds, null));
        }

        // 3. Downstream documents with no upstream and no contest.
        var linkedDownstream = matching.Links.Select(l => l.DownstreamId).ToHashSet();

        foreach (var doc in documents)
        {
            if (doc.Type == DocumentType.PurchaseOrder) continue; // nothing sits upstream of a PO
            if (linkedDownstream.Contains(doc.Id) || contestedDownstream.Contains(doc.Id)) continue;
            
            var cited = IdentityKeys.Normalize(doc.UpstreamReferenceNumber) is not null;

            // An invoice without a PO reference is normal.
            // A payment voucher without an invoice reference is still reported
            // as a MissingLink so unmatched payments can be investigated.
            if (!cited && doc.Type == DocumentType.Invoice) continue;

            findings.Add(Make(
                DiscrepancyType.MissingLink,
                LinkTypeFor(doc.Type),
                doc.Id,
                [],
                cited ? doc.UpstreamReferenceNumber : null));


            findings.Add(Make(DiscrepancyType.MissingLink, LinkTypeFor(doc.Type), doc.Id, [],
                cited ? doc.UpstreamReferenceNumber : null));
        }

        return findings;
    }

    private static LinkType LinkTypeFor(DocumentType downstream) => downstream switch
    {
        DocumentType.Invoice => LinkType.PurchaseOrderToInvoice,
        DocumentType.PaymentVoucher => LinkType.InvoiceToPaymentVoucher,
        DocumentType.BankStatement => LinkType.PaymentVoucherToBankStatement,
        _ => throw new ArgumentOutOfRangeException(
            nameof(downstream), downstream, "A purchase order has no upstream document.")
    };

    private static DiscrepancyFinding Make(
        DiscrepancyType type, LinkType link, Guid documentId,
        IEnumerable<Guid> related, string? reference, string values = "")
    {
        var relatedSorted = related.OrderBy(id => id).ToList();
        var raw = string.Join('|',
            type, link, documentId, string.Join(',', relatedSorted),
            IdentityKeys.Normalize(reference) ?? "", values);

        // Fixed-length hex: safe for a unique index however many related documents there are.
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));

        return new DiscrepancyFinding(type, link, documentId, relatedSorted, reference, fingerprint);
    }

    private static string Money(ReconciliationDocument d) =>
        $"{d.TotalAmount.ToString("F2", CultureInfo.InvariantCulture)} {d.Currency}";

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}