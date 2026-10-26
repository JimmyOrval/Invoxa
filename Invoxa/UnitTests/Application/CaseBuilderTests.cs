using Application.Reconciliation;
using Domain.Enums;
using static UnitTests.ReconciliationTestDocuments;

namespace UnitTests.Application;

public class CaseBuilderTests
{
    [Fact]
    public void A_linked_chain_is_one_case_and_a_lone_document_is_its_own_case()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", check: "CHK-1", day: 5);
        var bank = Doc(DocumentType.BankStatement, upstream: "CHK-1", day: 8);
        var lonePo = Doc(DocumentType.PurchaseOrder, number: "PO-7", otherVendor: true);
        ReconciliationDocument[] docs = [invoice, voucher, bank, lonePo];

        var groups = CaseBuilder.Build(docs, ReconciliationMatcher.Match(docs).Links);

        Assert.Equal(2, groups.Count);
        Assert.Equal(docs.Length, groups.Sum(g => g.Documents.Count)); // every document in exactly one case

        var chain = Assert.Single(groups, g => g.InvoiceId == invoice.Id);
        Assert.Equal(voucher.Id, chain.PaymentVoucherId);
        Assert.Equal(bank.Id, chain.BankStatementId);
        Assert.Null(chain.PurchaseOrderId);

        var lone = Assert.Single(groups, g => g.PurchaseOrderId == lonePo.Id);
        Assert.Null(lone.InvoiceId);
        Assert.Null(lone.PaymentVoucherId);
        Assert.Null(lone.BankStatementId);
    }

    [Fact]
    public void Documents_the_matcher_refused_to_link_stay_in_separate_cases()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher1 = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 5);
        var voucher2 = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 9); // competing claim
        ReconciliationDocument[] docs = [invoice, voucher1, voucher2];

        var groups = CaseBuilder.Build(docs, ReconciliationMatcher.Match(docs).Links);

        Assert.Equal(3, groups.Count);
    }
}