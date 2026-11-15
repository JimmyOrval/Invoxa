using Application.Abstractions;
using Application.Common;
using Application.Explanation;
using Application.Features.Reconciliation.Commands.ExplainDiscrepancy;
using Application.Features.Reconciliation.Queries.GetCase;
using Application.Features.Reconciliation.Queries.GetExclusions;
using Application.Features.Reconciliation.Queries.ListCases;
using Application.Reconciliation;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Queries;

internal sealed class ReconciliationQueries(InvoxaDbContext db) : IReconciliationQueries
{
    public async Task<PagedResult<CaseListItemDto>> ListCasesAsync(
        ReconciliationStatus? status, Guid? documentId, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Set<ReconciliationCase>().AsNoTracking();

        if (status.HasValue) query = query.Where(c => c.Status == status.Value);
        if (documentId.HasValue)
        {
            var id = documentId.Value;
            query = query.Where(c => c.PurchaseOrderId == id || c.InvoiceId == id
                                     || c.PaymentVoucherId == id || c.BankStatementId == id);
        }

        var total = await query.CountAsync(ct);

        // Newest first; Id as tiebreaker so paging never skips or repeats rows with equal timestamps.
        var rows = await query
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.Id, c.Status, c.PurchaseOrderId, c.InvoiceId, c.PaymentVoucherId, c.BankStatementId, c.CreatedAt,
                OpenDiscrepancies = db.Set<Discrepancy>()
                    .Count(d => d.CaseId == c.Id && d.Status == DiscrepancyStatus.Open)
            })
            .ToListAsync(ct);

        // Second small query: the vendor text of the page's documents.
        var documentIds = rows
            .SelectMany(r => new[] { r.InvoiceId, r.PurchaseOrderId, r.PaymentVoucherId, r.BankStatementId })
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .ToList();

        var vendorNames = await db.Documents
            .AsNoTracking()
            .Where(d => documentIds.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, d => d.VendorName, ct);

        var items = rows.Select(r => new CaseListItemDto(
                r.Id, r.Status,
                FirstVendorName(vendorNames, r.InvoiceId, r.PurchaseOrderId, r.PaymentVoucherId, r.BankStatementId),
                r.PurchaseOrderId, r.InvoiceId, r.PaymentVoucherId, r.BankStatementId,
                r.OpenDiscrepancies, r.CreatedAt))
            .ToList();

        return new PagedResult<CaseListItemDto>(items, total, page, pageSize);
    }

    public async Task<CaseDetailDto?> GetCaseAsync(Guid id, CancellationToken ct)
    {
        var storedCase = await db.Set<ReconciliationCase>()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (storedCase is null) return null;

        Guid?[] slots =
        [
            storedCase.PurchaseOrderId, storedCase.InvoiceId, storedCase.PaymentVoucherId, storedCase.BankStatementId
        ];
        var documentIds = slots.Where(s => s.HasValue).Select(s => s!.Value).ToList();

        var documents = (await db.Documents
                .AsNoTracking()
                .Where(d => documentIds.Contains(d.Id))
                .Select(d => new CaseDocumentDto(
                    d.Id, d.Type, d.Status, d.VendorName, d.DocumentNumber, d.IssueDate, d.TotalAmount,
                    d.Currency, d.UpstreamReferenceNumber, d.CheckNumber))
                .ToListAsync(ct))
            .OrderBy(d => ChainPosition(d.Type))
            .ToList();

        // Human confirmations among this case's documents: they decide Basis = Manual.
        var confirmed = (await db.Set<LinkDecision>()
                .AsNoTracking()
                .Where(l => l.Kind == LinkDecisionKind.Confirmed
                            && documentIds.Contains(l.UpstreamDocumentId)
                            && documentIds.Contains(l.DownstreamDocumentId))
                .Select(l => new { l.UpstreamDocumentId, l.DownstreamDocumentId })
                .ToListAsync(ct))
            .Select(l => (l.UpstreamDocumentId, l.DownstreamDocumentId))
            .ToHashSet();

        // In a case, adjacent documents that are both present are linked (a case is a connected chain).
        var links = new List<CaseLinkDto>();

        void AddLink(LinkType type, Guid? upstreamId, Guid? downstreamId)
        {
            if (upstreamId is not { } up || downstreamId is not { } down) return;

            var reference = documents.First(d => d.Id == down).UpstreamReferenceNumber;
            links.Add(new CaseLinkDto(type, up, down, LinkBasisResolver.Resolve(confirmed.Contains((up, down)), reference)));
        }

        AddLink(LinkType.PurchaseOrderToInvoice, storedCase.PurchaseOrderId, storedCase.InvoiceId);
        AddLink(LinkType.InvoiceToPaymentVoucher, storedCase.InvoiceId, storedCase.PaymentVoucherId);
        AddLink(LinkType.PaymentVoucherToBankStatement, storedCase.PaymentVoucherId, storedCase.BankStatementId);

        var discrepancyRows = await db.Set<Discrepancy>()
            .AsNoTracking()
            .Where(d => d.CaseId == id)
            .OrderBy(d => d.DetectedAt).ThenBy(d => d.Id)
            .ToListAsync(ct);

        var userIds = discrepancyRows
            .Where(d => d.ResolvedByUserId.HasValue)
            .Select(d => d.ResolvedByUserId!.Value)
            .Distinct()
            .ToList();

        var userNames = await db.Set<AppUser>()
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        var discrepancies = discrepancyRows.Select(d => new DiscrepancyDto(
                d.Id, d.Type, d.Link, d.Status, d.DocumentId, d.RelatedDocumentIds, d.Reference,
                d.ResolutionNote, d.ResolvedByUserId,
                d.ResolvedByUserId is { } userId ? userNames.GetValueOrDefault(userId) : null,
                d.ResolvedAt, d.DetectedAt,
                // all three columns are written together by RecordExplanation, so they are all present or all null
                d is
                {
                    ExplanationText: { } text,
                    ExplanationLanguage: { } language,
                    ExplainedAt: { } explainedAt
                }
                    ? new ExplanationDto(text, language, explainedAt)
                    : null))
            .ToList();

        return new CaseDetailDto(storedCase.Id, storedCase.Status, storedCase.CreatedAt, documents, links, discrepancies);
    }

    private static string? FirstVendorName(Dictionary<Guid, string?> names, params Guid?[] ids) =>
        ids.Where(i => i.HasValue)
            .Select(i => names.GetValueOrDefault(i!.Value))
            .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));

    private static int ChainPosition(DocumentType type) => type switch
    {
        DocumentType.PurchaseOrder => 0,
        DocumentType.Invoice => 1,
        DocumentType.PaymentVoucher => 2,
        _ => 3
    };
    
        public async Task<IReadOnlyList<ExplanationDocument>> GetDocumentsForExplanationAsync(
            IReadOnlyCollection<Guid> ids, CancellationToken ct)
        {
            var idList = ids.ToList();
    
            return
            [
                .. (await db.Documents
                    .AsNoTracking()
                    .Where(d => idList.Contains(d.Id))
                    .Select(d => new ExplanationDocument(
                        d.Type, d.VendorName, d.DocumentNumber, d.IssueDate, d.TotalAmount,
                        d.Currency, d.UpstreamReferenceNumber, d.CheckNumber))
                    .ToListAsync(ct))
                .OrderBy(d => ChainPosition(d.Type))
            ];
        }

            public async Task<IReadOnlyList<ExclusionDto>> GetExclusionsAsync(Guid documentId, CancellationToken ct)
    {
        var forbidden = await db.Set<LinkDecision>()
            .AsNoTracking()
            .Where(l => l.Kind == LinkDecisionKind.Forbidden
                        && (l.UpstreamDocumentId == documentId || l.DownstreamDocumentId == documentId))
            .Select(l => new { l.UpstreamDocumentId, l.DownstreamDocumentId, l.DecidedAt })
            .ToListAsync(ct);

        if (forbidden.Count == 0) return [];

        var otherIds = forbidden
            .Select(l => l.UpstreamDocumentId == documentId ? l.DownstreamDocumentId : l.UpstreamDocumentId)
            .ToList();

        var others = await db.Documents
            .AsNoTracking()
            .Where(d => otherIds.Contains(d.Id))
            .Select(d => new
            {
                d.Id, d.Type, d.Status, d.VendorName, d.DocumentNumber, d.IssueDate, d.TotalAmount, d.Currency
            })
            .ToDictionaryAsync(d => d.Id, ct);

        return
        [
            .. forbidden
                .OrderByDescending(l => l.DecidedAt)
                .Select(l =>
                {
                    var otherId = l.UpstreamDocumentId == documentId ? l.DownstreamDocumentId : l.UpstreamDocumentId;
                    var o = others[otherId]; // the FKs guarantee the document exists
                    return new ExclusionDto(
                        l.UpstreamDocumentId, l.DownstreamDocumentId, otherId, o.Type, o.Status,
                        o.VendorName, o.DocumentNumber, o.IssueDate, o.TotalAmount, o.Currency, l.DecidedAt);
                })
        ];
    }
}