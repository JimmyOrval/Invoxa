using Application.Features.Reconciliation.Commands.ExplainDiscrepancy;
using Application.Reconciliation;
using Domain.Enums;

namespace Application.Features.Reconciliation.Queries.GetCase;

public sealed record CaseDetailDto(
    Guid Id,
    ReconciliationStatus Status,
    DateTimeOffset CreatedAt,
    IReadOnlyList<CaseDocumentDto> Documents,   // chain order: PO, Invoice, Voucher, Bank
    IReadOnlyList<CaseLinkDto> Links,
    IReadOnlyList<DiscrepancyDto> Discrepancies);

public sealed record CaseDocumentDto(
    Guid Id,
    DocumentType Type,
    DocumentStatus Status,
    string? VendorName,
    string? DocumentNumber,
    DateOnly? IssueDate,
    decimal? TotalAmount,
    Currency? Currency,
    string? UpstreamReferenceNumber,
    string? CheckNumber);

// Basis tells the reviewer how strong the evidence is: Reference (stated number), Fallback
// (vendor + amount + date) or Manual (a human linked it).
public sealed record CaseLinkDto(LinkType Type, Guid UpstreamId, Guid DownstreamId, LinkBasis Basis);

// Facts only: the documents involved and the numbers cited. The values come from the documents themselves.
// Explanation is the AI wording stored by "Explain this" (null until someone pressed it). It is one language
// per row; the UI must label it AI-generated and show the real values beside it.
public sealed record DiscrepancyDto(
    Guid Id,
    DiscrepancyType Type,
    LinkType Link,
    DiscrepancyStatus Status,
    Guid DocumentId,
    IReadOnlyList<Guid> RelatedDocumentIds,
    string? Reference,
    string? ResolutionNote,
    Guid? ResolvedByUserId,
    string? ResolvedByName,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset DetectedAt,
    ExplanationDto? Explanation);