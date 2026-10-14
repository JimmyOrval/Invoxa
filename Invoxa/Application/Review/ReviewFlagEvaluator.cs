using Domain.Enums;

namespace Application.Review;

public static class ReviewFlagEvaluator
{
    // Secondary signal only: observed model confidence stayed at 0.9-0.95 on wrong digits,
    // but the 0.7 on a doubtful date shows low values are still informative.
    public const double LowConfidenceThreshold = 0.85;

    private const int MaxDocumentAgeYears = 5;
    private const decimal LineSumTolerance = 0.01m; // 1% of the total

    // Callers evaluate only after extraction Completed. A null ImageQuality at that point
    // is treated as Degraded: unknown means review.
    public static IReadOnlyList<ReviewFlag> Evaluate(ReviewInput d, DateOnly today)
    {
        var flags = new List<ReviewFlag>();

        // Required fields
        Require("Vendor", !string.IsNullOrWhiteSpace(d.VendorName));
        if (d.Type is DocumentType.Invoice or DocumentType.PurchaseOrder)
            Require("DocumentNumber", !string.IsNullOrWhiteSpace(d.DocumentNumber));
        Require("IssueDate", d.IssueDate.HasValue);
        Require("TotalAmount", d.TotalAmount.HasValue);
        Require("Currency", d.Currency.HasValue);

        // Plausibility
        if (d.IssueDate is { } date &&
            (date > today.AddDays(1) || date < today.AddYears(-MaxDocumentAgeYears)))
            flags.Add(new ReviewFlag(ReviewFlagCode.ImplausibleDate, "IssueDate"));

        if (d.TotalAmount is { } and <= 0)
            flags.Add(new ReviewFlag(ReviewFlagCode.NonPositiveTotal, "TotalAmount"));

        if (d.Currency == Domain.Enums.Currency.Other)
            flags.Add(new ReviewFlag(ReviewFlagCode.CurrencyOther, "Currency"));

        // Soft: lines exceeding the total cannot be explained by tax or shipping
        if ((d.Type is DocumentType.Invoice or DocumentType.PurchaseOrder)
            && d is { TotalAmount: { } t, Lines.Count: > 0 }
            && d.Lines.All(l => l is { Quantity: not null, UnitPrice: not null }))
        {
            var lineSum = d.Lines.Sum(l => l.Quantity!.Value * l.UnitPrice!.Value);
            if (lineSum - t > t * LineSumTolerance)
                flags.Add(new ReviewFlag(ReviewFlagCode.LineItemsExceedTotal, null));
        }

        // Observable extraction signals
        foreach (var f in d.Fields)
        {
            // A human has already looked at a corrected field, so the AI-reliability signals
            // no longer apply to it. Otherwise the list could never reach "clean".
            if (f.WasCorrected) continue;
            
            if (f.Source == FieldSource.Handwritten)
                flags.Add(new ReviewFlag(ReviewFlagCode.HandwrittenField, f.FieldName));

            if (f.Confidence < LowConfidenceThreshold)
                flags.Add(new ReviewFlag(ReviewFlagCode.LowConfidence, f.FieldName));
        }

        if (d.ImageQuality == ImageQuality.Poor)
            flags.Add(new ReviewFlag(ReviewFlagCode.ImageQualityPoor, null));
        else if (d.ImageQuality != ImageQuality.Clear)
            flags.Add(new ReviewFlag(ReviewFlagCode.ImageQualityDegraded, null));

        if (d.HasPossibleDuplicate)
            flags.Add(new ReviewFlag(ReviewFlagCode.PossibleDuplicate, null));

        return flags;

        void Require(string field, bool present)
        {
            if (!present) flags.Add(new ReviewFlag(ReviewFlagCode.RequiredFieldMissing, field));
        }
    }
}