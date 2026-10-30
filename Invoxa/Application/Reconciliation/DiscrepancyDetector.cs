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
        IReadOnlyList<ReconciliationDocument> documents,
        MatchingResult matching)
    {
        var byId = documents.ToDictionary(d => d.Id);
        var findings = new List<DiscrepancyFinding>();

        // 1. Linked pairs: compare amounts and dates independently.
        foreach (var link in matching.Links)
        {
            var upstream = byId[link.UpstreamId];
            var downstream = byId[link.DownstreamId];

            // PO and invoice amounts are not compared:
            // partial and split invoicing are legitimate.
            if (link.Type != LinkType.PurchaseOrderToInvoice)
            {
                var amountMismatch =
                    upstream.TotalAmount != downstream.TotalAmount
                    || upstream.Currency != downstream.Currency
                    || upstream.Currency == Currency.Other;

                if (amountMismatch)
                {
                    findings.Add(Make(
                        DiscrepancyType.AmountMismatch,
                        link.Type,
                        downstream.Id,
                        [upstream.Id],
                        null,
                        $"{Money(upstream)}|{Money(downstream)}"));
                }
            }

            // Dates are independent of amounts.
            if (downstream.IssueDate < upstream.IssueDate)
            {
                findings.Add(Make(
                    DiscrepancyType.DateAnomaly,
                    link.Type,
                    downstream.Id,
                    [upstream.Id],
                    null,
                    $"{Iso(upstream.IssueDate)}|{Iso(downstream.IssueDate)}"));
            }
        }

        // 2. Contested chain: the matcher refused to guess.
        var contestedDownstream = new HashSet<Guid>();

        foreach (var match in matching.Ambiguous.Where(
                     a => a.Basis == LinkBasis.Reference))
        {
            contestedDownstream.Add(match.DownstreamId);

            findings.Add(Make(
                DiscrepancyType.DuplicateReference,
                match.Type,
                match.DownstreamId,
                match.UpstreamCandidateIds,
                byId[match.DownstreamId].UpstreamReferenceNumber));
        }

        foreach (var claim in matching.Competing)
        {
            contestedDownstream.UnionWith(claim.DownstreamIds);

            findings.Add(Make(
                DiscrepancyType.DuplicateReference,
                claim.Type,
                claim.UpstreamId,
                claim.DownstreamIds,
                null));
        }

        // 3. Downstream documents with no upstream and no contest.
        var linkedDownstream = matching.Links
            .Select(l => l.DownstreamId)
            .ToHashSet();

        foreach (var doc in documents)
        {
            if (doc.Type == DocumentType.PurchaseOrder)
                continue;

            if (linkedDownstream.Contains(doc.Id)
                || contestedDownstream.Contains(doc.Id))
                continue;

            var cited =
                IdentityKeys.Normalize(doc.UpstreamReferenceNumber) is not null;

            // An invoice without a PO reference is normal.
            // An unmatched voucher or bank record is still investigated.
            if (!cited && doc.Type == DocumentType.Invoice)
                continue;

            findings.Add(Make(
                DiscrepancyType.MissingLink,
                LinkTypeFor(doc.Type),
                doc.Id,
                [],
                cited ? doc.UpstreamReferenceNumber : null));
        }

        return findings;
    }

    private static LinkType LinkTypeFor(DocumentType downstream) =>
        downstream switch
        {
            DocumentType.Invoice =>
                LinkType.PurchaseOrderToInvoice,

            DocumentType.PaymentVoucher =>
                LinkType.InvoiceToPaymentVoucher,

            DocumentType.BankStatement =>
                LinkType.PaymentVoucherToBankStatement,

            _ => throw new ArgumentOutOfRangeException(
                nameof(downstream),
                downstream,
                "A purchase order has no upstream document.")
        };

    private static DiscrepancyFinding Make(
        DiscrepancyType type,
        LinkType link,
        Guid documentId,
        IEnumerable<Guid> related,
        string? reference,
        string values = "")
    {
        var relatedSorted = related.OrderBy(id => id).ToList();

        var raw = string.Join('|',
            type,
            link,
            documentId,
            string.Join(',', relatedSorted),
            IdentityKeys.Normalize(reference) ?? "",
            values);

        var fingerprint = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(raw)));

        return new DiscrepancyFinding(
            type,
            link,
            documentId,
            relatedSorted,
            reference,
            fingerprint);
    }

    private static string Money(ReconciliationDocument d) =>
        $"{d.TotalAmount.ToString("F2", CultureInfo.InvariantCulture)} {d.Currency}";

    private static string Iso(DateOnly date) =>
        date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
