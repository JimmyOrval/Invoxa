using MediatR;

namespace Application.Features.Reconciliation.Commands.ResolveDiscrepancy;

public sealed record ResolveDiscrepancyCommand(Guid DiscrepancyId, string Note) : IRequest;