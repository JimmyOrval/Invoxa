namespace Application.Reconciliation;

// Fallback matching only (the downstream document states no reference number).
// Maximum days the downstream document may be dated AFTER the upstream one.
// Named constants, like the large-edit thresholds, so they are easy to find and defend.
public static class ReconciliationRules
{
    public const int PurchaseOrderToInvoiceWindowDays = 90;
    public const int InvoiceToVoucherWindowDays = 60;
    public const int VoucherToBankWindowDays = 14;
}