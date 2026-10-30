using Domain.Enums;

namespace Application.Reconciliation;

// What is stored today, as plain records so the planner stays pure (3.4b maps entities to these).
public sealed record StoredCase(
    Guid Id, Guid? PurchaseOrderId, Guid? InvoiceId, Guid? PaymentVoucherId, Guid? BankStatementId,
    ReconciliationStatus Status);

// CaseId is null for a dormant decision (its anchor document was reopened)
public sealed record StoredDiscrepancy(
    Guid Id, Guid? CaseId, Guid DocumentId, string Fingerprint, DiscrepancyStatus Status);

// A case that is new or changed (slots or status). Unchanged cases are not listed.
public sealed record PlannedCase(
    Guid CaseId, bool IsNew,
    Guid? PurchaseOrderId, Guid? InvoiceId, Guid? PaymentVoucherId, Guid? BankStatementId,
    ReconciliationStatus Status);

public sealed record PlannedDiscrepancy(Guid CaseId, DiscrepancyFinding Finding);

// CaseId null = detach (the decision goes dormant); otherwise re-home it to that case
public sealed record DiscrepancyMove(Guid DiscrepancyId, Guid? CaseId);

// The difference between the computed state and the stored state. An empty plan means "nothing to do".
public sealed record ReconciliationPlan(
    IReadOnlyList<PlannedCase> Cases,
    IReadOnlyList<Guid> CasesToDelete,
    IReadOnlyList<PlannedDiscrepancy> DiscrepanciesToAdd,
    IReadOnlyList<DiscrepancyMove> DiscrepanciesToMove,
    IReadOnlyList<Guid> DiscrepanciesToRemove,
    IReadOnlyList<Guid> DocumentsToClose)
{
    public bool IsEmpty =>
        Cases.Count == 0 && CasesToDelete.Count == 0 && DiscrepanciesToAdd.Count == 0
        && DiscrepanciesToMove.Count == 0 && DiscrepanciesToRemove.Count == 0 && DocumentsToClose.Count == 0;
}