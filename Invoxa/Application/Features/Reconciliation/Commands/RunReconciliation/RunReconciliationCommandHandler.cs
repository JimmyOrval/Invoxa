using Application.Abstractions;
using Application.Reconciliation;
using MediatR;

namespace Application.Features.Reconciliation.Commands.RunReconciliation;

// Matching is plain code, never the AI. This handler only wires load > pure functions > apply.
public sealed class RunReconciliationCommandHandler(IReconciliationRepository repository)
    : IRequestHandler<RunReconciliationCommand, ReconciliationSummary>
{
    public async Task<ReconciliationSummary> Handle(RunReconciliationCommand request, CancellationToken ct)
    {
        var snapshot = await repository.LoadAsync(ct);

        var matching = ReconciliationMatcher.Match(snapshot.Documents, snapshot.Confirmed, snapshot.Forbidden);
        var plan = ReconciliationPlanner.Plan(
            CaseBuilder.Build(snapshot.Documents, matching.Links),
            DiscrepancyDetector.Detect(snapshot.Documents, matching),
            snapshot.Cases,
            snapshot.Discrepancies,
            Guid.NewGuid);

        // Idempotent: when nothing differs, nothing is written.
        if (!plan.IsEmpty)
            await repository.ApplyAsync(plan, ct);

        return new ReconciliationSummary(
            CasesCreated: plan.Cases.Count(c => c.IsNew),
            CasesChanged: plan.Cases.Count(c => !c.IsNew),
            CasesDeleted: plan.CasesToDelete.Count,
            DiscrepanciesRaised: plan.DiscrepanciesToAdd.Count,
            DocumentsClosed: plan.DocumentsToClose.Count);
    }
}