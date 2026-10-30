using Application.Common;
using Domain.Enums;

namespace Application.Reconciliation;

// Pure function: no database, no AI. Same inputs, same outputs.
public static class ReconciliationMatcher
{
    // One rule per link in the chain. UpstreamKey is what the downstream document's reference points at:
    // PO number and invoice number are the upstream's DocumentNumber; the bank record's reference
    // (the cheque number) points at the voucher's CheckNumber.
    private sealed record Rule(
        LinkType Type,
        DocumentType Upstream,
        DocumentType Downstream,
        Func<ReconciliationDocument, string?> UpstreamKey,
        bool ReferenceRequiresSameVendor,
        int WindowDays);

    private sealed record Claim(ReconciliationDocument Downstream, ReconciliationDocument Upstream);

    private static readonly Rule[] Rules =
    [
        new(LinkType.PurchaseOrderToInvoice, DocumentType.PurchaseOrder, DocumentType.Invoice,
            d => d.DocumentNumber, true, ReconciliationRules.PurchaseOrderToInvoiceWindowDays),
        new(LinkType.InvoiceToPaymentVoucher, DocumentType.Invoice, DocumentType.PaymentVoucher,
            d => d.DocumentNumber, true, ReconciliationRules.InvoiceToVoucherWindowDays),
        // The bank record's counterparty text may differ from the vendor master name,
        // so a cheque-number match does not require the same vendor.
        new(LinkType.PaymentVoucherToBankStatement, DocumentType.PaymentVoucher, DocumentType.BankStatement,
            d => d.CheckNumber, false, ReconciliationRules.VoucherToBankWindowDays)
    ];

    // confirmed: pairs a human linked (always linked, Basis = Manual, documents leave automatic matching).
    // forbidden: pairs a human said must never be linked (never proposed).
    public static MatchingResult Match(
        IReadOnlyList<ReconciliationDocument> documents,
        IReadOnlyCollection<DocumentPair>? confirmed = null,
        IReadOnlyCollection<DocumentPair>? forbidden = null)
    {
        var confirmedPairs = confirmed ?? Array.Empty<DocumentPair>();
        var forbiddenPairs = (forbidden ?? Array.Empty<DocumentPair>()).ToHashSet();

        var links = new List<ProposedLink>();
        var ambiguous = new List<AmbiguousMatch>();
        var competing = new List<CompetingClaim>();

        foreach (var rule in Rules)
        {
            var upstream = documents.Where(
                d => d.Type == rule.Upstream).ToList();
            var downstream = documents.Where(
                d => d.Type == rule.Downstream).ToList();

            // Pass 0: human-confirmed links are fixed. A decision that does not belong to this rule, or whose
            // documents are no longer present, is skipped; so is a decision whose upstream or downstream an
            // earlier decision already used (the first wins).
            var confirmedUpstream = new HashSet<Guid>();
            var confirmedDownstream = new HashSet<Guid>();

            foreach (var pair in confirmedPairs)
            {
                var up = upstream.FirstOrDefault(
                    u => u.Id == pair.UpstreamId);
                var down = downstream.FirstOrDefault(
                    d => d.Id == pair.DownstreamId);
                if (up is null || down is null) continue;
                if (confirmedUpstream.Contains(up.Id) || confirmedDownstream.Contains(down.Id)) continue;

                links.Add(new ProposedLink(rule.Type, up.Id, down.Id, LinkBasis.Manual));
                confirmedUpstream.Add(up.Id);
                confirmedDownstream.Add(down.Id);
            }

            // Upstream documents consumed by pass 1 (linked, contested or ambiguous) are not
            // available to the fallback in pass 2.
            var taken = new HashSet<Guid>();

            // Pass 1: downstream documents that state a reference.
            var referenceClaims = new List<Claim>();
            var withoutReference = new List<ReconciliationDocument>();

            foreach (var down in downstream.Where(
                         d => !confirmedDownstream.Contains(d.Id)))
            {
                var reference = IdentityKeys.Normalize(down.UpstreamReferenceNumber);
                if (reference is null)
                {
                    withoutReference.Add(down);
                    continue;
                }

                var matches = upstream
                    .Where(up => !confirmedUpstream.Contains(up.Id)
                                 && !forbiddenPairs.Contains(new DocumentPair(up.Id, down.Id))
                                 && IdentityKeys.Normalize(rule.UpstreamKey(up)) == reference
                                 && (!rule.ReferenceRequiresSameVendor || SameVendor(up, down)))
                    .ToList();

                switch (matches.Count)
                {
                    // Zero matches: the cited document is not here. Deliberately no fallback;
                    // a stated reference is never second-guessed (3.2 reports the missing link).
                    case 1:
                        referenceClaims.Add(new Claim(down, matches[0]));
                        break;
                    case > 1:
                        ambiguous.Add(new AmbiguousMatch(
                            rule.Type, down.Id,
                            [.. matches.Select(m => m.Id)],
                            LinkBasis.Reference));
                        taken.UnionWith(matches.Select(m => m.Id));
                        break;
                }
            }

            taken.UnionWith(Resolve(rule.Type, LinkBasis.Reference, referenceClaims, links, competing));
            taken.UnionWith(confirmedUpstream);

            // Pass 2: downstream documents with no reference at all.
            var fallbackClaims = new List<Claim>();

            foreach (var down in withoutReference)
            {
                var candidates = upstream
                    .Where(up => !taken.Contains(up.Id)
                                 && !forbiddenPairs.Contains(new DocumentPair(up.Id, down.Id))
                                 && IsFallbackMatch(rule, up, down))
                    .ToList();

                switch (candidates.Count)
                {
                    case 1:
                        fallbackClaims.Add(new Claim(down, candidates[0]));
                        break;
                    case > 1:
                        ambiguous.Add(new AmbiguousMatch(
                            rule.Type, down.Id,
                            [.. candidates.Select(c => c.Id)],
                            LinkBasis.Fallback));
                        break;
                }
            }

            Resolve(rule.Type, LinkBasis.Fallback, fallbackClaims, links, competing);
        }

        return new MatchingResult(links, ambiguous, competing);
    }

    // An upstream claimed by exactly one downstream becomes a link; claimed by several, it is a
    // competing claim and nothing is linked. Returns the upstream ids that were consumed either way.
    private static HashSet<Guid> Resolve(
        LinkType type, LinkBasis basis, List<Claim> claims,
        List<ProposedLink> links, List<CompetingClaim> competing)
    {
        var consumed = new HashSet<Guid>();

        foreach (var group in claims.GroupBy(c => c.Upstream.Id))
        {
            consumed.Add(group.Key);
            var claimants = group.ToList();

            if (claimants.Count == 1)
                links.Add(new ProposedLink(type, group.Key, claimants[0].Downstream.Id, basis));
            else
                competing.Add(new CompetingClaim(type, group.Key, claimants.Select(c => c.Downstream.Id).ToList()));
        }

        return consumed;
    }

    private static bool IsFallbackMatch(Rule rule, ReconciliationDocument up, ReconciliationDocument down)
    {
        // Other is a catch-all (EUR, GBP, ...): two "Other" amounts are not shown to be the same money,
        // so such a pair is never auto-linked by amount. (A stated reference still links it.)
        if (up.Currency == Currency.Other
            || up.Currency != down.Currency
            || up.TotalAmount != down.TotalAmount) return false;
        if (!SameVendor(up, down)) return false;

        var days = down.IssueDate.DayNumber - up.IssueDate.DayNumber;
        return days >= 0 && days <= rule.WindowDays;
    }

    // Public for the manual-link picker: the same strict vendor rule automatic linking uses.
    public static bool AreSameVendor(ReconciliationDocument a, ReconciliationDocument b) => SameVendor(a, b);
    
    // Stricter than the duplicate flag: a link is an automatic decision, so two different stored
    // tax IDs mean two different companies even when the names are equal. (A false flag costs a
    // glance; a false link costs a wrong reconciliation.)
    private static bool SameVendor(ReconciliationDocument a, ReconciliationDocument b)
    {
        if (a.VendorId == b.VendorId) return true;

        var taxA = IdentityKeys.Normalize(a.VendorTaxId);
        var taxB = IdentityKeys.Normalize(b.VendorTaxId);
        if (taxA is not null && taxB is not null && taxA != taxB) return false;

        return IdentityKeys.IsSameVendor(a.VendorName, a.VendorTaxId, b.VendorName, b.VendorTaxId);
    }
}