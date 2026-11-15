using Domain.Enums;

namespace Application.Features.Reconciliation.Queries.GetExclusions;

// One pair a person excluded ("Not this one" / Unlink) that involves the asked-about document.
// UpstreamId and DownstreamId are what the undo call needs; the other fields describe the OTHER document.
public sealed record ExclusionDto(
    Guid UpstreamId,
    Guid DownstreamId,
    Guid OtherDocumentId,
    DocumentType Type,
    DocumentStatus Status,
    string? VendorName,
    string? DocumentNumber,
    DateOnly? IssueDate,
    decimal? TotalAmount,
    Currency? Currency,
    DateTimeOffset ExcludedAt);