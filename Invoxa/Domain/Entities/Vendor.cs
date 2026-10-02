using Domain.Enums;

namespace Domain.Entities;

public class Vendor
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public string? TaxId { get; set; }
    public Currency? DefaultCurrency { get; set; }
}