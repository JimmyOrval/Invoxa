using Application.Reconciliation;
using Domain.Enums;
using static UnitTests.ReconciliationTestDocuments;

namespace UnitTests.Application;

public class CandidateFinderTests
{
    private static ReconciliationSnapshot Snapshot(
        ReconciliationDocument[] docs, StoredCase[]? cases = null,
        DocumentPair[]? confirmed = null, DocumentPair[]? forbidden = null) =>
        new(docs,
            confirmed ?? Array.Empty<DocumentPair>(),
            forbidden ?? Array.Empty<DocumentPair>(),
            cases ?? Array.Empty<StoredCase>(),
            Array.Empty<StoredDiscrepancy>());

    private static StoredCase CaseOf(
        Guid? po = null, Guid? invoice = null, Guid? voucher = null, Guid? bank = null) =>
        new(Guid.NewGuid(), po, invoice, voucher, bank, ReconciliationStatus.InProgress);

    [Fact]
    public void Candidates_are_flagged_and_ordered_best_first()
    {
        var voucher =
            Doc(DocumentType.PaymentVoucher, amount: 1000m, day: 10);
        var best =
            Doc(DocumentType.Invoice, number: "A", amount: 1000m, day: 0);
        var otherAmount =
            Doc(DocumentType.Invoice, number: "B", amount: 700m, day: 1);
        var otherVendor =
            Doc(DocumentType.Invoice, number: "C", amount: 1000m, day: 2, otherVendor: true);

        var result =
            CandidateFinder.Find(voucher.Id, Snapshot([voucher, otherVendor, otherAmount, best]));

        Assert.Equal(
            new[] { best.Id, otherAmount.Id, otherVendor.Id },
            result.Upstream.Select(c => c.Document.Id));
        var first = result.Upstream[0];
        Assert.True(first.SameVendor);
        Assert.True(first.AmountMatches);
        Assert.Equal(10, first.DaysAfterUpstream);
        Assert.False(result.Upstream[2].SameVendor);
        Assert.Empty(result.Downstream); // no bank records exist
    }

    [Fact]
    public void Forbidden_pairs_closed_documents_and_the_current_partner_are_not_offered()
    {
        var voucher = Doc(DocumentType.PaymentVoucher, day: 10);
        var forbiddenInvoice = Doc(DocumentType.Invoice, number: "F");
        var closedInvoice = Doc(DocumentType.Invoice, number: "K") with { IsClosed = true };
        var currentPartner = Doc(DocumentType.Invoice, number: "P");
        var fresh = Doc(DocumentType.Invoice, number: "N");

        var result = CandidateFinder.Find(
            voucher.Id,
            Snapshot(
                [voucher, forbiddenInvoice, closedInvoice, currentPartner, fresh],
                cases: [CaseOf(invoice: currentPartner.Id, voucher: voucher.Id)],
                forbidden: [new DocumentPair(forbiddenInvoice.Id, voucher.Id)]));

        Assert.Equal(fresh.Id, Assert.Single(result.Upstream).Document.Id);
    }

    [Fact]
    public void A_document_with_a_confirmed_partner_on_a_side_is_offered_nothing_on_that_side()
    {
        var voucher = Doc(DocumentType.PaymentVoucher, day: 10);
        var confirmedInvoice = Doc(DocumentType.Invoice, number: "C");
        var otherInvoice = Doc(DocumentType.Invoice, number: "O");

        var result = CandidateFinder.Find(
            voucher.Id,
            Snapshot([voucher, confirmedInvoice, otherInvoice],
                confirmed: [new DocumentPair(confirmedInvoice.Id, voucher.Id)]));

        Assert.Empty(result.Upstream);
    }

    [Fact]
    public void A_candidate_already_confirmed_to_another_document_is_not_offered()
    {
        var voucher = Doc(DocumentType.PaymentVoucher, day: 10);
        var otherVoucher = Doc(DocumentType.PaymentVoucher, day: 11);
        var takenInvoice = Doc(DocumentType.Invoice, number: "T");
        var freeInvoice = Doc(DocumentType.Invoice, number: "F");

        var result = CandidateFinder.Find(
            voucher.Id,
            Snapshot([voucher, otherVoucher, takenInvoice, freeInvoice],
                confirmed: [new DocumentPair(takenInvoice.Id, otherVoucher.Id)]));

        Assert.Equal(freeInvoice.Id, Assert.Single(result.Upstream).Document.Id);
    }

    [Fact]
    public void A_candidate_linked_elsewhere_is_still_offered_but_flagged()
    {
        var voucher = Doc(DocumentType.PaymentVoucher, day: 10);
        var otherVoucher = Doc(DocumentType.PaymentVoucher, day: 12);
        var invoice = Doc(DocumentType.Invoice, number: "I");

        var result = CandidateFinder.Find(
            voucher.Id,
            Snapshot([voucher, otherVoucher, invoice],
                cases: [CaseOf(invoice: invoice.Id, voucher: otherVoucher.Id)]));

        var candidate = Assert.Single(result.Upstream);
        Assert.Equal(invoice.Id, candidate.Document.Id);
        Assert.True(candidate.LinkedElsewhere);
    }

    [Fact]
    public void A_closed_document_has_no_candidates()
    {
        var closedVoucher = Doc(DocumentType.PaymentVoucher, day: 10) with { IsClosed = true };
        var invoice = Doc(DocumentType.Invoice, number: "I");

        var result = CandidateFinder.Find(closedVoucher.Id, Snapshot([closedVoucher, invoice]));

        Assert.Empty(result.Upstream);
        Assert.Empty(result.Downstream);
    }

    [Fact]
    public void An_invoice_gets_both_directions_and_a_purchase_order_has_no_upstream()
    {
        var po = Doc(DocumentType.PurchaseOrder, number: "PO-1");
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", day: 5);
        var voucher = Doc(DocumentType.PaymentVoucher, day: 9);
        var snapshot = Snapshot([po, invoice, voucher]);

        var forInvoice = CandidateFinder.Find(invoice.Id, snapshot);
        var forPo = CandidateFinder.Find(po.Id, snapshot);

        Assert.Equal(po.Id, Assert.Single(forInvoice.Upstream).Document.Id);
        Assert.Equal(voucher.Id, Assert.Single(forInvoice.Downstream).Document.Id);
        Assert.Empty(forPo.Upstream);
        Assert.Equal(invoice.Id, Assert.Single(forPo.Downstream).Document.Id);
    }
    
    [Fact]
    public void Two_Other_currency_documents_with_equal_amounts_are_never_flagged_as_the_same_amount()
    {
        var voucher = Doc(DocumentType.PaymentVoucher, amount: 1000m, currency: Currency.Other, day: 10);
        var invoice = Doc(DocumentType.Invoice, number: "I", amount: 1000m, currency: Currency.Other, day: 0);

        var candidate = Assert.Single(CandidateFinder.Find(voucher.Id, Snapshot([voucher, invoice])).Upstream);

        Assert.False(candidate.AmountMatches);
    }
}