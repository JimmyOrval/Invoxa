using Application.Common;
using Application.Features.Reconciliation.Queries.GetCase;
using Application.Features.Reconciliation.Queries.ListCases;
using Domain.Enums;

namespace Application.Abstractions;

public interface IReconciliationQueries
{
    Task<PagedResult<CaseListItemDto>> ListCasesAsync(
        ReconciliationStatus? status, Guid? documentId, int page, int pageSize, CancellationToken ct);

    Task<CaseDetailDto?> GetCaseAsync(Guid id, CancellationToken ct);
}