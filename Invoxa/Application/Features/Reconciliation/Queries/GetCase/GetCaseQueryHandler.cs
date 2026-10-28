using Application.Abstractions;
using Application.Exceptions;
using MediatR;

namespace Application.Features.Reconciliation.Queries.GetCase;

public sealed class GetCaseQueryHandler(IReconciliationQueries queries)
    : IRequestHandler<GetCaseQuery, CaseDetailDto>
{
    public async Task<CaseDetailDto> Handle(GetCaseQuery request, CancellationToken ct) =>
        await queries.GetCaseAsync(request.Id, ct)
        ?? throw new NotFoundException("Case", request.Id);
}