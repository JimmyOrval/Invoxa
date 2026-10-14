using Application.Review;
using Domain.Enums;

namespace UnitTests.Application;

public class ReviewFlagEvaluatorTests
{
    private static readonly DateOnly Today = new(2026, 10, 11);

    private static readonly string[] FieldNames =
    [
        "Vendor", "VendorTaxId", "DocumentNumber", "IssueDate",
        "TotalAmount", "Currency", "UpstreamReferenceNumber", "CheckNumber"
    ];

    private static ReviewInput CleanInvoice() => new(
        DocumentType.Invoice, ImageQuality.Clear, "Acme SARL", "INV-001",
        new DateOnly(2026, 10, 1), 110m, Currency.USD,
        [new ReviewLine(1m, 100m)],
        FieldNames.Select(n => new ReviewFieldInfo(n, 1.0, FieldSource.Printed)).ToList(),
        false);

    [Fact]
    public void Clean_typed_invoice_has_no_flags()
        => Assert.Empty(ReviewFlagEvaluator.Evaluate(CleanInvoice(), Today));

    [Fact]
    public void Unknown_image_quality_means_review()
    {
        var flags = ReviewFlagEvaluator.Evaluate(CleanInvoice()
            with { ImageQuality = null }, Today);
        Assert.Contains(flags, f => f.Code == ReviewFlagCode.ImageQualityDegraded);
    }

    [Fact]
    public void Poor_image_quality_is_flagged_as_poor()
    {
        var flags = ReviewFlagEvaluator.Evaluate(CleanInvoice()
            with { ImageQuality = ImageQuality.Poor }, Today);
        Assert.Contains(flags, f => f.Code == ReviewFlagCode.ImageQualityPoor);
    }

    [Fact]
    public void Handwritten_field_is_flagged_even_with_perfect_confidence()
    {
        var input = CleanInvoice() with
        {
            Fields = [new ReviewFieldInfo("TotalAmount", 1.0, FieldSource.Handwritten)]
        };
        var flags = ReviewFlagEvaluator.Evaluate(input, Today);
        Assert.Contains(flags, f =>
            f is { Code: ReviewFlagCode.HandwrittenField, FieldName: "TotalAmount" });
    }

    [Fact]
    public void Missing_po_reference_is_not_a_flag_but_missing_invoice_number_is()
    {
        // No reference fields exist on the input at all: PO is optional by design.
        Assert.Empty(ReviewFlagEvaluator.Evaluate(CleanInvoice(), Today));

        var flags = ReviewFlagEvaluator.Evaluate(CleanInvoice()
            with { DocumentNumber = null }, Today);
        Assert.Contains(flags, f =>
            f is { Code: ReviewFlagCode.RequiredFieldMissing, FieldName: "DocumentNumber" });
    }

    [Fact]
    public void Total_above_line_sum_is_normal_but_lines_above_total_is_flagged()
    {
        // 100 of lines, total 111 (tax): no flag.
        Assert.Empty(ReviewFlagEvaluator.Evaluate(CleanInvoice()
            with { TotalAmount = 111m }, Today));

        // 100 of lines, total 80: flag.
        var flags = ReviewFlagEvaluator.Evaluate(CleanInvoice()
            with { TotalAmount = 80m }, Today);
        Assert.Contains(flags, f => f.Code == ReviewFlagCode.LineItemsExceedTotal);
    }
    
    [Fact]
    public void Corrected_field_no_longer_carries_ai_reliability_flags()
    {
        var input = CleanInvoice() with
        {
            Fields = [new ReviewFieldInfo(
                "TotalAmount",
                0.4,
                FieldSource.Handwritten,
                WasCorrected: true)]
        };

        Assert.Empty(ReviewFlagEvaluator.Evaluate(input, Today));
    }
}