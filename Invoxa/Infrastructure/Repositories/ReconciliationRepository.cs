using Application.Abstractions;
using Application.Exceptions;
using Application.Reconciliation;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Infrastructure.Repositories;

public class ReconciliationRepository(InvoxaDbContext db) : IReconciliationRepository
{
    public async Task<ReconciliationSnapshot> LoadAsync(CancellationToken ct)
    {
        // Verified AND Closed: both are human-verified, and a Closed document that dropped out of the input
        // would be unlinked by the next recompute.
        var rows = await db.Documents
            .AsNoTracking()
            .Where(d => d.Status == DocumentStatus.Verified || d.Status == DocumentStatus.Closed)
            .Select(d => new
            {
                d.Id, d.Type, d.Status, d.VendorId, d.VendorName, d.VendorTaxId,
                d.DocumentNumber, d.UpstreamReferenceNumber, d.CheckNumber,
                d.TotalAmount, d.Currency, d.IssueDate
            })
            .ToListAsync(ct);

        // Verify's gate guarantees these. If one is missing, that gate was bypassed: fail loudly.
        var documents = rows.Select(r => new ReconciliationDocument(
                r.Id, r.Type,
                r.VendorId ?? throw Broken(r.Id),
                r.VendorName ?? throw Broken(r.Id),
                r.VendorTaxId, r.DocumentNumber, r.UpstreamReferenceNumber, r.CheckNumber,
                r.TotalAmount ?? throw Broken(r.Id),
                r.Currency ?? throw Broken(r.Id),
                r.IssueDate ?? throw Broken(r.Id),
                r.Status == DocumentStatus.Closed))
            .ToList();

        // Oldest decision first: when two confirmed decisions contradict, the first one wins.
        var decisions = await db.Set<LinkDecision>()
            .AsNoTracking()
            .OrderBy(l => l.DecidedAt).ThenBy(l => l.Id)
            .Select(l => new { l.UpstreamDocumentId, l.DownstreamDocumentId, l.Kind })
            .ToListAsync(ct);

        var confirmed = decisions
            .Where(l => l.Kind == LinkDecisionKind.Confirmed)
            .Select(l => new DocumentPair(l.UpstreamDocumentId, l.DownstreamDocumentId))
            .ToList();
        var forbidden = decisions
            .Where(l => l.Kind == LinkDecisionKind.Forbidden)
            .Select(l => new DocumentPair(l.UpstreamDocumentId, l.DownstreamDocumentId))
            .ToList();

        var cases = await db.Set<ReconciliationCase>()
            .AsNoTracking()
            .Select(c => new StoredCase(
                c.Id, c.PurchaseOrderId, c.InvoiceId, c.PaymentVoucherId, c.BankStatementId, c.Status))
            .ToListAsync(ct);

        var discrepancies = await db.Set<Discrepancy>()
            .AsNoTracking()
            .Select(d => new StoredDiscrepancy(d.Id, d.CaseId, d.DocumentId, d.Fingerprint, d.Status))
            .ToListAsync(ct);

        return new ReconciliationSnapshot(documents, confirmed, forbidden, cases, discrepancies);
    }

    public async Task ApplyAsync(ReconciliationPlan plan, CancellationToken ct)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            var existingIds = plan.Cases.Where(c => !c.IsNew).Select(c => c.CaseId)
                .Concat(plan.CasesToDelete).ToList();
            var cases = await db.Set<ReconciliationCase>()
                .Where(c => existingIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, ct);

            // Save 1: new cases are inserted EMPTY and existing cases keep only the slots that do not change,
            // so no unique slot index is ever violated by a document that is about to move.
            foreach (var planned in plan.Cases)
            {
                if (planned.IsNew)
                {
                    var created = new ReconciliationCase(planned.CaseId);
                    cases[created.Id] = created;
                    db.Set<ReconciliationCase>().Add(created);
                }
                else
                {
                    var existing = cases[planned.CaseId];
                    existing.SetDocuments(
                        existing.PurchaseOrderId == planned.PurchaseOrderId ? planned.PurchaseOrderId : null,
                        existing.InvoiceId == planned.InvoiceId ? planned.InvoiceId : null,
                        existing.PaymentVoucherId == planned.PaymentVoucherId ? planned.PaymentVoucherId : null,
                        existing.BankStatementId == planned.BankStatementId ? planned.BankStatementId : null);
                }
            }

            await db.SaveChangesAsync(ct);

            // Save 2: discrepancies move to their new case or go away, so no case is deleted while referenced
            // (the foreign key is Restrict on purpose).
            var discrepancyIds = plan.DiscrepanciesToMove.Select(m => m.DiscrepancyId)
                .Concat(plan.DiscrepanciesToRemove).ToList();

            if (discrepancyIds.Count > 0)
            {
                var discrepancies = await db.Set<Discrepancy>()
                    .Where(d => discrepancyIds.Contains(d.Id))
                    .ToDictionaryAsync(d => d.Id, ct);

                foreach (var move in plan.DiscrepanciesToMove)
                {
                    var discrepancy = discrepancies[move.DiscrepancyId];
                    if (move.CaseId is { } caseId)
                        discrepancy.MoveToCase(caseId);
                    else
                        discrepancy.Detach();
                }
                
                foreach (var id in plan.DiscrepanciesToRemove)
                    db.Set<Discrepancy>().Remove(discrepancies[id]);

                await db.SaveChangesAsync(ct);
            }

            // Save 3: delete the cases the planner dropped; this frees their slots.
            if (plan.CasesToDelete.Count > 0)
            {
                foreach (var id in plan.CasesToDelete)
                    db.Set<ReconciliationCase>().Remove(cases[id]);

                await db.SaveChangesAsync(ct);
            }

            // Save 4: final slots and statuses, new discrepancies, closed documents.
            foreach (var planned in plan.Cases)
            {
                var entity = cases[planned.CaseId];
                entity.SetDocuments(
                    planned.PurchaseOrderId, planned.InvoiceId, planned.PaymentVoucherId, planned.BankStatementId);
                entity.ApplyStatus(planned.Status);
            }

            foreach (var (caseId, f) in plan.DiscrepanciesToAdd)
            {
                db.Set<Discrepancy>().Add(new Discrepancy(
                    Guid.NewGuid(), caseId, f.Type, f.Link, f.DocumentId,
                    [.. f.RelatedDocumentIds], f.Reference, f.Fingerprint));
            }

            if (plan.DocumentsToClose.Count > 0)
            {
                var toClose = await db.Documents
                    .Where(d => plan.DocumentsToClose.Contains(d.Id))
                    .ToListAsync(ct);

                foreach (var document in toClose)
                    document.Close();
            }

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrentModificationException(ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another run claimed the same slot or fingerprint first: the same situation as a stale writer.
            throw new ConcurrentModificationException(ex);
        }
    }

    private static InvalidOperationException Broken(Guid documentId) =>
        new($"Document {documentId} is Verified or Closed but is missing a required field; Verify should have refused it.");
}