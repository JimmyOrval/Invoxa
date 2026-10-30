using Application.Features.Reports.Queries.GetVendorSpend;

namespace Application.Abstractions;

public interface IReportQueries
{
    // Verified/Closed invoices only, IssueDate in [from, to], grouped in SQL by
    // vendor, year, month and currency. Never sums across currencies.
    Task<IReadOnlyList<VendorSpendAggregate>> GetVendorSpendAsync(
        DateOnly from, DateOnly to, Guid? vendorId, CancellationToken ct);
}