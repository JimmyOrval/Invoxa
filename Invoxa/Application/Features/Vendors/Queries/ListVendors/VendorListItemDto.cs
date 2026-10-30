namespace Application.Features.Vendors.Queries.ListVendors;

// Feeds the vendor filter of the spend report. Vendor rows are created only at Verify,
// from human-confirmed text, so every row here has at least one verified document
public sealed record VendorListItemDto(Guid Id, string Name, string? TaxId);