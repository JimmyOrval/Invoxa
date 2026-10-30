using Application.Abstractions;
using Application.Features.Vendors.Queries.ListVendors;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Queries;

internal sealed class VendorQueries(InvoxaDbContext db) : IVendorQueries
{
    public async Task<IReadOnlyList<VendorListItemDto>> ListAsync(CancellationToken ct)
    {
        // Id as tiebreaker: two vendor rows can share a name ("Acme SARL" variants).
        return await db.Vendors
            .AsNoTracking()
            .OrderBy(v => v.Name)
            .ThenBy(v => v.Id)
            .Select(v => new VendorListItemDto(v.Id, v.Name, v.TaxId))
            .ToListAsync(ct);
    }
}