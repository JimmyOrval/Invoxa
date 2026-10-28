using Domain.Enums;

namespace Application.Features.Reconciliation.Queries.GetCandidates;

public sealed record CandidatesDto(
    IReadOnlyList<CandidateDto> Upstream,    // documents this one could be linked TO (earlier in the chain)
    IReadOnlyList<CandidateDto> Downstream); // documents that could be linked to THIS one (later in the chain)

// DaysAfterUpstream: downstream date minus upstream date (negative = dated before its upstream).
// LinkedElsewhere: confirming would take this candidate from its current partner.
public sealed record CandidateDto(
    Guid Id,
    DocumentType Type,
    string VendorName,
    string? DocumentNumber,
    DateOnly IssueDate,
    decimal TotalAmount,
    Currency Currency,
    bool SameVendor,
    bool AmountMatches,
    int DaysAfterUpstream,
    bool LinkedElsewhere);