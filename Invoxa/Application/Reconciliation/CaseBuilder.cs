using Domain.Enums;

namespace Application.Reconciliation;

// One purchase cycle as computed from the links: a connected group of documents.
public sealed record CaseGroup(
    IReadOnlyList<ReconciliationDocument> Documents,
    Guid? PurchaseOrderId,
    Guid? InvoiceId,
    Guid? PaymentVoucherId,
    Guid? BankStatementId);

// Pure function. Every document lands in exactly one group; a document with no links is its own group.
public static class CaseBuilder
{
    public static IReadOnlyList<CaseGroup> Build(
        IReadOnlyList<ReconciliationDocument> documents, IReadOnlyList<ProposedLink> links)
    {
        // Union-find over the links.
        var parent = documents.ToDictionary(d => d.Id, d => d.Id);

        Guid Find(Guid id)
        {
            while (parent[id] != id)
            {
                parent[id] = parent[parent[id]];
                id = parent[id];
            }

            return id;
        }

        foreach (var link in links)
            parent[Find(link.DownstreamId)] = Find(link.UpstreamId);

        return
        [
            .. documents
                .GroupBy(d => Find(d.Id))
                .Select(g => g.OrderBy(d => d.Type).ThenBy(d => d.Id).ToList())
                .OrderBy(docs => docs.Min(d => d.Id)) // deterministic order
                .Select(docs => new CaseGroup(
                    docs,
                    SlotFor(docs, DocumentType.PurchaseOrder),
                    SlotFor(docs, DocumentType.Invoice),
                    SlotFor(docs, DocumentType.PaymentVoucher),
                    SlotFor(docs, DocumentType.BankStatement)))
        ];
    }

    // Links are one-to-one, so a group never holds two documents of one type; if it does, that is a bug
    // and must fail loudly rather than silently drop a document from its case.
    private static Guid? SlotFor(List<ReconciliationDocument> docs, DocumentType type)
    {
        var ofType = docs.Where(d => d.Type == type).ToList();
        if (ofType.Count > 1)
            throw new InvalidOperationException(
                $"A case cannot hold {ofType.Count} {type} documents; links must be one-to-one.");

        return ofType.Count == 1 ? ofType[0].Id : null;
    }
}