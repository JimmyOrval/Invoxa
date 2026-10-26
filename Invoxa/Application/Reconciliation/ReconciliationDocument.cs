using Domain.Enums;

namespace Application.Reconciliation;

// Projection of a human-verified document (Verified or Closed). Required fields are
// guaranteed present by Document.EnsureVerifiable, hence non-nullable here.
public sealed record ReconciliationDocument(
    Guid Id,
    DocumentType Type,
    Guid VendorId,
    string VendorName,
    string? VendorTaxId,
    string? DocumentNumber,
    string? UpstreamReferenceNumber,
    string? CheckNumber,
    decimal TotalAmount,
    Currency Currency,
    DateOnly IssueDate,
    bool IsClosed = false);