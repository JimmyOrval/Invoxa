using MediatR;

namespace Application.Features.Reconciliation.Commands.DismissDiscrepancy;

public sealed record DismissDiscrepancyCommand(Guid DiscrepancyId, string Note) : IRequest;