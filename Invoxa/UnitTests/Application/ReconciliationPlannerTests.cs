using Application.Reconciliation;
using Domain.Enums;
using static UnitTests.ReconciliationTestDocuments;

namespace UnitTests.Application;

public class ReconciliationPlannerTests
{
    // The whole pure pipeline, as the 3.4b handler will run it.
    private static ReconciliationPlan Run(
        ReconciliationDocument[] docs, StoredCase[]? cases = null, StoredDiscrepancy[]? discrepancies = null)
    {
        var matching = ReconciliationMatcher.Match(docs);
        return ReconciliationPlanner.Plan(
            CaseBuilder.Build(docs, matching.Links),
            DiscrepancyDetector.Detect(docs, matching),
            cases ?? [],
            discrepancies ?? [],
            Guid.NewGuid);
    }

    private static (ReconciliationDocument Invoice, ReconciliationDocument Voucher, ReconciliationDocument Bank) Chain(
        decimal voucherAmount = 1000m, decimal bankAmount = 1000m)
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", check: "CHK-1", amount: voucherAmount, day: 5);
        var bank = Doc(DocumentType.BankStatement, upstream: "CHK-1", amount: bankAmount, day: 8);
        return (invoice, voucher, bank);
    }

    private static StoredCase ToStored(PlannedCase c) =>
        new(c.CaseId, c.PurchaseOrderId, c.InvoiceId, c.PaymentVoucherId, c.BankStatementId, c.Status);

    private static StoredDiscrepancy ToStored(PlannedDiscrepancy d, DiscrepancyStatus status = DiscrepancyStatus.Open) =>
        new(Guid.NewGuid(), d.CaseId, d.Finding.DocumentId, d.Finding.Fingerprint, status);

    [Fact]
    public void A_complete_clean_chain_becomes_one_new_fully_reconciled_case_and_all_its_documents_close()
    {
        var (invoice, voucher, bank) = Chain();

        var plan = Run([invoice, voucher, bank]);

        var planned = Assert.Single(plan.Cases);
        Assert.True(planned.IsNew);
        Assert.Equal(ReconciliationStatus.FullyReconciled, planned.Status);
        Assert.Empty(plan.DiscrepanciesToAdd);
        Assert.Equal(3, plan.DocumentsToClose.Count);
    }

    [Fact]
    public void An_incomplete_case_is_in_progress_and_nothing_closes()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 5);

        var plan = Run([invoice, voucher]);

        var planned = Assert.Single(plan.Cases);
        Assert.Equal(ReconciliationStatus.InProgress, planned.Status);
        Assert.Empty(plan.DocumentsToClose);
    }

    [Fact]
    public void Recomputing_with_an_open_discrepancy_twice_changes_nothing_the_second_time()
    {
        var (invoice, voucher, bank) = Chain(voucherAmount: 950m, bankAmount: 950m);
        ReconciliationDocument[] docs = [invoice, voucher, bank];

        var first = Run(docs);
        Assert.Equal(ReconciliationStatus.HasDiscrepancy, Assert.Single(first.Cases).Status);
        Assert.Single(first.DiscrepanciesToAdd);
        Assert.Empty(first.DocumentsToClose);

        var second = Run(docs, [ToStored(first.Cases[0])], [ToStored(first.DiscrepanciesToAdd[0])]);

        Assert.True(second.IsEmpty);
    }

    [Fact]
    public void Recomputing_after_the_documents_were_closed_changes_nothing()
    {
        var (invoice, voucher, bank) = Chain();
        var first = Run([invoice, voucher, bank]);

        var closed = new[] { invoice, voucher, bank }.Select(d => d with { IsClosed = true }).ToArray();
        var second = Run(closed, [ToStored(first.Cases[0])]);

        Assert.True(second.IsEmpty);
    }

    [Fact]
    public void A_decided_discrepancy_is_never_raised_again_and_stops_counting_as_open()
    {
        var (invoice, voucher, bank) = Chain(voucherAmount: 950m, bankAmount: 950m);
        ReconciliationDocument[] docs = [invoice, voucher, bank];
        var first = Run(docs);

        var second = Run(
            docs,
            [ToStored(first.Cases[0])],
            [ToStored(first.DiscrepanciesToAdd[0], DiscrepancyStatus.Resolved)]);

        Assert.Empty(second.DiscrepanciesToAdd);
        Assert.Empty(second.DiscrepanciesToRemove);
        Assert.Empty(second.DiscrepanciesToMove);
        Assert.Equal(ReconciliationStatus.FullyReconciled, Assert.Single(second.Cases).Status);
        Assert.Equal(3, second.DocumentsToClose.Count);
    }

    [Fact]
    public void An_open_discrepancy_whose_facts_disappeared_is_removed_but_a_decided_one_is_kept_as_history()
    {
        var (invoice, voucher, bank) = Chain();
        ReconciliationDocument[] docs = [invoice, voucher, bank];
        var first = Run(docs);
        var storedCase = ToStored(first.Cases[0]);

        var staleOpen = new StoredDiscrepancy(Guid.NewGuid(), storedCase.Id, invoice.Id, "stale-open", DiscrepancyStatus.Open);
        var staleDecided = new StoredDiscrepancy(Guid.NewGuid(), storedCase.Id, invoice.Id, "stale-decided", DiscrepancyStatus.Resolved);

        var plan = Run(docs, [storedCase], [staleOpen, staleDecided]);

        Assert.Equal(staleOpen.Id, Assert.Single(plan.DiscrepanciesToRemove));
        Assert.Empty(plan.DiscrepanciesToMove);
    }

    [Fact]
    public void A_document_joining_a_case_keeps_the_case_identity()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 5);
        var stored = new StoredCase(Guid.NewGuid(), null, invoice.Id, null, null, ReconciliationStatus.InProgress);

        var plan = Run([invoice, voucher], [stored]);

        var planned = Assert.Single(plan.Cases);
        Assert.Equal(stored.Id, planned.CaseId);
        Assert.False(planned.IsNew);
        Assert.Equal(invoice.Id, planned.InvoiceId);
        Assert.Equal(voucher.Id, planned.PaymentVoucherId);
        Assert.Empty(plan.CasesToDelete);
    }

    [Fact]
    public void Merging_two_stored_cases_deletes_one_and_moves_its_human_decision_to_the_survivor()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, upstream: "INV-1", day: 5);
        var survivorId = new Guid("00000000-0000-0000-0000-000000000001");
        var loserId = new Guid("00000000-0000-0000-0000-000000000002");
        var caseWithInvoice = new StoredCase(survivorId, null, invoice.Id, null, null, ReconciliationStatus.InProgress);
        var caseWithVoucher = new StoredCase(loserId, null, null, voucher.Id, null, ReconciliationStatus.HasDiscrepancy);
        var decision = new StoredDiscrepancy(Guid.NewGuid(), loserId, voucher.Id, "old-facts", DiscrepancyStatus.Dismissed);

        var plan = Run([invoice, voucher], [caseWithInvoice, caseWithVoucher], [decision]);

        Assert.Equal(survivorId, Assert.Single(plan.Cases).CaseId);
        Assert.Equal(loserId, Assert.Single(plan.CasesToDelete));
        var move = Assert.Single(plan.DiscrepanciesToMove);
        Assert.Equal(decision.Id, move.DiscrepancyId);
        Assert.Equal(survivorId, move.CaseId);
    }

    [Fact]
    public void Splitting_a_case_keeps_the_old_case_for_one_group_and_creates_one_new_case_without_sharing_a_document()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var voucher = Doc(DocumentType.PaymentVoucher, amount: 500m, day: 5); // no reference and another amount
        var stored = new StoredCase(Guid.NewGuid(), null, invoice.Id, voucher.Id, null, ReconciliationStatus.InProgress);

        var plan = Run([invoice, voucher], [stored]);

        Assert.Equal(1, plan.Cases.Count(c => c.IsNew));
        var kept = Assert.Single(plan.Cases, c => c.CaseId == stored.Id);
        Assert.False(kept.IsNew);
        Guid?[] slots = [kept.PurchaseOrderId, kept.InvoiceId, kept.PaymentVoucherId, kept.BankStatementId];
        Assert.Equal(1, slots.Count(s => s.HasValue)); // the other document left this case
        Assert.Empty(plan.CasesToDelete);
    }
    
        [Fact]
    public void A_decided_discrepancy_whose_anchor_left_reconciliation_goes_dormant_and_stays_dormant()
    {
        var invoice = Doc(DocumentType.Invoice, number: "INV-1");
        var reopenedVoucherId = Guid.NewGuid(); // reopened: no longer part of the input
        var stored = new StoredCase(
            Guid.NewGuid(), null, invoice.Id, reopenedVoucherId, null, ReconciliationStatus.HasDiscrepancy);
        var decision = new StoredDiscrepancy(
            Guid.NewGuid(), stored.Id, reopenedVoucherId, "old-facts", DiscrepancyStatus.Dismissed);

        var plan = Run([invoice], [stored], [decision]);

        Assert.Empty(plan.DiscrepanciesToRemove);
        var move = Assert.Single(plan.DiscrepanciesToMove);
        Assert.Equal(decision.Id, move.DiscrepancyId);
        Assert.Null(move.CaseId);

        // once stored as dormant, a second run changes nothing
        var dormant = new StoredDiscrepancy(
            decision.Id, null, reopenedVoucherId, "old-facts", DiscrepancyStatus.Dismissed);
        var second = Run([invoice], [ToStored(Assert.Single(plan.Cases))], [dormant]);

        Assert.True(second.IsEmpty);
    }

    [Fact]
    public void A_dormant_decision_is_reattached_when_the_same_facts_return_and_is_never_raised_again()
    {
        var (invoice, voucher, bank) = Chain(voucherAmount: 950m, bankAmount: 950m);
        ReconciliationDocument[] docs = [invoice, voucher, bank];
        var first = Run(docs);
        var finding = Assert.Single(first.DiscrepanciesToAdd).Finding;
        var dormant = new StoredDiscrepancy(
            Guid.NewGuid(), null, finding.DocumentId, finding.Fingerprint, DiscrepancyStatus.Resolved);

        var plan = Run(docs, [ToStored(first.Cases[0])], [dormant]);

        Assert.Empty(plan.DiscrepanciesToAdd);
        Assert.Empty(plan.DiscrepanciesToRemove);
        var move = Assert.Single(plan.DiscrepanciesToMove);
        Assert.Equal(dormant.Id, move.DiscrepancyId);
        Assert.Equal(first.Cases[0].CaseId, move.CaseId);
    }
}