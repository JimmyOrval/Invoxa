using MediatR;

namespace Application.Features.Reconciliation.Queries.GetCase;

public sealed record GetCaseQuery(Guid Id) : IRequest<CaseDetailDto>;