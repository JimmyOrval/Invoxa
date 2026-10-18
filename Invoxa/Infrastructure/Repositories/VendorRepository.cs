using Application.Abstractions;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repositories;

public class VendorRepository(InvoxaDbContext db) : IVendorRepository
{
    public async Task<Vendor?> FindAsync(string? taxId, string name, CancellationToken ct)
    {
        var nameKey = name.Trim().ToLower();
        var hasTaxId = !string.IsNullOrWhiteSpace(taxId);

        if (!hasTaxId)
            return await db.Vendors.FirstOrDefaultAsync(
                v => v.Name.ToLower() == nameKey && (!hasTaxId || v.TaxId == null), ct);
        {
            var byTaxId = await db.Vendors.FirstOrDefaultAsync(v => v.TaxId == taxId, ct);
            if (byTaxId is not null) return byTaxId;
        }

        // Name fallback. A tax ID is the stronger identity: when the document carries one,
        // a vendor that already has a DIFFERENT tax ID is another company with a similar
        // name, not a match. Same name with no stored tax ID is a match (tax ID gets filled in).
        return await db.Vendors.FirstOrDefaultAsync(
            v => v.Name.ToLower() == nameKey && (!hasTaxId || v.TaxId == null), ct);
    }

    public async Task AddAsync(Vendor vendor, CancellationToken ct)
    {
        await db.Vendors.AddAsync(vendor, ct);
    }
}