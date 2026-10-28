using Domain.Enums;

namespace Application.Features.Reconciliation.Queries.ListCases;

// The four slot ids show how far along the purchase cycle is (null = not here yet).
public sealed record CaseListItemDto(
    Guid Id,
    ReconciliationStatus Status,
    string? VendorName,
    Guid? PurchaseOrderId,
    Guid? InvoiceId,
    Guid? PaymentVoucherId,
    Guid? BankStatementId,
    int OpenDiscrepancies,
    DateTimeOffset CreatedAt);