using Application.Reconciliation;
using Domain.Enums;
using static UnitTests.ReconciliationTestDocuments;

namespace UnitTests.Application;

public class ReconciliationMatcherDecisionTests
{
    [Fact]
    public void A_confirmed_pair_is_linked_as_manual_even_when_nothing_would_match_it()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", amount: 1000m);
        var voucher = Doc(DocumentType.PaymentVoucher, amount: 400m, day: 3); // no reference, other amount

        var result = ReconciliationMatcher.Match(
            [invoice, voucher], confirmed: [new DocumentPair(invoice.Id, voucher.Id)]);

        var link = Assert.Single(result.Links);
        Assert.Equal(LinkBasis.Manual, link.Basis);
        Assert.Equal(invoice.Id, link.UpstreamId);
        Assert.Equal(voucher.Id, link.DownstreamId);
    }

    [Fact]
    public void A_forbidden_pair_is_not_proposed_by_reference()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 3);

        var result = ReconciliationMatcher.Match(
            [invoice, voucher], forbidden: [new DocumentPair(invoice.Id, voucher.Id)]);

        Assert.Empty(result.Links);
    }

    [Fact]
    public void A_forbidden_pair_is_not_proposed_by_fallback()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, day: 3); // would match by vendor, amount and date

        var result = ReconciliationMatcher.Match(
            [invoice, voucher], forbidden: [new DocumentPair(invoice.Id, voucher.Id)]);

        Assert.Empty(result.Links);
        Assert.Empty(result.Ambiguous);
    }

    [Fact]
    public void A_confirmed_link_makes_its_upstream_unavailable_to_automatic_matching()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var chosenVoucher = Doc(DocumentType.PaymentVoucher, amount: 500m, day: 3);
        var citingVoucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 4);

        var result = ReconciliationMatcher.Match(
            [invoice, chosenVoucher, citingVoucher],
            confirmed: [new DocumentPair(invoice.Id, chosenVoucher.Id)]);

        var link = Assert.Single(result.Links);
        Assert.Equal(chosenVoucher.Id, link.DownstreamId);
        Assert.Empty(result.Ambiguous);
        Assert.Empty(result.Competing);
    }

    [Fact]
    public void Decisions_about_documents_that_are_not_present_are_ignored_and_the_first_of_two_conflicting_wins()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher1 = Doc(DocumentType.PaymentVoucher, amount: 500m, day: 3);
        var voucher2 = Doc(DocumentType.PaymentVoucher, amount: 600m, day: 4);

        var result = ReconciliationMatcher.Match(
            [invoice, voucher1, voucher2],
            confirmed:
            [
                new DocumentPair(Guid.NewGuid(), Guid.NewGuid()),
                new DocumentPair(invoice.Id, voucher1.Id),
                new DocumentPair(invoice.Id, voucher2.Id)
            ]);

        var link = Assert.Single(result.Links);
        Assert.Equal(voucher1.Id, link.DownstreamId);
    }
}