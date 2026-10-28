using Application.Common;
using Domain.Enums;
using MediatR;

namespace Application.Features.Reconciliation.Queries.ListCases;

public sealed record ListCasesQuery(
    ReconciliationStatus? Status, Guid? DocumentId, int Page = 1, int PageSize = 20)
    : IRequest<PagedResult<CaseListItemDto>>;