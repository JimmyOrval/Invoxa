using Domain.Entities;

namespace Application.Abstractions;

public interface IVendorRepository
{
    Task<Vendor?> FindAsync(
        string? taxId,
        string name,
        CancellationToken ct);
    
    Task AddAsync(
        Vendor vendor,
        CancellationToken ct);
}