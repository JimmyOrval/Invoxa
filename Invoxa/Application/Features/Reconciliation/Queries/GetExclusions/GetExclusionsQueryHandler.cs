using Application.Abstractions;
using MediatR;

namespace Application.Features.Reconciliation.Queries.GetExclusions;

public sealed class GetExclusionsQueryHandler(IReconciliationQueries queries)
    : IRequestHandler<GetExclusionsQuery, IReadOnlyList<ExclusionDto>>
{
    public Task<IReadOnlyList<ExclusionDto>> Handle(GetExclusionsQuery request, CancellationToken ct) =>
        queries.GetExclusionsAsync(request.DocumentId, ct);
}