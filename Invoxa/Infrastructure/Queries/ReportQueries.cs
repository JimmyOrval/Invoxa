using Application.Abstractions;
using Application.Features.Reports.Queries.GetVendorSpend;
using Domain.Enums;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Queries;

internal sealed class ReportQueries(InvoxaDbContext db) : IReportQueries
{
    public async Task<IReadOnlyList<VendorSpendAggregate>> GetVendorSpendAsync(
        DateOnly from, DateOnly to, Guid? vendorId, CancellationToken ct)
    {
        // Spend = invoices only (the purchase obligation). Vouchers and bank records
        // describe the same money again, and Pending/Rejected documents are not human-confirmed.
        // VendorId/Currency != null are belt and braces: the Verify gate already guarantees them.
        var invoices = db.Documents
            .AsNoTracking()
            .Where(d => d.Type == DocumentType.Invoice
                        && (d.Status == DocumentStatus.Verified || d.Status == DocumentStatus.Closed)
                        && d.VendorId != null
                        && d.Currency != null
                        && d.IssueDate >= from
                        && d.IssueDate <= to);

        if (vendorId.HasValue)
            invoices = invoices.Where(d => d.VendorId == vendorId.Value);

        // One SQL GROUP BY, no rows loaded. Currency is part of the key, so amounts in
        // different currencies can never be added together.
        return await invoices
            .GroupBy(d => new
            {
                VendorId = d.VendorId!.Value,
                VendorName = d.Vendor!.Name,
                Year = d.IssueDate!.Value.Year,
                Month = d.IssueDate!.Value.Month,
                Currency = d.Currency!.Value
            })
            .Select(g => new VendorSpendAggregate(
                g.Key.VendorId,
                g.Key.VendorName,
                g.Key.Year,
                g.Key.Month,
                g.Key.Currency,
                g.Sum(d => d.TotalAmount),
                g.Count()))
            .ToListAsync(ct);
    }
}