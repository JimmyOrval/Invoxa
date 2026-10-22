using Domain.Enums;

namespace Domain.Entities;

// One purchase cycle: a connected chain of documents. Every Verified/Closed document sits in exactly
// one case (a lone document is a one-document case). The slots are unique in the database.
public class ReconciliationCase
{
    public Guid Id { get; private set; }

    public Guid? PurchaseOrderId { get; private set; }
    public Guid? InvoiceId { get; private set; }
    public Guid? PaymentVoucherId { get; private set; }
    public Guid? BankStatementId { get; private set; }

    public ReconciliationStatus Status { get; private set; } = ReconciliationStatus.InProgress;
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

    public ReconciliationCase(Guid id)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("A case needs an id.", nameof(id));

        Id = id;
    }

    // Replaces all four slots: reconciliation recomputes the whole case, so a slot that is now null is cleared.
    public void SetDocuments(Guid? purchaseOrderId, Guid? invoiceId, Guid? paymentVoucherId, Guid? bankStatementId)
    {
        Guid?[] slots = [purchaseOrderId, invoiceId, paymentVoucherId, bankStatementId];

        if (slots.All(s => s is null))
            throw new ArgumentException("A case must contain at least one document.");
        if (slots.Any(s => s == Guid.Empty))
            throw new ArgumentException("A document id cannot be empty.");

        PurchaseOrderId = purchaseOrderId;
        InvoiceId = invoiceId;
        PaymentVoucherId = paymentVoucherId;
        BankStatementId = bankStatementId;
    }

    // The status is computed by CaseStatusEvaluator (Application); the entity only records it.
    public void ApplyStatus(ReconciliationStatus status) => Status = status;
}