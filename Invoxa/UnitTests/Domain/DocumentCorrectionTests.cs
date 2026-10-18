using Domain.Enums;
using Domain.Exceptions;
using UnitTests.Application;

namespace UnitTests.Domain;

public class DocumentCorrectionTests
{
    private static readonly Guid User = Guid.NewGuid();

    [Fact]
    public void Correction_keeps_the_original_ai_value_and_records_who_corrected()
    {
        var doc = TestDocuments.ExtractedInvoice();

        var correction = doc.CorrectTotalAmount(105m, User, confirmLargeChange: false);

        Assert.NotNull(correction);
        Assert.Equal(105m, doc.TotalAmount);
        var review = doc.FieldReviews.Single(r => r.FieldName == "TotalAmount");
        Assert.Equal("100", review.AiValue);
        Assert.Equal("105", review.CorrectedValue);
        Assert.Equal(User, review.CorrectedByUserId);
        Assert.True(review.WasCorrected);
    }

    [Fact]
    public void Large_change_needs_confirmation_and_a_refused_change_leaves_everything_untouched()
    {
        var doc = TestDocuments.ExtractedInvoice();

        Assert.Throws<ConfirmationRequiredException>(() =>
            doc.CorrectTotalAmount(1000m, User, false));

        Assert.Equal(100m, doc.TotalAmount);
        Assert.False(doc.FieldReviews.Single(
            r => r.FieldName == "TotalAmount").WasCorrected);

        doc.CorrectTotalAmount(1000m, User, confirmLargeChange: true);
        Assert.Equal(1000m, doc.TotalAmount);
    }

    [Fact]
    public void Only_a_pending_document_can_be_corrected()
    {
        var doc = TestDocuments.ExtractedInvoice();
        doc.Verify(Guid.NewGuid());

        Assert.Throws<BusinessRuleException>(() =>
            doc.CorrectTotalAmount(105m, User, false));
    }

    [Fact]
    public void Correcting_to_the_same_value_is_a_no_op()
    {
        var doc = TestDocuments.ExtractedInvoice();

        Assert.Null(doc.CorrectText(CorrectableField.DocumentNumber, "INV-1", User));
        Assert.False(doc.FieldReviews.Single(
            r => r.FieldName == "DocumentNumber").WasCorrected);
    }

    [Fact]
    public void A_check_number_cannot_be_set_on_an_invoice()
    {
        var doc = TestDocuments.ExtractedInvoice();

        Assert.Throws<BusinessRuleException>(() =>
            doc.CorrectText(CorrectableField.CheckNumber, "123", User));
    }
    
    [Fact]
    public void Correcting_the_vendor_keeps_the_AI_value_and_never_links_a_master_vendor()
    {
        var doc = TestDocuments.ExtractedInvoice();
        var userId = Guid.NewGuid();

        var correction = doc.CorrectText(CorrectableField.Vendor, "  ACME Trading SARL ", userId);

        Assert.NotNull(correction);
        Assert.Equal("ACME Trading SARL", doc.VendorName);
        Assert.Null(doc.VendorId);                       // only Verify links a Vendor row
        var review = doc.FieldReviews.Single(r => r.FieldName == "Vendor");
        Assert.Equal("ACME SARL", review.AiValue);       // original untouched
        Assert.True(review.WasCorrected);
        Assert.Equal("ACME Trading SARL", review.CorrectedValue);
    }
}