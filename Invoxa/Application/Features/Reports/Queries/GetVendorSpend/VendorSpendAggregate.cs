using Domain.Enums;

namespace Application.Features.Reports.Queries.GetVendorSpend;

// What the SQL GroupBy returns. Raw on purpose: formatting, ordering and the
// "Other is never summed" rule are applied in the handler, where a unit test can reach them.
public sealed record VendorSpendAggregate(
    Guid VendorId,
    string VendorName,
    int Year,
    int Month,
    Currency Currency,
    decimal? Total,
    int InvoiceCount);