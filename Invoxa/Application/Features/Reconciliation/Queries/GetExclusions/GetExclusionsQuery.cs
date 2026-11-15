using MediatR;

namespace Application.Features.Reconciliation.Queries.GetExclusions;

public sealed record GetExclusionsQuery(Guid DocumentId) : IRequest<IReadOnlyList<ExclusionDto>>;