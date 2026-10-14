using Domain.Enums;

namespace Application.Review;

public sealed record ReviewInput(
    DocumentType Type,
    ImageQuality? ImageQuality,
    string? VendorName,
    string? DocumentNumber,
    DateOnly? IssueDate,
    decimal? TotalAmount,
    Currency? Currency,
    IReadOnlyList<ReviewLine> Lines,
    IReadOnlyList<ReviewFieldInfo> Fields,
    bool HasPossibleDuplicate);

public sealed record ReviewLine(decimal? Quantity, decimal? UnitPrice);

public sealed record ReviewFieldInfo(
    string FieldName,
    double Confidence,
    FieldSource Source,
    bool WasCorrected = false);