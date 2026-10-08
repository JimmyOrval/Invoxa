using Domain.Enums;

namespace Application.Features.Documents.Queries.ListDocuments;

public sealed record DocumentListItemDto(
    Guid Id,
    DocumentType Type,
    DocumentStatus Status,
    ExtractionStatus ExtractionStatus,
    string? VendorName,
    string? DocumentNumber,
    DateOnly? IssueDate,
    decimal? TotalAmount,
    Currency? Currency,
    DateTimeOffset CreatedAt);