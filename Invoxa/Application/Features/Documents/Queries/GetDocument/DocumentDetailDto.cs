using Application.Review;
using Domain.Enums;

namespace Application.Features.Documents.Queries.GetDocument;

public sealed record DocumentDetailDto(
    Guid Id,
    DocumentType Type,
    DocumentStatus Status,
    ExtractionStatus ExtractionStatus,
    string? ExtractionError,
    string? RejectionReason,
    ImageQuality? ImageQuality,
    DateTimeOffset CreatedAt,
    // extracted, then human-corrected text
    string? VendorName,
    string? VendorTaxId,
    // linked master record: null until the document is Verified
    VendorDto? Vendor,
    string? DocumentNumber,
    DateOnly? IssueDate,
    decimal? TotalAmount,
    Currency? Currency,
    string? UpstreamReferenceNumber,
    string? CheckNumber,
    IReadOnlyDictionary<string, string> ExtraFields,
    IReadOnlyList<LineItemDto> LineItems,
    IReadOnlyList<FieldReviewDto> FieldReviews)
{
    // Computed by the handler at read time and never stored: flags depend on rules
    // that will change, and a stored flag would go stale the moment a field is corrected.
    public IReadOnlyList<ReviewFlag> Flags { get; init; } = [];
    
    public uint Version { get; init; }
}
 
public sealed record VendorDto(Guid Id, string Name, string? TaxId);
 
public sealed record LineItemDto(string Description, decimal Quantity, decimal UnitPrice);
 
public sealed record FieldReviewDto(
    string FieldName,
    string? AiValue,
    double Confidence,
    FieldSource Source,
    bool WasCorrected,
    string? CorrectedValue);