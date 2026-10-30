using Application.Abstractions;
using Domain.Enums;
using MediatR;

namespace Application.Features.Reports.Queries.GetVendorSpend;

public sealed class GetVendorSpendQueryHandler(IReportQueries queries)
    : IRequestHandler<GetVendorSpendQuery, IReadOnlyList<VendorSpendRowDto>>
{
    public async Task<IReadOnlyList<VendorSpendRowDto>> Handle(GetVendorSpendQuery request, CancellationToken ct)
    {
        // the validator guarantees both dates
        var aggregates = await queries.GetVendorSpendAsync(
            request.From!.Value, request.To!.Value, request.VendorId, ct);

        return aggregates
            .OrderBy(a => a.Year)
            .ThenBy(a => a.Month)
            .ThenBy(a => a.VendorName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(a => a.VendorId)      // two vendor rows can share a name
            .ThenBy(a => a.Currency)
            .Select(a => new VendorSpendRowDto(
                a.VendorId,
                a.VendorName,
                $"{a.Year:D4}-{a.Month:D2}",
                a.Currency,
                // Other is a catch-all (EUR, GBP, ...): its amounts are never added together
                a.Currency == Currency.Other ? null : a.Total,
                a.InvoiceCount))
            .ToList();
    }
}