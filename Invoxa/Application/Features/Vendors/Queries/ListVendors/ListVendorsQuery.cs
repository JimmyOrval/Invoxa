using MediatR;

namespace Application.Features.Vendors.Queries.ListVendors;

public sealed record ListVendorsQuery : IRequest<IReadOnlyList<VendorListItemDto>>;