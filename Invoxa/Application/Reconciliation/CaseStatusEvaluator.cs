using Application.Common;
using Domain.Enums;

namespace Application.Reconciliation;

// Pure function (D4). The documents are one connected group of links, so there is at most one
// document per type (links are one-to-one) and presence of a type means it is linked.
public static class CaseStatusEvaluator
{
    public static ReconciliationStatus Evaluate(
        IReadOnlyCollection<ReconciliationDocument> caseDocuments, int openDiscrepancies)
    {
        if (openDiscrepancies > 0) return ReconciliationStatus.HasDiscrepancy;

        var invoice = caseDocuments.FirstOrDefault(d => d.Type == DocumentType.Invoice);
        var hasPurchaseOrder = caseDocuments.Any(d => d.Type == DocumentType.PurchaseOrder);
        var hasVoucher = caseDocuments.Any(d => d.Type == DocumentType.PaymentVoucher);
        var hasBank = caseDocuments.Any(d => d.Type == DocumentType.BankStatement);

        // A PO is expected only when the invoice itself cites one.
        var purchaseOrderExpected = invoice is not null
                                    && IdentityKeys.Normalize(invoice.UpstreamReferenceNumber) is not null;

        var complete = invoice is not null && hasVoucher && hasBank
                       && (!purchaseOrderExpected || hasPurchaseOrder);

        return complete ? ReconciliationStatus.FullyReconciled : ReconciliationStatus.InProgress;
    }
}