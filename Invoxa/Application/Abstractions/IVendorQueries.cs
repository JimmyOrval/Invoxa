using Application.Features.Vendors.Queries.ListVendors;

namespace Application.Abstractions;

public interface IVendorQueries
{
    // Read side only; IVendorRepository stays the write port.
    Task<IReadOnlyList<VendorListItemDto>> ListAsync(CancellationToken ct);
}   