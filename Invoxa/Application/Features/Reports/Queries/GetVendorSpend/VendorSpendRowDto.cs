using Domain.Enums;

namespace Application.Features.Reports.Queries.GetVendorSpend;

// One row = one vendor, one month of IssueDate, one currency
// Total is null for Currency.Other (a catch-all, so its amounts are not additive):
// null, not 0, because 0 would claim "nothing spent". The UI shows "N invoices, amounts not summed"
public sealed record VendorSpendRowDto(
    Guid VendorId,
    string VendorName,
    // yyyy-MM
    string Month,
    Currency Currency,
    decimal? Total,
    int InvoiceCount);