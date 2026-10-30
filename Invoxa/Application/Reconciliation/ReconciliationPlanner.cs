using Domain.Enums;

namespace Application.Reconciliation;

// Pure function. Compares the computed groups and findings with what is stored and returns only the
// difference, so running reconciliation twice in a row yields an empty plan the second time.
public static class ReconciliationPlanner
{
    public static ReconciliationPlan Plan(
        IReadOnlyList<CaseGroup> groups,
        IReadOnlyList<DiscrepancyFinding> findings,
        IReadOnlyList<StoredCase> storedCases,
        IReadOnlyList<StoredDiscrepancy> storedDiscrepancies,
        Func<Guid> newId)
    {
        // 1. Case identity: a group takes over the stored case it overlaps most.
        var assigned = AssignStoredCases(groups, storedCases);

        var caseIds = new Guid[groups.Count];
        var caseOfDocument = new Dictionary<Guid, Guid>();

        for (var i = 0; i < groups.Count; i++)
        {
            caseIds[i] = assigned.TryGetValue(i, out var assignedCase) ? assignedCase.Id : newId();
            foreach (var doc in groups[i].Documents)
                caseOfDocument[doc.Id] = caseIds[i];
        }

        // 2. Discrepancies. The fingerprint is the identity of "the same facts".
        var storedByFingerprint = storedDiscrepancies.ToDictionary(d => d.Fingerprint);
        var currentFingerprints = new HashSet<string>();
        var openPerCase = new Dictionary<Guid, int>();
        var toAdd = new List<PlannedDiscrepancy>();
        var toMove = new List<DiscrepancyMove>();
        var toRemove = new List<Guid>();

        // DistinctBy: the database has a unique index on the fingerprint; never plan the same facts twice.
        foreach (var finding in findings.DistinctBy(f => f.Fingerprint))
        {
            var caseId = caseOfDocument[finding.DocumentId];
            currentFingerprints.Add(finding.Fingerprint);

            var isOpen = true;
            if (storedByFingerprint.TryGetValue(finding.Fingerprint, out var existing))
            {
                // Same facts: keep the stored row (and any human decision on it), only re-home it if needed.
                if (existing.CaseId != caseId)
                    toMove.Add(new DiscrepancyMove(existing.Id, caseId));
                isOpen = existing.Status == DiscrepancyStatus.Open;
            }
            else
            {
                toAdd.Add(new PlannedDiscrepancy(caseId, finding));
            }

            if (isOpen)
                openPerCase[caseId] = openPerCase.GetValueOrDefault(caseId) + 1;
        }

        foreach (var leftover in storedDiscrepancies.Where(d => !currentFingerprints.Contains(d.Fingerprint)))
        {
            if (leftover.Status == DiscrepancyStatus.Open)
            {
                toRemove.Add(leftover.Id); // the facts no longer hold
            }
            else if (caseOfDocument.TryGetValue(leftover.DocumentId, out var home))
            {
                // A human decision is history: keep it, but never leave it pointing at a deleted case.
                if (home != leftover.CaseId)
                    toMove.Add(new DiscrepancyMove(leftover.Id, home));
            }
            else if (leftover.CaseId is not null)
            {
                // The anchor is not part of reconciliation right now (it was reopened). A human decision is
                // never deleted: it goes dormant and is re-homed when the anchor is verified again.
                toMove.Add(new DiscrepancyMove(leftover.Id, null));
            }
        }

        // 3. Cases: status, changed slots, and which documents become Closed.
        var plannedCases = new List<PlannedCase>();
        var toClose = new List<Guid>();

        for (var i = 0; i < groups.Count; i++)
        {
            var group = groups[i];
            var status = CaseStatusEvaluator.Evaluate(group.Documents, openPerCase.GetValueOrDefault(caseIds[i]));

            assigned.TryGetValue(i, out var current);
            var unchanged = current is not null
                            && current.Status == status
                            && current.PurchaseOrderId == group.PurchaseOrderId
                            && current.InvoiceId == group.InvoiceId
                            && current.PaymentVoucherId == group.PaymentVoucherId
                            && current.BankStatementId == group.BankStatementId;

            if (!unchanged)
                plannedCases.Add(new PlannedCase(
                    caseIds[i], current is null,
                    group.PurchaseOrderId, group.InvoiceId, group.PaymentVoucherId, group.BankStatementId,
                    status));

            if (status == ReconciliationStatus.FullyReconciled)
                toClose.AddRange(group.Documents.Where(d => !d.IsClosed).Select(d => d.Id));
        }

        var kept = assigned.Values.Select(c => c.Id).ToHashSet();
        var toDelete = storedCases.Where(c => !kept.Contains(c.Id)).Select(c => c.Id).ToList();

        return new ReconciliationPlan(plannedCases, toDelete, toAdd, toMove, toRemove, toClose);
    }

    // One-to-one: each group keeps at most one stored case and each stored case serves at most one group.
    // Largest overlap first; ties broken by the smallest case id so the outcome is deterministic.
    private static Dictionary<int, StoredCase> AssignStoredCases(
        IReadOnlyList<CaseGroup> groups, IReadOnlyList<StoredCase> storedCases)
    {
        var candidates = new List<(int Group, StoredCase Case, int Overlap)>();

        for (var i = 0; i < groups.Count; i++)
        {
            var ids = groups[i].Documents.Select(d => d.Id).ToHashSet();
            foreach (var stored in storedCases)
            {
                var overlap = SlotIds(stored).Count(ids.Contains);
                if (overlap > 0) candidates.Add((i, stored, overlap));
            }
        }

        var result = new Dictionary<int, StoredCase>();
        var usedCases = new HashSet<Guid>();

        foreach (var c in candidates.OrderByDescending(c => c.Overlap).ThenBy(c => c.Case.Id).ThenBy(c => c.Group))
        {
            if (result.ContainsKey(c.Group) || !usedCases.Add(c.Case.Id)) continue;
            result[c.Group] = c.Case;
        }

        return result;
    }

    private static IEnumerable<Guid> SlotIds(StoredCase c)
    {
        Guid?[] slots = [c.PurchaseOrderId, c.InvoiceId, c.PaymentVoucherId, c.BankStatementId];
        return slots.Where(s => s.HasValue).Select(s => s!.Value);
    }
}