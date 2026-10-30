using Application.Abstractions;
using Application.Exceptions;
using Application.Reconciliation;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationTests;

// Uses the real database: needs Docker, user-secrets and applied migrations.
// Every test seeds its own rows (unique vendor name) and deletes them afterward. Plans are built from a snapshot
// filtered to those rows, so nothing else in the dev database is ever reconciled or closed.
public class ReconciliationApplyTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly string _tag = Guid.NewGuid().ToString("N")[..8];
    private readonly List<Guid> _documentIds = [];
    private readonly List<Guid> _vendorIds = [];
    private readonly List<Guid> _caseIds = [];

    private string VendorName => $"IT Vendor {_tag}";

    // tests:

    [Fact]
    public async Task The_loader_includes_closed_documents_and_leaves_out_pending_ones()
    {
        var vendorId = await SeedVendor();
        var verified = await SeedDocument(vendorId, DocumentType.Invoice, number: $"IT-INV-{_tag}-1");
        var closed = await SeedDocument(vendorId, DocumentType.Invoice, number: $"IT-INV-{_tag}-2", close: true);
        var pending = await SeedDocument(vendorId, DocumentType.Invoice, number: $"IT-INV-{_tag}-3", verify: false);

        var snapshot = await LoadAsync();

        var v = Assert.Single(snapshot.Documents, d => d.Id == verified.Id);
        Assert.False(v.IsClosed);
        Assert.Equal(vendorId, v.VendorId);
        Assert.Equal(VendorName, v.VendorName);

        var c = Assert.Single(snapshot.Documents, d => d.Id == closed.Id);
        Assert.True(c.IsClosed);

        Assert.DoesNotContain(snapshot.Documents, d => d.Id == pending.Id);
    }

    [Fact]
    public async Task Merging_two_cases_keeps_the_human_decision_removes_the_stale_one_and_closes_the_finished_chain()
    {
        var vendorId = await SeedVendor();
        var invoice = await SeedDocument(vendorId, DocumentType.Invoice, number: $"IT-INV-{_tag}");
        var bank = await SeedDocument(vendorId, DocumentType.BankStatement, upstream: $"IT-CHK-{_tag}", day: 8);
        var caseWithInvoice = await SeedCase(invoice: invoice.Id);
        var caseWithBank = await SeedCase(bank: bank.Id);
        var staleOpen = await SeedDiscrepancy(caseWithBank.Id, bank.Id);
        var decided = await SeedDiscrepancy(caseWithBank.Id, bank.Id, resolved: true);

        // the voucher that connects the two has just been verified
        var voucher = await SeedDocument(
            vendorId, DocumentType.PaymentVoucher, upstream: $"IT-INV-{_tag}", check: $"IT-CHK-{_tag}", day: 5);

        await ApplyAsync(await PlanAsync(invoice.Id, voucher.Id, bank.Id));

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();

        var survivor = await db.Set<ReconciliationCase>().SingleAsync(c =>
            c.InvoiceId == invoice.Id || c.PaymentVoucherId == voucher.Id || c.BankStatementId == bank.Id);
        Assert.Equal(invoice.Id, survivor.InvoiceId);
        Assert.Equal(voucher.Id, survivor.PaymentVoucherId);
        Assert.Equal(bank.Id, survivor.BankStatementId);
        Assert.Equal(ReconciliationStatus.FullyReconciled, survivor.Status);

        // exactly one of the two old cases is left, and it is the survivor
        var oldCases = await db.Set<ReconciliationCase>()
            .Where(c => c.Id == caseWithInvoice.Id || c.Id == caseWithBank.Id).ToListAsync();
        Assert.Equal(survivor.Id, Assert.Single(oldCases).Id);

        Assert.False(await db.Set<Discrepancy>().AnyAsync(d => d.Id == staleOpen.Id));

        var keptDecision = await db.Set<Discrepancy>().SingleAsync(d => d.Id == decided.Id);
        Assert.Equal(survivor.Id, keptDecision.CaseId);
        Assert.Equal(DiscrepancyStatus.Resolved, keptDecision.Status);

        var documents = await db.Documents
            .Where(d => d.Id == invoice.Id || d.Id == voucher.Id || d.Id == bank.Id).ToListAsync();
        Assert.All(documents, d => Assert.Equal(DocumentStatus.Closed, d.Status));
    }

    [Fact]
    public async Task Splitting_a_case_never_leaves_a_document_in_two_cases()
    {
        var vendorId = await SeedVendor();
        var invoice = await SeedDocument(vendorId, DocumentType.Invoice, number: $"IT-INV-{_tag}");
        // no reference and a different amount: it can never match the invoice
        var voucher = await SeedDocument(vendorId, DocumentType.PaymentVoucher, amount: 50m, day: 5);
        var stored = await SeedCase(invoice: invoice.Id, voucher: voucher.Id);

        await ApplyAsync(await PlanAsync(invoice.Id, voucher.Id));

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();

        var cases = await db.Set<ReconciliationCase>()
            .Where(c => c.InvoiceId == invoice.Id || c.PaymentVoucherId == voucher.Id).ToListAsync();
        Assert.Equal(2, cases.Count);
        Assert.Single(cases, c => c.InvoiceId == invoice.Id);
        Assert.Single(cases, c => c.PaymentVoucherId == voucher.Id);
        Assert.Contains(cases, c => c.Id == stored.Id); // one group kept the old case

        // the voucher that matched nothing is reported as a fact
        Assert.True(await db.Set<Discrepancy>().AnyAsync(d =>
            d.DocumentId == voucher.Id && d.Type == DiscrepancyType.MissingLink));
    }

    [Fact]
    public async Task A_run_that_loses_a_race_is_refused_and_leaves_nothing_behind()
    {
        var vendorId = await SeedVendor();
        var invoice = await SeedDocument(vendorId, DocumentType.Invoice, number: $"IT-INV-{_tag}");
        await SeedCase(invoice: invoice.Id); // another run already claimed the invoice

        var newCaseId = Guid.NewGuid();
        var plan = new ReconciliationPlan(
            [new PlannedCase(newCaseId, true, null, invoice.Id, null, null, ReconciliationStatus.InProgress)],
            [], [], [], [], []);

        await Assert.ThrowsAsync<ConcurrentModificationException>(() => ApplyAsync(plan));

        // the whole transaction was rolled back, including the case inserted in the first save
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();
        Assert.False(await db.Set<ReconciliationCase>().AnyAsync(c => c.Id == newCaseId));
    }

    [Fact]
    public async Task Two_writers_on_one_discrepancy_or_case_cannot_overwrite_each_other()
    {
        var vendorId = await SeedVendor();
        var invoice = await SeedDocument(vendorId, DocumentType.Invoice, number: $"IT-INV-{_tag}");
        var storedCase = await SeedCase(invoice: invoice.Id);
        var discrepancy = await SeedDiscrepancy(storedCase.Id, invoice.Id);
        var userId = await AnyUserId();

        await using var scopeA = factory.Services.CreateAsyncScope();
        await using var scopeB = factory.Services.CreateAsyncScope();
        var dbA = scopeA.ServiceProvider.GetRequiredService<InvoxaDbContext>();
        var dbB = scopeB.ServiceProvider.GetRequiredService<InvoxaDbContext>();

        // both reviewers open the same discrepancy and the same case
        var discrepancyA = await dbA.Set<Discrepancy>().SingleAsync(d => d.Id == discrepancy.Id);
        var discrepancyB = await dbB.Set<Discrepancy>().SingleAsync(d => d.Id == discrepancy.Id);
        var caseA = await dbA.Set<ReconciliationCase>().SingleAsync(c => c.Id == storedCase.Id);
        var caseB = await dbB.Set<ReconciliationCase>().SingleAsync(c => c.Id == storedCase.Id);

        discrepancyA.Resolve("first", userId);
        caseA.ApplyStatus(ReconciliationStatus.HasDiscrepancy);
        await dbA.SaveChangesAsync();

        discrepancyB.Resolve("second", userId);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveChangesAsync());

        dbB.ChangeTracker.Clear();
        caseB = await dbB.Set<ReconciliationCase>().SingleAsync(c => c.Id == storedCase.Id);
        caseB.ApplyStatus(ReconciliationStatus.FullyReconciled);
        // (re-read just now, so this one is not stale: prove the stale case write is refused instead)
        caseA.ApplyStatus(ReconciliationStatus.InProgress);
        await dbA.SaveChangesAsync(); // A's own copy is current, this is fine
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveChangesAsync());

        // the first decision survived
        await using var checkScope = factory.Services.CreateAsyncScope();
        var checkDb = checkScope.ServiceProvider.GetRequiredService<InvoxaDbContext>();
        var fresh = await checkDb.Set<Discrepancy>().SingleAsync(d => d.Id == discrepancy.Id);
        Assert.Equal(DiscrepancyStatus.Resolved, fresh.Status);
        Assert.Equal("first", fresh.ResolutionNote);
    }
    
        [Fact]
        public async Task Reopening_a_document_never_deletes_a_human_decision_and_the_decision_returns_with_it()
        {
            var vendorId = await SeedVendor();
            var invoice = await SeedDocument(vendorId, DocumentType.Invoice, number: $"IT-INV-{_tag}");
            var voucher = await SeedDocument(
                vendorId, DocumentType.PaymentVoucher, upstream: $"IT-INV-{_tag}", day: 5);
            var storedCase = await SeedCase(invoice: invoice.Id, voucher: voucher.Id);
            var decided = await SeedDiscrepancy(storedCase.Id, voucher.Id, resolved: true);
    
            // an admin reopens the voucher: it leaves reconciliation on the next run
            await ChangeDocumentAsync(voucher.Id, d => d.Reopen());
            await ApplyAsync(await PlanAsync(invoice.Id, voucher.Id));
    
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();
    
                var dormant = await db.Set<Discrepancy>().SingleAsync(d => d.Id == decided.Id);
                Assert.Null(dormant.CaseId);
                Assert.Equal(DiscrepancyStatus.Resolved, dormant.Status);
                Assert.Equal("integration test", dormant.ResolutionNote);
    
                var remaining = await db.Set<ReconciliationCase>().SingleAsync(c => c.Id == storedCase.Id);
                Assert.Equal(invoice.Id, remaining.InvoiceId);
                Assert.Null(remaining.PaymentVoucherId);
            }
    
            // verified again: the decision goes back to the case and nothing is raised a second time
            await ChangeDocumentAsync(voucher.Id, d => d.Verify(vendorId));
            await ApplyAsync(await PlanAsync(invoice.Id, voucher.Id));
    
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();
    
                var back = await db.Set<Discrepancy>().SingleAsync(d => d.Id == decided.Id);
                Assert.Equal(storedCase.Id, back.CaseId);
                Assert.Equal(DiscrepancyStatus.Resolved, back.Status);
                Assert.Equal(1, await db.Set<Discrepancy>().CountAsync(d => d.DocumentId == voucher.Id));
            }
        }

    // helpers:

    private async Task<ReconciliationSnapshot> LoadAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IReconciliationRepository>()
            .LoadAsync(CancellationToken.None);
    }

    private async Task ApplyAsync(ReconciliationPlan plan)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IReconciliationRepository>()
            .ApplyAsync(plan, CancellationToken.None);
    }

    // The real loader, filtered to this test's documents, then the real pure pipeline.
    private async Task<ReconciliationPlan> PlanAsync(params Guid[] documentIds)
    {
        var ids = documentIds.ToHashSet();
        var all = await LoadAsync();

        var docs = all.Documents.Where(d => ids.Contains(d.Id)).ToList();
        var cases = all.Cases.Where(c =>
            new[] { c.PurchaseOrderId, c.InvoiceId, c.PaymentVoucherId, c.BankStatementId }
                .Any(s => s.HasValue && ids.Contains(s.Value))).ToList();
        var caseIds = cases.Select(c => c.Id).ToHashSet();
        var discrepancies = all.Discrepancies
            .Where(d => d.CaseId.HasValue && caseIds.Contains(d.CaseId.Value)
                        || ids.Contains(d.DocumentId)).ToList();

        var matching = ReconciliationMatcher.Match(docs);
        return ReconciliationPlanner.Plan(
            CaseBuilder.Build(docs, matching.Links),
            DiscrepancyDetector.Detect(docs, matching),
            cases, discrepancies, Guid.NewGuid);
    }

    private async Task<Guid> SeedVendor()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();

        var vendor = new Vendor { Name = VendorName, TaxId = null };
        db.Vendors.Add(vendor);
        await db.SaveChangesAsync();

        _vendorIds.Add(vendor.Id);
        return vendor.Id;
    }

    private async Task<Document> SeedDocument(
        Guid vendorId, DocumentType type, string? number = null, string? upstream = null, string? check = null,
        decimal amount = 100m, int day = 0, bool verify = true, bool close = false)
    {
        var doc = new Document(Guid.NewGuid(), type, "documents/it.png");
        doc.StartExtraction();
        doc.ApplyExtractedFields(
            vendorName: VendorName, vendorTaxId: null,
            documentNumber: number, issueDate: new DateOnly(2026, 1, 1).AddDays(day),
            totalAmount: amount, currency: Currency.USD,
            upstreamReferenceNumber: upstream, checkNumber: check,
            extraFields: null, lineItems: null);

        if (verify) doc.Verify(vendorId);
        if (close) doc.Close();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();
        db.Documents.Add(doc);
        await db.SaveChangesAsync();

        _documentIds.Add(doc.Id);
        return doc;
    }

    private async Task<ReconciliationCase> SeedCase(
        Guid? po = null, Guid? invoice = null, Guid? voucher = null, Guid? bank = null)
    {
        var storedCase = new ReconciliationCase(Guid.NewGuid());
        storedCase.SetDocuments(po, invoice, voucher, bank);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();
        db.Set<ReconciliationCase>().Add(storedCase);
        await db.SaveChangesAsync();

        _caseIds.Add(storedCase.Id);
        return storedCase;
    }
    
    // Loads a seeded document, applies a domain method to it and saves, like a handler would.
    private async Task ChangeDocumentAsync(Guid id, Action<Document> change)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();

        var document = await db.Documents.SingleAsync(d => d.Id == id);
        change(document);
        await db.SaveChangesAsync();
    }

    private async Task<Discrepancy> SeedDiscrepancy(Guid caseId, Guid documentId, bool resolved = false)
    {
        var discrepancy = new Discrepancy(
            Guid.NewGuid(), caseId, DiscrepancyType.MissingLink, LinkType.PaymentVoucherToBankStatement,
            documentId, [], null, $"it-{Guid.NewGuid():N}");

        if (resolved)
            discrepancy.Resolve("integration test", await AnyUserId());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();
        db.Set<Discrepancy>().Add(discrepancy);
        await db.SaveChangesAsync();

        return discrepancy;
    }

    // A decided discrepancy references an app_user; the host's AdminBootstrapper has created one.
    private async Task<Guid> AnyUserId()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();
        return await db.Set<AppUser>().Select(u => u.Id).FirstAsync();
    }

    // IDisposable rather than xUnit's async lifetime: works the same in every xUnit version.
    public void Dispose() => CleanupAsync().GetAwaiter().GetResult();

    // Leave no test rows in the dev database. Order matters (foreign keys are Restrict).
    private async Task CleanupAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InvoxaDbContext>();

        var documentIds = _documentIds.ToList();
        var nullableDocumentIds = documentIds.Select(id => (Guid?)id).ToList();
        var seededCaseIds = _caseIds.ToList();
        var vendorIds = _vendorIds.ToList();

        // includes cases created by the code under test, found through their slots
        var caseIds = await db.Set<ReconciliationCase>()
            .Where(c => seededCaseIds.Contains(c.Id)
                        || nullableDocumentIds.Contains(c.PurchaseOrderId)
                        || nullableDocumentIds.Contains(c.InvoiceId)
                        || nullableDocumentIds.Contains(c.PaymentVoucherId)
                        || nullableDocumentIds.Contains(c.BankStatementId))
            .Select(c => c.Id)
            .ToListAsync();

        await db.Set<Discrepancy>()
            .Where(d => d.CaseId.HasValue && caseIds.Contains(d.CaseId.Value) || documentIds.Contains(d.DocumentId))
            .ExecuteDeleteAsync();
        await db.Set<ReconciliationCase>().Where(c => caseIds.Contains(c.Id)).ExecuteDeleteAsync();
        await db.Documents.Where(d => documentIds.Contains(d.Id)).ExecuteDeleteAsync();
        await db.Vendors.Where(v => vendorIds.Contains(v.Id)).ExecuteDeleteAsync();
    }
}