using Application.Reconciliation;
using Domain.Enums;
using static UnitTests.ReconciliationTestDocuments;

namespace UnitTests.Application;

public class CaseStatusEvaluatorTests
{
    [Fact]
    public void Invoice_voucher_and_bank_with_no_PO_cited_is_fully_reconciled()
    {
        var docs = new[]
        {
            Doc(DocumentType.Invoice, number: "INV-1"),
            Doc(DocumentType.PaymentVoucher, upstream: "INV-1", check: "CHK-1"),
            Doc(DocumentType.BankStatement, upstream: "CHK-1")
        };

        Assert.Equal(ReconciliationStatus.FullyReconciled, CaseStatusEvaluator.Evaluate(docs, 0));
    }

    [Fact]
    public void A_cited_PO_must_be_present_for_the_case_to_be_complete()
    {
        var withoutPo = new[]
        {
            Doc(DocumentType.Invoice, number: "INV-1", upstream: "PO-1"),
            Doc(DocumentType.PaymentVoucher, upstream: "INV-1", check: "CHK-1"),
            Doc(DocumentType.BankStatement, upstream: "CHK-1")
        };
        var withPo = withoutPo.Append(Doc(DocumentType.PurchaseOrder, number: "PO-1")).ToArray();

        Assert.Equal(ReconciliationStatus.InProgress, CaseStatusEvaluator.Evaluate(withoutPo, 0));
        Assert.Equal(ReconciliationStatus.FullyReconciled, CaseStatusEvaluator.Evaluate(withPo, 0));
    }

    [Fact]
    public void A_case_still_waiting_for_documents_is_in_progress()
    {
        var docs = new[]
        {
            Doc(DocumentType.Invoice, number: "INV-1"),
            Doc(DocumentType.PaymentVoucher, upstream: "INV-1")
        };

        Assert.Equal(ReconciliationStatus.InProgress, CaseStatusEvaluator.Evaluate(docs, 0));
    }

    [Fact]
    public void An_open_discrepancy_overrides_completeness()
    {
        var docs = new[]
        {
            Doc(DocumentType.Invoice, number: "INV-1"),
            Doc(DocumentType.PaymentVoucher, upstream: "INV-1", check: "CHK-1"),
            Doc(DocumentType.BankStatement, upstream: "CHK-1")
        };

        Assert.Equal(ReconciliationStatus.HasDiscrepancy, CaseStatusEvaluator.Evaluate(docs, 1));
    }
}