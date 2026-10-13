namespace Application.Review;

public enum ReviewFlagCode
{
    RequiredFieldMissing,
    ImplausibleDate,
    NonPositiveTotal,
    CurrencyOther,
    LineItemsExceedTotal,
    HandwrittenField,
    ImageQualityDegraded,
    ImageQualityPoor,
    LowConfidence,
    PossibleDuplicate
}

// FieldName is null for document-level flags (image quality, duplicate, line items).
public sealed record ReviewFlag(ReviewFlagCode Code, string? FieldName);