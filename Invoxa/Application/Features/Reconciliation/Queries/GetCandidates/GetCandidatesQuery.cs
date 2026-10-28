using MediatR;

namespace Application.Features.Reconciliation.Queries.GetCandidates;

public sealed record GetCandidatesQuery(Guid DocumentId) : IRequest<CandidatesDto>;