using Application.Reconciliation;
using Domain.Enums;
using static UnitTests.ReconciliationTestDocuments;

namespace UnitTests.Application;

public class ReconciliationMatcherTests
{
    [Fact]
    public void Perfect_chain_links_every_step_by_reference()
    {
        var po = Doc(DocumentType.PurchaseOrder, number: "PO-1");
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", upstream: "PO-1", day: 5);
        var voucher = Doc(DocumentType.PaymentVoucher, number: "V-1", upstream: "INV-1", check: "CHK-1", day: 20);
        var bank = Doc(DocumentType.BankStatement, upstream: "CHK-1", day: 25);

        var result = ReconciliationMatcher.Match([po, invoice, voucher, bank]);

        Assert.Equal(3, result.Links.Count);
        Assert.All(result.Links, l => Assert.Equal(LinkBasis.Reference, l.Basis));
        Assert.Contains(result.Links, l => l.Type == LinkType.PurchaseOrderToInvoice
                                           && l.UpstreamId == po.Id && l.DownstreamId == invoice.Id);
        Assert.Contains(result.Links, l => l.Type == LinkType.InvoiceToPaymentVoucher
                                           && l.UpstreamId == invoice.Id && l.DownstreamId == voucher.Id);
        Assert.Contains(result.Links, l => l.Type == LinkType.PaymentVoucherToBankStatement
                                           && l.UpstreamId == voucher.Id && l.DownstreamId == bank.Id);
        Assert.Empty(result.Ambiguous);
        Assert.Empty(result.Competing);
    }

    [Fact]
    public void Invoice_without_a_PO_still_links_to_its_voucher()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 10);

        var result = ReconciliationMatcher.Match([invoice, voucher]);

        var link = Assert.Single(result.Links);
        Assert.Equal(LinkType.InvoiceToPaymentVoucher, link.Type);
    }

    [Fact]
    public void A_cited_reference_that_does_not_exist_is_never_replaced_by_a_fallback()
    {
        // Same vendor, amount and a plausible date: the fallback WOULD match if it were allowed.
        var po = Doc(DocumentType.PurchaseOrder, number: "PO-1");
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", upstream: "PO-9", day: 5);

        var result = ReconciliationMatcher.Match([po, invoice]);

        Assert.Empty(result.Links);
        Assert.Empty(result.Ambiguous);
    }

    [Fact]
    public void Fallback_with_exactly_one_match_links_and_is_marked_as_fallback()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, day: 10); // no reference at all

        var result = ReconciliationMatcher.Match([invoice, voucher]);

        var link = Assert.Single(result.Links);
        Assert.Equal(LinkBasis.Fallback, link.Basis);
        Assert.Equal(invoice.Id, link.UpstreamId);
        Assert.Equal(voucher.Id, link.DownstreamId);
    }

    [Fact]
    public void Fallback_with_several_matches_yields_candidates_and_never_a_link()
    {
        var invoice1 = Doc(DocumentType.Invoice, number: "INV-1");
        var invoice2 = Doc(DocumentType.Invoice, number: "INV-2");
        var voucher = Doc(DocumentType.PaymentVoucher, day: 5);

        var result = ReconciliationMatcher.Match([invoice1, invoice2, voucher]);

        Assert.Empty(result.Links);
        var match = Assert.Single(result.Ambiguous);
        Assert.Equal(voucher.Id, match.DownstreamId);
        Assert.Equal(LinkBasis.Fallback, match.Basis);
        Assert.Equal(2, match.UpstreamCandidateIds.Count);
        Assert.Contains(invoice1.Id, match.UpstreamCandidateIds);
        Assert.Contains(invoice2.Id, match.UpstreamCandidateIds);
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(0, ReconciliationRules.InvoiceToVoucherWindowDays, true)]
    [InlineData(0, ReconciliationRules.InvoiceToVoucherWindowDays + 1, false)]
    [InlineData(10, 5, false)] // paid before the invoice is dated: not a plausible fallback
    public void Fallback_respects_the_date_window_and_direction(int invoiceDay, int voucherDay, bool expectLink)
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", day: invoiceDay);
        var voucher = Doc(DocumentType.PaymentVoucher, day: voucherDay);

        var result = ReconciliationMatcher.Match([invoice, voucher]);

        Assert.Equal(expectLink ? 1 : 0, result.Links.Count);
        Assert.Empty(result.Ambiguous);
    }

    [Theory]
    [InlineData(1000, Currency.USD, true)]
    [InlineData(999.99, Currency.USD, false)]
    [InlineData(1000, Currency.LBP, false)] // a currency difference is never converted
    public void Fallback_requires_exactly_the_same_amount_and_currency(
        double voucherAmount, Currency voucherCurrency, bool expectLink)
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, amount: (decimal)voucherAmount,
            currency: voucherCurrency, day: 5);

        var result = ReconciliationMatcher.Match([invoice, voucher]);

        Assert.Equal(expectLink ? 1 : 0, result.Links.Count);
    }

    [Fact]
    public void Fallback_does_not_take_an_upstream_already_linked_by_reference()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var citingVoucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 5);
        var silentVoucher = Doc(DocumentType.PaymentVoucher, day: 6); // same amount, no reference

        var result = ReconciliationMatcher.Match([invoice, citingVoucher, silentVoucher]);

        var link = Assert.Single(result.Links);
        Assert.Equal(citingVoucher.Id, link.DownstreamId);
        Assert.Equal(LinkBasis.Reference, link.Basis);
        Assert.Empty(result.Ambiguous);
        Assert.Empty(result.Competing);
    }

    [Fact]
    public void Same_number_under_a_different_vendor_does_not_match()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 5, otherVendor: true);

        var result = ReconciliationMatcher.Match([invoice, voucher]);

        Assert.Empty(result.Links);
        Assert.Empty(result.Ambiguous);
    }

    [Fact]
    public void Cheque_number_matches_even_when_the_bank_counterparty_is_a_different_vendor_row()
    {
        var voucher = Doc(DocumentType.PaymentVoucher, check: "CHK-7");
        var bank = Doc(DocumentType.BankStatement, upstream: "CHK-7", day: 3, otherVendor: true);

        var result = ReconciliationMatcher.Match([voucher, bank]);

        var link = Assert.Single(result.Links);
        Assert.Equal(LinkType.PaymentVoucherToBankStatement, link.Type);
    }

    [Fact]
    public void Two_vendor_rows_for_the_same_company_still_link_through_the_name_rule()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 5) with
        {
            VendorId = Guid.NewGuid(), VendorName = "Acme S.A.R.L.", VendorTaxId = null
        };

        var result = ReconciliationMatcher.Match([invoice, voucher]);

        Assert.Single(result.Links);
    }

    [Fact]
    public void Equal_names_with_different_tax_ids_are_different_companies()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 5) with
        {
            VendorId = Guid.NewGuid(), VendorTaxId = "555" // same name "ACME SARL", other tax ID
        };

        var result = ReconciliationMatcher.Match([invoice, voucher]);

        Assert.Empty(result.Links);
    }

    [Fact]
    public void Two_vouchers_citing_the_same_invoice_are_a_competing_claim_and_nothing_is_linked()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher1 = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 5);
        var voucher2 = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 9);

        var result = ReconciliationMatcher.Match([invoice, voucher1, voucher2]);

        Assert.Empty(result.Links);
        var claim = Assert.Single(result.Competing);
        Assert.Equal(invoice.Id, claim.UpstreamId);
        Assert.Equal(2, claim.DownstreamIds.Count);
    }

    [Fact]
    public void A_voucher_citing_a_number_held_by_two_invoices_is_ambiguous_and_nothing_is_linked()
    {
        var invoice1 = Doc(DocumentType.Invoice, number: "INV-1");
        var invoice2 = Doc(DocumentType.Invoice, number: "inv 1", day: 2); // duplicate upload of the same number
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 5);

        var result = ReconciliationMatcher.Match([invoice1, invoice2, voucher]);

        Assert.Empty(result.Links);
        var match = Assert.Single(result.Ambiguous);
        Assert.Equal(LinkBasis.Reference, match.Basis);
        Assert.Equal(2, match.UpstreamCandidateIds.Count);
    }
    
        [Fact]
        public void Two_Other_currency_documents_with_equal_amounts_are_never_fallback_linked()
        {
            // EUR on one, GBP on the other would both be stored as Other: the fallback must not treat them as equal
            var invoice = Doc(DocumentType.Invoice, number: "INV-1", currency: Currency.Other);
            var voucher = Doc(DocumentType.PaymentVoucher, day: 5, currency: Currency.Other); // no reference
    
            var result = ReconciliationMatcher.Match([invoice, voucher]);
    
            Assert.Empty(result.Links);
            Assert.Empty(result.Ambiguous);
        }
    
        [Fact]
        public void An_Other_currency_pair_still_links_by_a_stated_reference()
        {
            var invoice = Doc(DocumentType.Invoice, number: "INV-1", currency: Currency.Other);
            var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 5, currency: Currency.Other);
    
            var result = ReconciliationMatcher.Match([invoice, voucher]);
    
            var link = Assert.Single(result.Links);
            Assert.Equal(LinkBasis.Reference, link.Basis);
        }
}