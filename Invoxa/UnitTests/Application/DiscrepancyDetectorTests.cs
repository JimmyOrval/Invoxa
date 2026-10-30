using Application.Reconciliation;
using Domain.Enums;
using static UnitTests.ReconciliationTestDocuments;

namespace UnitTests.Application;

public class DiscrepancyDetectorTests
{
    // Matcher output feeds the detector, as in production; the matcher has its own tests.
    private static IReadOnlyList<DiscrepancyFinding> Run(params ReconciliationDocument[] docs) =>
        DiscrepancyDetector.Detect(docs, ReconciliationMatcher.Match(docs));

    [Fact]
    public void A_clean_chain_has_no_findings()
    {
        var po = Doc(DocumentType.PurchaseOrder, number: "PO-1");
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", upstream: "PO-1", day: 5);
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", check: "CHK-1", day: 20);
        var bank = Doc(DocumentType.BankStatement, upstream: "CHK-1", day: 25);

        Assert.Empty(Run(po, invoice, voucher, bank));
    }

    [Fact]
    public void Voucher_amount_different_from_its_invoice_is_an_amount_mismatch()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", amount: 1000m);
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", amount: 950m, day: 5);

        var finding = Assert.Single(Run(invoice, voucher));

        Assert.Equal(DiscrepancyType.AmountMismatch, finding.Type);
        Assert.Equal(LinkType.InvoiceToPaymentVoucher, finding.Link);
        Assert.Equal(voucher.Id, finding.DocumentId);
        Assert.Equal(invoice.Id, Assert.Single(finding.RelatedDocumentIds));
    }

    [Fact]
    public void A_currency_difference_alone_is_an_amount_mismatch()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", amount: 1000m, currency: Currency.USD);
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", amount: 1000m,
            currency: Currency.LBP, day: 5);

        var finding = Assert.Single(Run(invoice, voucher));

        Assert.Equal(DiscrepancyType.AmountMismatch, finding.Type);
    }

    [Fact]
    public void Bank_amount_different_from_its_voucher_is_an_amount_mismatch()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", amount: 1000m, currency: Currency.USD);
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", check: "CHK-1", amount: 1000m);
        var bank = Doc(DocumentType.BankStatement, upstream: "CHK-1", amount: 900m, day: 3);

        var finding = Assert.Single(Run(invoice, voucher, bank));

        Assert.Equal(DiscrepancyType.AmountMismatch, finding.Type);
        Assert.Equal(LinkType.PaymentVoucherToBankStatement, finding.Link);
        Assert.Equal(bank.Id, finding.DocumentId);
    }

    [Fact]
    public void An_invoice_for_less_than_its_PO_is_not_a_discrepancy()
    {
        var po = Doc(DocumentType.PurchaseOrder, number: "PO-1", amount: 1000m);
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", upstream: "PO-1", amount: 800m, day: 5);

        Assert.Empty(Run(po, invoice));
    }

    [Theory]
    [InlineData(10, 5, true)]   // voucher dated before the invoice
    [InlineData(10, 10, false)] // same day is fine
    [InlineData(10, 11, false)]
    public void A_downstream_document_dated_before_its_upstream_is_a_date_anomaly(
        int invoiceDay, int voucherDay, bool expectAnomaly)
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", day: invoiceDay);
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: voucherDay);

        var findings = Run(invoice, voucher);

        if (expectAnomaly)
        {
            var finding = Assert.Single(findings);
            Assert.Equal(DiscrepancyType.DateAnomaly, finding.Type);
            Assert.Equal(voucher.Id, finding.DocumentId);
        }
        else
        {
            Assert.Empty(findings);
        }
    }

    [Fact]
    public void An_invoice_citing_a_PO_that_was_never_uploaded_is_a_missing_link_with_the_cited_number()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", upstream: "PO-9");

        var finding = Assert.Single(Run(invoice));

        Assert.Equal(DiscrepancyType.MissingLink, finding.Type);
        Assert.Equal(LinkType.PurchaseOrderToInvoice, finding.Link);
        Assert.Equal(invoice.Id, finding.DocumentId);
        Assert.Equal("PO-9", finding.Reference);
    }

    [Fact]
    public void An_invoice_with_no_reference_and_no_PO_is_normal()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");

        Assert.Empty(Run(invoice));
    }

    [Fact]
    public void A_bank_record_with_no_voucher_is_a_missing_link_with_nothing_cited()
    {
        var bank = Doc(DocumentType.BankStatement);

        var finding = Assert.Single(Run(bank));

        Assert.Equal(DiscrepancyType.MissingLink, finding.Type);
        Assert.Equal(LinkType.PaymentVoucherToBankStatement, finding.Link);
        Assert.Null(finding.Reference);
    }

    [Fact]
    public void Two_vouchers_for_one_invoice_are_one_duplicate_reference_anchored_on_the_invoice()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher1 = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 5);
        var voucher2 = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 9);

        // Single: the vouchers do not additionally get a MissingLink.
        var finding = Assert.Single(Run(invoice, voucher1, voucher2));

        Assert.Equal(DiscrepancyType.DuplicateReference, finding.Type);
        Assert.Equal(invoice.Id, finding.DocumentId);
        Assert.Equal(2, finding.RelatedDocumentIds.Count);
        Assert.Contains(voucher1.Id, finding.RelatedDocumentIds);
        Assert.Contains(voucher2.Id, finding.RelatedDocumentIds);
    }

    [Fact]
    public void A_number_held_by_two_invoices_is_a_duplicate_reference_anchored_on_the_citing_voucher()
    {
        var invoice1 = Doc(DocumentType.Invoice, number: "INV-1");
        var invoice2 = Doc(DocumentType.Invoice, number: "inv 1", day: 2);
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 5);

        var finding = Assert.Single(Run(invoice1, invoice2, voucher));

        Assert.Equal(DiscrepancyType.DuplicateReference, finding.Type);
        Assert.Equal(voucher.Id, finding.DocumentId);
        Assert.Equal("INV-1", finding.Reference);
        Assert.Equal(2, finding.RelatedDocumentIds.Count);
    }

    [Fact]
    public void The_fingerprint_is_stable_for_the_same_facts_and_changes_when_a_value_changes()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", amount: 1000m);
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", amount: 950m, day: 5);

        var first = Assert.Single(Run(invoice, voucher));
        var again = Assert.Single(Run(invoice, voucher));
        var changed = Assert.Single(Run(invoice, voucher with { TotalAmount = 940m }));

        Assert.Equal(first.Fingerprint, again.Fingerprint);
        Assert.NotEqual(first.Fingerprint, changed.Fingerprint);
    }
    
    [Fact]
    public void A_linked_pair_in_the_Other_currency_is_reported_even_when_the_amounts_are_equal()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", amount: 1000m, currency: Currency.Other);
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", amount: 1000m,
            currency: Currency.Other, day: 5);

        var finding = Assert.Single(Run(invoice, voucher));

        Assert.Equal(DiscrepancyType.AmountMismatch, finding.Type);
        Assert.Equal(LinkType.InvoiceToPaymentVoucher, finding.Link);
        Assert.Equal(voucher.Id, finding.DocumentId);
    }

    [Fact]
    public void A_PO_and_its_invoice_in_the_Other_currency_are_still_not_compared()
    {
        var po = Doc(DocumentType.PurchaseOrder, number: "PO-1", amount: 1000m, currency: Currency.Other);
        var invoice = Doc(DocumentType.Invoice, number: "INV-1", upstream: "PO-1", amount: 1000m,
            currency: Currency.Other, day: 5);

        Assert.Empty(Run(po, invoice));
    }
}