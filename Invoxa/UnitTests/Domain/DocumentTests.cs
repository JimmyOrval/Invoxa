using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using Domain.Records;

namespace UnitTests.Domain;

public class DocumentTests
{
    private static Document NewDoc() => new(Guid.NewGuid(), DocumentType.Invoice, "documents/x.pdf");

    private static Document ExtractedDoc()
    {
        var d = NewDoc();
        d.StartExtraction();
        d.ApplyExtractedFields("ACME SARL", null, "INV-1", new DateOnly(2026, 9, 1), 100m, Currency.USD,
            "PO-1", null, null, [new LineItemData("Widget", 2, 50m)]);
        return d;
    }

    [Fact]
    public void Extraction_never_verifies_the_document()
        => Assert.Equal(DocumentStatus.Pending, ExtractedDoc().Status);

    [Fact]
    public void Cannot_verify_before_extraction_completes()
        => Assert.Throws<BusinessRuleException>(() => NewDoc().Verify(Guid.NewGuid()));

    [Fact]
    public void Cannot_verify_after_extraction_failed()
    {
        var d = NewDoc();
        d.StartExtraction();
        d.MarkExtractionFailed("rate limited");
        Assert.Throws<BusinessRuleException>(() => d.Verify(Guid.NewGuid()));
    }

    [Fact]
    public void Verified_document_cannot_be_rejected_or_verified_again()
    {
        var d = ExtractedDoc();
        d.Verify(Guid.NewGuid());
        Assert.Throws<BusinessRuleException>(() => d.Reject("late"));
        Assert.Throws<BusinessRuleException>(() => d.Verify(Guid.NewGuid()));
    }

    [Fact]
    public void Only_verified_documents_can_be_closed()
    {
        Assert.Throws<BusinessRuleException>(() => ExtractedDoc().Close());
        var d = ExtractedDoc();
        d.Verify(Guid.NewGuid());
        d.Close();
        Assert.Equal(DocumentStatus.Closed, d.Status);
    }

    [Fact]
    public void Rejection_requires_a_reason_and_stores_it()
    {
        Assert.Throws<ArgumentException>(() => NewDoc().Reject("  "));
        var d = NewDoc();
        d.Reject("Not an invoice");
        Assert.Equal("Not an invoice", d.RejectionReason);
    }

    [Fact]
    public void Hangfire_retry_after_a_crash_does_not_duplicate_line_items()
    {
        var d = NewDoc();
        // first attempt crashes mid-job, stuck in Processing
        d.StartExtraction();
        // retry is allowed        
        d.StartExtraction();
        d.ApplyExtractedFields(null, null, "INV-1", null, 100m, Currency.USD, null, null, null,
            [new LineItemData("A", 1, 10m), new LineItemData("B", 1, 90m)]);
        Assert.Equal(2, d.LineItems.Count);
    }

    [Fact]
    public void Completed_extraction_cannot_be_rerun()
        => Assert.Throws<BusinessRuleException>(() => ExtractedDoc().StartExtraction());
    
    [Theory]
    [InlineData(DocumentType.Invoice, 1)]
    [InlineData(DocumentType.PurchaseOrder, 1)]
    [InlineData(DocumentType.PaymentVoucher, 0)]
    [InlineData(DocumentType.BankStatement, 0)]
    public void Line_items_are_kept_only_for_invoices_and_purchase_orders(DocumentType type, int expected)
    {
        var d = new Document(Guid.NewGuid(), type, "documents/x.pdf");
        d.StartExtraction();
        d.ApplyExtractedFields(null, null, "N-1", null, 10m, Currency.USD, null, null, null,
            [new LineItemData("Widget", 1, 10m)]);
        Assert.Equal(expected, d.LineItems.Count);
    }
    
    [Fact]
    public void Cannot_verify_while_a_required_field_is_missing()
    {
        var d = NewDoc();
        d.StartExtraction();
        d.ApplyExtractedFields("ACME", null, null, null, 100m, Currency.USD, null, null, null, []);

        var ex = Assert.Throws<BusinessRuleException>(() => d.Verify(Guid.NewGuid()));

        Assert.Contains("DocumentNumber", ex.Message);
        Assert.Contains("IssueDate", ex.Message);
        // a refused verify changes nothing
        Assert.Equal(DocumentStatus.Pending, d.Status);
        Assert.Null(d.VendorId);
    }
    
    [Fact]
    public void Only_a_failed_extraction_on_a_pending_document_can_be_retried()
    {
        var d = NewDoc();
        Assert.Throws<BusinessRuleException>(d.RetryExtraction);       // still Queued

        d.StartExtraction();
        Assert.Throws<BusinessRuleException>(d.RetryExtraction);       // Processing

        d.MarkExtractionFailed("rate limited");
        d.RetryExtraction();
        Assert.Equal(ExtractionStatus.Queued, d.ExtractionStatus);
        Assert.Null(d.ExtractionError);

        var completed = ExtractedDoc();
        Assert.Throws<BusinessRuleException>(completed.RetryExtraction);   // Completed

        var rejected = NewDoc();
        rejected.StartExtraction();
        rejected.MarkExtractionFailed("x");
        rejected.Reject("junk");
        Assert.Throws<BusinessRuleException>(rejected.RetryExtraction);    // Rejected
    }
}