using MediatR;

namespace Application.Features.Reconciliation.Commands.RunReconciliation;

public sealed record RunReconciliationCommand : IRequest<ReconciliationSummary>;

// What one run changed. All zeros means the stored state was already up to date.
public sealed record ReconciliationSummary(
    int CasesCreated, int CasesChanged, int CasesDeleted, int DiscrepanciesRaised, int DocumentsClosed);