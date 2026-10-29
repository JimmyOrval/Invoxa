using Application.Explanation;
using Domain.Enums;

namespace UnitTests.Application;

public class DiscrepancyFactsBuilderTests
{
    private static ExplanationDocument Doc(
        DocumentType type, decimal? amount, Currency? currency = Currency.USD, DateOnly? date = null) =>
        new(
            type,
            "Acme",
            "X-1",
            date ?? new DateOnly(2026, 10, 1),
            amount,
            currency,
            null,
            null);

    private static ExplanationInput Mismatch(params ExplanationDocument[] docs) =>
        new(DiscrepancyType.AmountMismatch, LinkType.InvoiceToPaymentVoucher, "INV-1", docs);

    [Fact]
    public void Amount_difference_is_computed_by_code_and_roles_follow_the_link_not_the_order()
    {
        // voucher listed first on purpose: roles come from LinkType
        var facts = DiscrepancyFactsBuilder.Build(Mismatch(
            Doc(DocumentType.PaymentVoucher, 1000m),
            Doc(DocumentType.Invoice, 1200m)));

        Assert.Equal("200.00 USD", facts.Computed.Single(c =>
            c.Name == "amount_difference").Value);
        
        Assert.Equal("Invoice", facts.Computed.Single(c =>
            c.Name == "larger_amount_on").Value);
    }

    [Fact]
    public void A_currency_difference_is_reported_and_never_converted_or_subtracted()
    {
        var facts = DiscrepancyFactsBuilder.Build(Mismatch(
            Doc(DocumentType.Invoice, 1000m, Currency.USD),
            Doc(DocumentType.PaymentVoucher, 1000m, Currency.LBP)));

        Assert.Contains(facts.Computed, c => c.Name == "currency_differs");
        Assert.DoesNotContain(facts.Computed, c => c.Name == "amount_difference");
    }

    [Fact]
    public void Other_currency_amounts_are_never_compared()
    {
        var facts = DiscrepancyFactsBuilder.Build(Mismatch(
            Doc(DocumentType.Invoice, 1000m, Currency.Other),
            Doc(DocumentType.PaymentVoucher, 900m, Currency.Other)));

        Assert.Contains(facts.Computed, c => c.Name == "amounts_not_compared");
        Assert.DoesNotContain(facts.Computed, c => c.Name == "amount_difference");
    }

    [Fact]
    public void Date_anomaly_states_how_many_days_the_downstream_document_is_early()
    {
        var input = new ExplanationInput(
            DiscrepancyType.DateAnomaly,
            LinkType.InvoiceToPaymentVoucher,
            null,
            [
                Doc(DocumentType.Invoice, 1000m, date: new DateOnly(2026, 10, 10)),
            Doc(DocumentType.PaymentVoucher, 1000m, date: new DateOnly(2026, 10, 1))
            ]);

        var facts = DiscrepancyFactsBuilder.Build(input);

        Assert.Equal("PaymentVoucher is dated 9 day(s) before Invoice",
            facts.Computed.Single(c => c.Name == "dated_before").Value);
    }
    
    [Fact]
    public void Duplicate_reference_counts_documents_per_type_so_the_upstream_is_not_mistaken_for_a_claimant()
    {
        var input = new ExplanationInput(DiscrepancyType.DuplicateReference, LinkType.InvoiceToPaymentVoucher, "INV-1",
        [
            Doc(DocumentType.Invoice, 1000m),
                Doc(DocumentType.PaymentVoucher, 1000m),
                Doc(DocumentType.PaymentVoucher, 1000m)
        ]);

        var facts = DiscrepancyFactsBuilder.Build(input);

        Assert.Equal("Invoice: 1, PaymentVoucher: 2",
            facts.Computed.Single(c => c.Name == "documents_involved").Value);
    }
}