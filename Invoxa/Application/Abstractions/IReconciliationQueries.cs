using Application.Common;
using Application.Explanation;
using Application.Features.Reconciliation.Queries.GetCase;
using Application.Features.Reconciliation.Queries.GetExclusions;
using Application.Features.Reconciliation.Queries.ListCases;
using Domain.Enums;

namespace Application.Abstractions;

public interface IReconciliationQueries
{
    Task<PagedResult<CaseListItemDto>> ListCasesAsync(
        ReconciliationStatus? status, Guid? documentId, int page, int pageSize, CancellationToken ct);

    Task<CaseDetailDto?> GetCaseAsync(Guid id, CancellationToken ct);
    
    // Values only, in chain order: the input the AI explanation is built from.
    Task<IReadOnlyList<ExplanationDocument>> GetDocumentsForExplanationAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct);

    // Pairs a person excluded that involve this document (the candidate picker hides them), newest first.
    Task<IReadOnlyList<ExclusionDto>> GetExclusionsAsync(Guid documentId, CancellationToken ct);
}