using Domain.Enums;

namespace Application.Extraction;

public readonly record struct ExtractedField<T>(T Value, double Confidence, FieldSource Source);
public sealed record ExtractedLine(string Description, decimal Quantity, decimal UnitPrice);

public abstract record ExtractionOutcome;
public sealed record WrongDocumentType(string Reason) : ExtractionOutcome;
public sealed record ExtractedDocument(
    ExtractedField<string?> VendorName, ExtractedField<string?> VendorTaxId,
    ExtractedField<string?> DocumentNumber, ExtractedField<DateOnly?> IssueDate,
    ExtractedField<decimal?> TotalAmount, ExtractedField<Currency?> Currency,
    ExtractedField<string?> UpstreamReferenceNumber, ExtractedField<string?> CheckNumber,
    IReadOnlyList<ExtractedLine> LineItems, Dictionary<string, string> ExtraFields,
    ImageQuality ImageQuality) : ExtractionOutcome;