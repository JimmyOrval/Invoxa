using Application.Abstractions;
using Application.Common;
using MediatR;

namespace Application.Features.Reconciliation.Queries.ListCases;

public sealed class ListCasesQueryHandler(IReconciliationQueries queries)
    : IRequestHandler<ListCasesQuery, PagedResult<CaseListItemDto>>
{
    public Task<PagedResult<CaseListItemDto>> Handle(ListCasesQuery request, CancellationToken ct) =>
        queries.ListCasesAsync(request.Status, request.DocumentId, request.Page, request.PageSize, ct);
}