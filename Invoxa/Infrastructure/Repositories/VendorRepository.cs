using Application.Abstractions;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repositories;

public class VendorRepository(InvoxaDbContext db) : IVendorRepository
{
    public async Task<Vendor?> FindAsync(string? taxId, string name, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(taxId))
            return await db.Vendors
                .FirstOrDefaultAsync(
                    v => EF.Functions.ILike(v.Name, name.Trim()),
                    ct);
        {
            var vendorByTaxId = await db.Vendors
                .FirstOrDefaultAsync(v => v.TaxId == taxId, ct);

            if (vendorByTaxId is not null)
                return vendorByTaxId;
        }

        return await db.Vendors
            .FirstOrDefaultAsync(
                v => EF.Functions.ILike(v.Name, name.Trim()),
                ct);
    }

    public async Task AddAsync(Vendor vendor, CancellationToken ct)
    {
        await db.Vendors.AddAsync(vendor, ct);
    }
}